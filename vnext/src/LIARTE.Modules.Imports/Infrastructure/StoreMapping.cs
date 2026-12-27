using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Data.Sqlite;

namespace LIARTE.Modules.Imports.Infrastructure;

/// <summary>Tipo de nome guardado na tabela de dimensões. Os números são gravados no arquivo e não podem mudar.</summary>
internal enum DimensionKind
{
    Ncm = 0,
    State = 1,
    Country = 2,
    CustomsUnit = 3,
    Heading = 4,
    City = 5,
}

/// <summary>Nome publicado pela fonte, guardado uma vez e citado pelos registros.</summary>
internal sealed record Dimension(DimensionKind Kind, string Code, string Source)
{
    public static DimensionKind Product(ImportBase importBase) => importBase == ImportBase.General ? DimensionKind.Ncm : DimensionKind.Heading;

    public static DimensionKind Place(ImportBase importBase) => importBase == ImportBase.General ? DimensionKind.CustomsUnit : DimensionKind.City;

    /// <summary>Rótulo de apresentação derivado; o texto publicado permanece em <see cref="Source"/>.</summary>
    public string Display => Kind switch
    {
        DimensionKind.Ncm => ImportCatalog.ProductName(Code, Source),
        DimensionKind.State => SourceLabels.State(Source),
        DimensionKind.Country => SourceLabels.Country(Source),
        _ => Source,
    };

    public string SearchKey(string display) =>
        SearchText.Key(Kind is DimensionKind.Ncm or DimensionKind.Heading ? $"{Code} {display} {Source}" : display);
}

/// <summary>Conversão entre o domínio e o que o SQLite guarda.</summary>
internal static class StoreMapping
{
    private sealed record PublicationDocument(string General, string GeneralUpdated, string Municipal, string MunicipalUpdated);

    public static string Serialize(Publication publication) => JsonSerializer.Serialize(new PublicationDocument(
        publication.General.Latest.ToString(), publication.General.Updated.ToString("O"),
        publication.Municipal.Latest.ToString(), publication.Municipal.Updated.ToString("O")));

    public static Publication ParsePublication(string json)
    {
        try
        {
            var document = JsonSerializer.Deserialize<PublicationDocument>(json)!;
            return new Publication(
                new BasePublication(Month.Parse(document.General), DateOnly.ParseExact(document.GeneralUpdated, "O")),
                new BasePublication(Month.Parse(document.Municipal), DateOnly.ParseExact(document.MunicipalUpdated, "O")));
        }
        catch (Exception exception) when (exception is JsonException or FormatException or ArgumentNullException or NullReferenceException)
        {
            throw new ImportStoreException("A referência de publicação gravada está inválida.", exception);
        }
    }

    public static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    public static DateTimeOffset Time(long milliseconds) => DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);

    public static string RevisionDigest(string catalogKey, string publication, IEnumerable<(ImportBase Base, Month Month, string Digest)> partitions)
    {
        var text = new StringBuilder(catalogKey).Append('\n').Append(publication).Append('\n');
        foreach (var (importBase, month, digest) in partitions.OrderBy(item => item.Base).ThenBy(item => item.Month))
        {
            text.Append((int)importBase).Append('|').Append(month.Index).Append('|').Append(digest).Append('\n');
        }

        return Hash(text.ToString());
    }

    public static RevisionInfo? ReadRevision(SqliteConnection connection, ImportCatalog catalog, long? revisionId)
    {
        using var command = connection.Command(
            """
            SELECT r.id, r.digest, r.start_month, r.end_month, r.publication, r.accepted_at, r.checked_at
            FROM catalogs c JOIN revisions r ON r.catalog_id = c.id LEFT JOIN active a ON a.catalog_id = c.id
            WHERE c.key = $1 AND r.id = coalesce($2, a.revision_id)
            """, catalog.Key, revisionId);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new RevisionInfo(
                reader.GetInt64(0), reader.GetString(1), new MonthRange(Month.FromIndex(reader.GetInt32(2)), Month.FromIndex(reader.GetInt32(3))),
                ParsePublication(reader.GetString(4)), Time(reader.GetInt64(5)), Time(reader.GetInt64(6)), catalog.Source)
            : null;
    }
}

/// <summary>Assinatura incremental de uma partição mensal, calculada na ordem canônica dos registros.</summary>
internal sealed class PartitionDigest : IDisposable
{
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private byte[] _buffer = new byte[1024];

    public PartitionDigest(ImportBase importBase, Month month) => Append($"{(int)importBase}|{month}\n");

    public void Add(string identity, TradeFact fact) => Append(Canonical(identity, fact));

    public static string Canonical(string identity, TradeFact fact) =>
        $"{identity}\0{fact.Description}\0{fact.FobCents}|{fact.FreightCents}|{fact.InsuranceCents}|{fact.Kg}\n";

    public string Finish() => Convert.ToHexStringLower(_hash.GetHashAndReset());

    public void Dispose() => _hash.Dispose();

    private void Append(string text)
    {
        var required = Encoding.UTF8.GetMaxByteCount(text.Length);
        if (_buffer.Length < required)
        {
            _buffer = new byte[required];
        }

        _hash.AppendData(_buffer, 0, Encoding.UTF8.GetBytes(text, _buffer));
    }
}
