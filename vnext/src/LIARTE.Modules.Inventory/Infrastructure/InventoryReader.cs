using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Text.Json;
using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.Infrastructure;

/// <summary>
/// Lê o formato "liarte.inventory/1" do LIARTE Python. Uma base com qualquer registro inválido é recusada
/// inteira: aceitar parte dela produziria totais errados sem aviso.
/// </summary>
internal sealed class InventoryReader(CancellationToken cancellationToken)
{
    public const string Format = "liarte.inventory/1";
    public const long MaximumCompressed = 512L * 1024 * 1024;
    private const int MaximumJson = 180 * 1024 * 1024;
    private const int MaximumText = 1000;
    private const int MaximumExponent = 400;

    private static readonly HashSet<string> Fields =
        ["format", "as_of", "source_name", "source_hash", "products", "balances", "closings", "sales", "branches", "warehouses", "notes"];

    private readonly Dictionary<string, string> _texts = new(StringComparer.Ordinal);
    private int _step;

    public static InventoryData Read(byte[] content, CancellationToken cancellationToken)
    {
        if (content.AsSpan().StartsWith("PK"u8))
        {
            throw new InventoryException("Este arquivo é do Power BI ou do Office. Por enquanto, escolha uma base .liarte.");
        }

        try
        {
            using var document = JsonDocument.Parse(Expand(content, cancellationToken));
            return new InventoryReader(cancellationToken).Read(document.RootElement);
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException or InvalidOperationException or FormatException or ArgumentException)
        {
            throw new InventoryException("Não foi possível ler esta base de estoque. Escolha um arquivo .liarte válido.", exception);
        }
    }

    private static MemoryStream Expand(byte[] content, CancellationToken cancellationToken)
    {
        var result = new MemoryStream();
        using var stream = new GZipStream(new MemoryStream(content), CompressionMode.Decompress);
        var buffer = new byte[1 << 20];
        int count;
        while ((count = stream.Read(buffer)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (result.Length + count > MaximumJson)
            {
                throw new InventoryException("A base ultrapassa o tamanho permitido.");
            }

            result.Write(buffer, 0, count);
        }

        result.Position = 0;
        return result;
    }

    private InventoryData Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String || format.GetString() != Format)
        {
            throw new InventoryException("Formato de base de estoque não reconhecido.");
        }

        var names = root.EnumerateObject().Select(property => property.Name).ToArray();
        if (names.Length != Fields.Count || !Fields.SetEquals(names))
        {
            throw new InventoryException("Estrutura de base incompatível.");
        }

        var asOf = Date(root.GetProperty("as_of"));
        if (asOf.Year < 2000)
        {
            throw new InventoryException("A data da posição é inválida.");
        }

        _ = new Month(asOf.Year, asOf.Month);
        var sourceName = Text(root.GetProperty("source_name"));
        var hash = Text(root.GetProperty("source_hash"));
        if (hash.Length != 64 || !hash.All(char.IsAsciiHexDigitLower))
        {
            throw new InventoryException("Identificação da fonte inválida.");
        }

        var products = Records(root, "products", 100_000, 5, row => new Product(Text(row[0]), Text(row[1]), Text(row[2]), Text(row[3]), Text(row[4])));
        var codes = products.Select(product => product.Code).ToHashSet(StringComparer.Ordinal);
        Require(codes.Count == products.Count, "Há produtos com o mesmo código na base.");

        var balances = Records(root, "balances", 200_000, 6, row => new Balance(Known(codes, row[0]), Text(row[1]), Text(row[2]), Text(row[3]), Integer(row[4]), Integer(row[5])));
        Require(products.Count > 0 && balances.Count > 0, "A base não contém produtos e saldos atuais.");
        Unique(balances, balance => (balance.Product, balance.Branch, balance.Warehouse, balance.Unit), "Há saldos repetidos na mesma posição de estoque.");

        var closings = Records(root, "closings", 2_000_000, 9, row => new Closing(
            Known(codes, row[0]), Text(row[1]), Text(row[2]), Text(row[3]), Month.Parse(Text(row[4])), Integer(row[5]), Integer(row[6]), Ratio(row[7]), Ratio(row[8])));
        Require(closings.All(closing => InventoryAnalyzer.First(closing.Month) <= asOf), "Há fechamento posterior à data da base.");
        Unique(closings, closing => (closing.Product, closing.Branch, closing.Warehouse, closing.Unit, closing.Month), "Há fechamentos repetidos na mesma posição de estoque.");

        var sales = Records(root, "sales", 2_000_000, 6, row => new Sale(
            Known(codes, row[0]), Text(row[1]), Text(row[2]), Date(row[3]), Integer(row[4]), Integer(row[5]), row.GetArrayLength() == 7 ? Flag(row[6]) : null), optional: 1);
        Require(sales.All(sale => sale.Day <= asOf), "Há venda posterior à data da base.");
        Unique(sales, sale => (sale.Product, sale.Branch, sale.Unit, sale.Day), "Há vendas repetidas no mesmo dia, produto, filial e unidade.");

        return new InventoryData(
            asOf, sourceName, hash, products, balances, closings, sales, Places(root, "branches"), Places(root, "warehouses"),
            [.. Collection(root, "notes", 1000).EnumerateArray().Select(Text)]);
    }

    private List<Place> Places(JsonElement root, string name)
    {
        var places = Records(root, name, 100_000, 2, row => new Place(Text(row[0]), Text(row[1])));
        Unique(places, place => place.Code, "Há filiais ou armazéns repetidos na base.");
        return places;
    }

    private static JsonElement Collection(JsonElement root, string name, int limit)
    {
        var values = root.GetProperty(name);
        Require(values.GetArrayLength() <= limit, "A base ultrapassa o limite de registros.");
        return values;
    }

    private List<T> Records<T>(JsonElement root, string name, int limit, int fields, Func<JsonElement, T> read, int optional = 0)
    {
        var values = Collection(root, name, limit);
        var result = new List<T>(values.GetArrayLength());
        foreach (var row in values.EnumerateArray())
        {
            if (_step++ % 4096 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var length = row.GetArrayLength();
            Require(length >= fields && length <= fields + optional, "Há um registro incompleto na base.");
            result.Add(read(row));
        }

        return result;
    }

    private string Known(HashSet<string> codes, JsonElement value)
    {
        var code = Text(value);
        return codes.Contains(code) ? code : throw new InventoryException($"O produto {code} aparece na base sem cadastro.");
    }

    /// <summary>Os mesmos locais e códigos se repetem em centenas de milhares de linhas; cada texto fica uma vez na memória.</summary>
    private string Text(JsonElement value)
    {
        var text = value.GetString();
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumText || text.Any(character => char.IsControl(character) && character is not ('\t' or '\n' or '\r') || character >= '\uFFFE'))
        {
            throw new InventoryException("Há um texto ausente ou inválido na base.");
        }

        if (!_texts.TryGetValue(text, out var known))
        {
            _texts[text] = known = text;
        }

        return known;
    }

    private static long Integer(JsonElement value) => value.TryGetInt64(out var number) ? number : throw new InventoryException("Há quantidade ou custo inválido na base.");

    private static bool? Flag(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        _ => throw new InventoryException("Há um sinal de venda inválido na base."),
    };

    private static DateOnly Date(JsonElement value) => DateOnly.ParseExact(value.GetString() ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>O decimal escrito no arquivo é preservado; ele não passa por ponto flutuante.</summary>
    internal static ExactRatio? Ratio(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        Require(value.ValueKind == JsonValueKind.Number, "Há um indicador de giro ou dias inválido na base.");
        var text = value.GetRawText();
        var mark = text.IndexOfAny(['e', 'E']);
        var exponent = mark < 0 ? 0 : int.Parse(text.AsSpan(mark + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        var mantissa = mark < 0 ? text : text[..mark];
        var point = mantissa.IndexOf('.', StringComparison.Ordinal);
        var digits = BigInteger.Parse(mantissa.Replace(".", "", StringComparison.Ordinal), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        exponent -= point < 0 ? 0 : mantissa.Length - point - 1;
        Require(Math.Abs(exponent) <= MaximumExponent, "Há um indicador de giro ou dias inválido na base.");
        var ratio = exponent >= 0 ? digits * BigInteger.Pow(10, exponent) : ExactRatio.Create(digits, BigInteger.Pow(10, -exponent))!.Value;
        Require(BigInteger.Abs(ratio.Numerator) <= BigInteger.Pow(10, 24) * ratio.Denominator, "Há um indicador de giro ou dias inválido na base.");
        return ratio;
    }

    private static void Unique<T, TKey>(IReadOnlyCollection<T> values, Func<T, TKey> key, string message) =>
        Require(values.Select(key).ToHashSet().Count == values.Count, message);

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InventoryException(message);
        }
    }
}
