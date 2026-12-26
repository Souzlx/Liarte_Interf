using System.Text.Json;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using Microsoft.Data.Sqlite;

namespace LIARTE.Modules.Imports.Tests;

/// <summary>Pasta temporária exclusiva por teste, com base e fonte controladas.</summary>
public abstract class StoreTest : IDisposable
{
    protected static readonly MonthRange Period = new(new Month(2025, 11), new Month(2026, 3));
    protected static readonly SyncOptions Options = SyncOptions.Default with { FirstMonth = Period.Start };
    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected StoreTest()
    {
        Folder = Path.Combine(Path.GetTempPath(), "liarte-vnext-testes", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Folder);
        Catalog = new ImportCatalog(["29161220", "29141100"], "teste");
        Clock = new ManualTime(new DateTimeOffset(2026, 4, 10, 12, 0, 0, TimeSpan.Zero));
        Source = new StubSource(Period.End);
    }

    protected string Folder { get; }
    protected string Database => Path.Combine(Folder, "importacoes.sqlite3");
    protected ImportCatalog Catalog { get; }
    protected ManualTime Clock { get; }
    protected StubSource Source { get; }

    public void Dispose()
    {
        Directory.Delete(Folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    protected SqliteImportStore Store() => new(Database, Catalog, Clock);

    protected SqliteImportReader Reader() => new(Database, Catalog);

    protected ImportSynchronizer Synchronizer(SqliteImportStore? store = null) => new(store ?? Store(), Source, Options, Clock);

    protected Task<SyncOutcome> SyncAsync(bool force = true, bool audit = false, CancellationToken? token = null) =>
        Synchronizer().SynchronizeAsync(force, audit, null, token ?? Token);

    protected Task<ImportQueryResult> QueryAsync(Selection? selection = null, long? revision = null) =>
        Reader().QueryAsync(selection ?? new Selection { Period = Period }, revision, Token);

    /// <summary>Altera o arquivo por fora do contrato para simular dano ou edição indevida.</summary>
    protected void Tamper(string sql, bool changesRows = true)
    {
        using var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        Assert.True(command.ExecuteNonQuery() > 0 || !changesRows);
    }
}

public sealed class ManualTime(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class StubSource : IComexSource
{
    private readonly List<TradeFact> _facts = [];

    public StubSource(Month latest)
    {
        General = new BasePublication(latest, new DateOnly(2026, 4, 6));
        Municipal = General;
        foreach (var month in new MonthRange(new Month(2025, 11), latest).Months)
        {
            _facts.Add(Fact(month, "29161220", "China", 100_00, 50));
            _facts.Add(Fact(month, "29141100", "Alemanha", 250_00, 100));
            _facts.Add(CityFact(month, "2916", "China", 90_00, 45));
        }
    }

    public string Name => "teste";
    public BasePublication General { get; set; }
    public BasePublication Municipal { get; set; }
    public List<TradeFact> Facts => _facts;
    public List<string> Calls { get; } = [];

    /// <summary>Executado antes de cada chamada; pode lançar falhas ou alterar a fonte.</summary>
    public Action<string>? OnCall { get; set; }

    public Task<BasePublication> GetPublicationAsync(ImportBase importBase, CancellationToken cancellationToken)
    {
        Record($"publicacao:{importBase}");
        return Task.FromResult(importBase == ImportBase.General ? General : Municipal);
    }

    public Task<IReadOnlyList<TradeFact>> FetchAsync(ImportBase importBase, IReadOnlyList<string> codes, MonthRange period, CancellationToken cancellationToken)
    {
        Record($"dados:{importBase}:{period.Start.Year}");
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<TradeFact>>([.. _facts.Where(fact => fact.Base == importBase && period.Contains(fact.Month))]);
    }

    public static TradeFact Fact(Month month, string ncm, string country, long fobCents, long kg, long freight = 10_00, long insurance = 1_00) => new()
    {
        Base = ImportBase.General,
        Month = month,
        Code = ncm,
        Description = "Descrição de teste",
        State = "São Paulo",
        Country = country,
        Place = "0817800 - PORTO DE SANTOS",
        FobCents = fobCents,
        FreightCents = freight,
        InsuranceCents = insurance,
        Kg = kg,
    };

    public static TradeFact CityFact(Month month, string heading, string country, long fobCents, long kg) => new()
    {
        Base = ImportBase.Municipal,
        Month = month,
        Code = heading,
        Description = "Posição de teste",
        State = "São Paulo",
        Country = country,
        Place = "Santos - SP",
        FobCents = fobCents,
        Kg = kg,
    };

    private void Record(string call)
    {
        Calls.Add(call);
        OnCall?.Invoke(call);
    }
}

/// <summary>Entrega linhas em formato da API por meio do mesmo leitor usado no adaptador HTTP.</summary>
public sealed class DocumentSource(JsonElement document) : IComexSource
{
    public string Name => "fixture";

    public Task<BasePublication> GetPublicationAsync(ImportBase importBase, CancellationToken cancellationToken) => Task.FromResult(
        new BasePublication(Month.Parse(document.GetProperty("end").GetString()!), DateOnly.Parse(document.GetProperty("updated").GetString()!)));

    public Task<IReadOnlyList<TradeFact>> FetchAsync(ImportBase importBase, IReadOnlyList<string> codes, MonthRange period, CancellationToken cancellationToken)
    {
        var rows = document.GetProperty(importBase == ImportBase.General ? "general" : "municipal").EnumerateArray().Where(row =>
            codes.Contains(row.GetProperty(importBase == ImportBase.General ? "coNcm" : "headingCode").GetString()) && period.Contains(Month.Parse($"{row.GetProperty("year").GetString()}-{row.GetProperty("monthNumber").GetString()}")));
        using var response = JsonDocument.Parse($$$"""{"data":{"list":[{{{string.Join(',', rows.Select(row => row.GetRawText()))}}}]}}""");
        return Task.FromResult(ComexApiSource.ReadFacts(response.RootElement, importBase, codes, period, cancellationToken));
    }
}
