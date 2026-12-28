using System.Security.Cryptography;
using System.Text.Json;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Application;

/// <summary>Guarda a última consulta aceita, para o aplicativo reabrir onde parou.</summary>
public interface IQuerySessionStore
{
    /// <summary>Última consulta aceita desta base; nulo quando ausente, inválida ou de outro catálogo.</summary>
    Selection? Load();

    void Save(Selection selection);
}

/// <summary>
/// Guarda apenas resultados aceitos, em JSON limitado com checksum e uma cópia anterior.
/// Os números não são gravados: ao reabrir, a consulta é refeita na base local.
/// </summary>
public sealed class JsonQuerySessionStore(string path, ImportCatalog catalog) : IQuerySessionStore
{
    private const int Limit = 64 * 1024;
    private readonly Lock _lock = new();

    private sealed record Envelope(int Schema, string Payload, string Sha256);

    private sealed record Document(
        string Catalog, string Start, string End, ImportBase Base, IReadOnlyList<string> Codes, IReadOnlyList<string> Countries,
        IReadOnlyList<string> States, IReadOnlyList<string> Places, string Search, SortColumn Sort, bool Descending, int Page, int PageSize,
        string? TimelineStart = null, string? TimelineEnd = null);

    private string PreviousPath => path + ".anterior";

    public Selection? Load()
    {
        lock (_lock)
        {
            return Read(path) ?? Read(PreviousPath);
        }
    }

    public void Save(Selection selection)
    {
        var payload = JsonSerializer.Serialize(new Document(
            catalog.Key, selection.Period.Start.ToString(), selection.Period.End.ToString(), selection.Base, selection.Codes, selection.Countries,
            selection.States, selection.Places, selection.Search, selection.Sort, selection.Descending, selection.Page, selection.PageSize,
            selection.Timeline?.Start.ToString(), selection.Timeline?.End.ToString()));
        var content = JsonSerializer.SerializeToUtf8Bytes(new Envelope(1, payload, Checksum(payload)));
        if (content.Length > Limit)
        {
            return;
        }

        lock (_lock)
        {
            if (Read(path) is not null)
            {
                AtomicFile.Write(PreviousPath, File.ReadAllBytes(path));
            }

            AtomicFile.Write(path, content);
        }
    }

    private Selection? Read(string candidate)
    {
        try
        {
            var file = new FileInfo(candidate);
            if (!file.Exists || file.Length > Limit
                || JsonSerializer.Deserialize<Envelope>(File.ReadAllBytes(candidate)) is not { Schema: 1 } envelope
                || Checksum(envelope.Payload) != envelope.Sha256
                || JsonSerializer.Deserialize<Document>(envelope.Payload) is not { } document || document.Catalog != catalog.Key)
            {
                return null;
            }

            return new Selection
            {
                Period = new MonthRange(Month.Parse(document.Start), Month.Parse(document.End)),
                Timeline = document is { TimelineStart: { } start, TimelineEnd: { } end } ? new MonthRange(Month.Parse(start), Month.Parse(end)) : null,
                Base = document.Base,
                Codes = document.Codes,
                Countries = document.Countries,
                States = document.States,
                Places = document.Places,
                Search = document.Search,
                Sort = document.Sort,
                Descending = document.Descending,
                Page = document.Page,
                PageSize = document.PageSize,
            }.Validated();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or FormatException or ArgumentException or NullReferenceException)
        {
            return null;
        }
    }

    private static string Checksum(string payload) => Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload)));
}
