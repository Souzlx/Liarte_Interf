using System.Text.Json;
using System.Text.Json.Serialization;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Application;

/// <summary>Consultas salvas pelo usuário neste perfil.</summary>
public interface ISavedQueryStore
{
    IReadOnlyList<SavedQuery> Load();

    void Save(IReadOnlyList<SavedQuery> queries);
}

/// <summary>
/// Consultas salvas em JSON. Não dependem do catálogo: um NCM novo na versão seguinte não pode apagar o que o usuário guardou.
/// Uma consulta inválida é ignorada sem descartar as outras.
/// </summary>
public sealed class JsonSavedQueryStore(string path) : ISavedQueryStore
{
    private const int Schema = 1;
    private const int Limit = 4 * 1024 * 1024;

    private sealed record Document(int Schema, IReadOnlyList<Entry?>? Queries);

    private sealed record Entry(
        string Name, [property: JsonConverter(typeof(JsonStringEnumConverter<SavedPeriod>))] SavedPeriod Mode, string Start, string End, ImportBase Base,
        IReadOnlyList<string> Codes, IReadOnlyList<string> Countries, IReadOnlyList<string> States, IReadOnlyList<string> Places,
        string Search, SortColumn Sort, bool Descending);

    public IReadOnlyList<SavedQuery> Load()
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists)
            {
                return [];
            }

            if (file.Length > Limit || JsonSerializer.Deserialize<Document>(File.ReadAllBytes(path)) is not { Schema: Schema, Queries: { } entries })
            {
                return SetAside();
            }

            return [.. entries.Select(Read).OfType<SavedQuery>().DistinctBy(query => SearchText.Key(query.Name)).Take(SavedQuery.MaximumQueries)];
        }
        catch (JsonException)
        {
            return SetAside();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public void Save(IReadOnlyList<SavedQuery> queries) => AtomicFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(new Document(Schema, [.. queries.Select(query => new Entry(
        query.Name, query.Mode, query.Selection.Period.Start.ToString(), query.Selection.Period.End.ToString(), query.Selection.Base,
        query.Selection.Codes, query.Selection.Countries, query.Selection.States, query.Selection.Places,
        query.Selection.Search, query.Selection.Sort, query.Selection.Descending))])));

    /// <summary>Guarda o arquivo ilegível: a próxima gravação não pode apagar as consultas sem deixar cópia.</summary>
    private IReadOnlyList<SavedQuery> SetAside()
    {
        try
        {
            File.Move(path, path + ".ilegivel", overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Sem permissão para mover, o arquivo continua onde está.
        }

        return [];
    }

    private static SavedQuery? Read(Entry? entry)
    {
        if (entry is null || string.IsNullOrWhiteSpace(entry.Name) || entry.Name.Length > SavedQuery.MaximumName || !Enum.IsDefined(entry.Mode))
        {
            return null;
        }

        try
        {
            return new SavedQuery(entry.Name, entry.Mode, new Selection
            {
                Period = new MonthRange(Month.Parse(entry.Start), Month.Parse(entry.End)),
                Base = entry.Base,
                Codes = entry.Codes,
                Countries = entry.Countries,
                States = entry.States,
                Places = entry.Places,
                Search = entry.Search,
                Sort = entry.Sort,
                Descending = entry.Descending,
            }.Validated());
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException or NullReferenceException)
        {
            return null;
        }
    }
}
