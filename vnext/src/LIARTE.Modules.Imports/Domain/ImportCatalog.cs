using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LIARTE.Modules.Imports.Domain;

/// <summary>Código interno de produto associado a um NCM. O mesmo NCM pode reunir vários produtos.</summary>
public sealed record InternalProduct(string Product, string Ncm);

/// <summary>
/// NCMs acompanhados. A identidade participa da cobertura: ampliar o catálogo ou trocar a fonte
/// exige uma nova carga, em vez de apresentar lacunas como zero.
/// </summary>
public sealed partial class ImportCatalog
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> EmbeddedNames = new(LoadNames);
    private static readonly Lazy<IReadOnlyList<InternalProduct>> EmbeddedProducts = new(LoadProducts);

    public ImportCatalog(IEnumerable<string> codes, string source)
    {
        Codes = [.. codes.Select(SourceLabels.Ncm).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        if (Codes.Count is < 1 or > 200)
        {
            throw new ArgumentException("Informe entre 1 e 200 NCMs válidos.", nameof(codes));
        }

        Headings = [.. Codes.Select(code => code[..4]).Distinct(StringComparer.Ordinal)];
        Source = source;
        Contract = JsonSerializer.Serialize(new
        {
            schema = "liarte.vnext.imports/1",
            source,
            flow = "import",
            codes = Codes,
            general = "ncm,state,urf,country|fob,freight,insurance,kg",
            municipal = "city,state,heading,country|fob,kg",
        });
        Key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Contract)));
    }

    public IReadOnlyList<string> Codes { get; }
    public IReadOnlyList<string> Headings { get; }
    public string Source { get; }
    public string Contract { get; }
    public string Key { get; }

    public IReadOnlyList<string> CodesFor(ImportBase importBase) => importBase == ImportBase.Municipal ? Headings : Codes;

    /// <summary>Cadastro interno restrito aos NCMs deste catálogo, na ordem de cadastro.</summary>
    public IReadOnlyList<InternalProduct> Products => [.. EmbeddedProducts.Value.Where(item => Codes.Contains(item.Ncm))];

    public static ImportCatalog Default(string source) => new(EmbeddedNames.Value.Keys.Where(code => code != "29161110"), source);

    /// <summary>Nome comercial conhecido; sem cadastro, preserva a descrição oficial.</summary>
    public static string ProductName(string code, string description)
    {
        if (EmbeddedNames.Value.TryGetValue(code, out var name))
        {
            return name;
        }

        foreach (var (pattern, replacement) in OfficialNames)
        {
            if (pattern.IsMatch(description))
            {
                return replacement;
            }
        }

        return description;
    }

    private static readonly (Regex Pattern, string Name)[] OfficialNames =
    [
        (EthylAcrylate(), "Acrilato de etila"),
        (ButylAcrylate(), "Acrilato de butila"),
        (EthylhexylAcrylate(), "Acrilato 2-etilexila"),
        (MethylMethacrylate(), "Metacrilato de metila"),
        (ButylMethacrylate(), "Metacrilato de butila"),
        (Acetone(), "Acetona"),
        (Butanone(), "Metiletilcetona"),
    ];

    private static IReadOnlyDictionary<string, string> LoadNames()
    {
        using var stream = typeof(ImportCatalog).Assembly.GetManifestResourceStream("catalogo-ncm.json")
            ?? throw new InvalidOperationException("O catálogo de NCMs não acompanha o módulo.");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    private static IReadOnlyList<InternalProduct> LoadProducts()
    {
        using var stream = typeof(ImportCatalog).Assembly.GetManifestResourceStream("catalogo-produtos.json")
            ?? throw new InvalidOperationException("O cadastro de produtos não acompanha o módulo.");
        return JsonSerializer.Deserialize<InternalProduct[]>(stream, JsonSerializerOptions.Web)!;
    }

    [GeneratedRegex("^Ésteres? de etila do ácido acrílico$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EthylAcrylate();

    [GeneratedRegex("^Ésteres? de butila do ácido acrílico$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ButylAcrylate();

    [GeneratedRegex("^Ésteres? de 2-etilexila do ácido acrílico$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EthylhexylAcrylate();

    [GeneratedRegex("^Ésteres? de metila do ácido metacrílico$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MethylMethacrylate();

    [GeneratedRegex("^Ésteres? de n?-?butila do ácido metacrílico$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ButylMethacrylate();

    [GeneratedRegex("^Acetonas que não contenham outras funções oxigenadas$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Acetone();

    [GeneratedRegex(@"^Butanona\s*\(metiletilcetona\)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Butanone();
}
