using LIARTE.Modules.Assistant.Application;
using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;

[assembly: AssemblyFixture(typeof(LIARTE.Modules.Assistant.Tests.ImportBaseFixture))]

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>Base simulada de janeiro de 2023 a setembro de 2026, carregada uma vez, e os fatos que a originaram.</summary>
public sealed class ImportBaseFixture : IAsyncLifetime
{
    public static readonly DateOnly Today = new(2026, 11, 15);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "liarte-vnext-testes", Guid.NewGuid().ToString("N"));

    public MonthRange Coverage { get; } = new(new Month(2023, 1), new Month(2026, 9));
    public IReadOnlyList<TradeFact> Facts { get; private set; } = [];
    public SqliteImportReader Reader { get; private set; } = null!;
    public QuestionReader Questions { get; private set; } = null!;
    public ImportAssistant Assistant { get; private set; } = null!;
    public Func<ILessonStore, ImportAssistant> Create { get; private set; } = null!;

    /// <summary>Assistente com um modelo simulado: pergunta digitada, tipo devolvido.</summary>
    public Func<ILessonStore, Func<string, Intent?>, ImportAssistant> CreateWithModel { get; private set; } = null!;

    public Func<ILessonStore, Func<string, Topic?>, ImportAssistant> CreateWithSense { get; private set; } = null!;

    /// <summary>Como na primeira abertura, antes de baixar os dados.</summary>
    public ImportAssistant WithoutBase { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_folder);
        var source = new SyntheticComexSource();
        var catalog = ImportCatalog.Default(source.Name);
        var database = Path.Combine(_folder, "importacoes.sqlite3");
        var clock = new FixedTime(new DateTimeOffset(Today, new TimeOnly(12, 0), TimeSpan.Zero));
        await new ImportSynchronizer(new SqliteImportStore(database, catalog, clock), source, SyncOptions.Default with { FirstMonth = Coverage.Start }, clock)
            .SynchronizeAsync(force: true, audit: false, null, CancellationToken.None);
        var facts = new List<TradeFact>();
        foreach (var year in Coverage.CalendarYears())
        {
            foreach (var importBase in new[] { ImportBase.General, ImportBase.Municipal })
            {
                facts.AddRange((await source.FetchAsync(importBase, catalog.CodesFor(importBase), year, CancellationToken.None)).Select(fact => fact.Validated()));
            }
        }

        Facts = facts;
        Reader = new SqliteImportReader(database, catalog);
        CreateWithSense = (store, sense) => new ImportAssistant(Reader, Reader, catalog, store, new SimulatedModel(_ => null, sense), clock);
        CreateWithModel = (store, model) => new ImportAssistant(Reader, Reader, catalog, store, new SimulatedModel(model), clock);
        Create = store => CreateWithModel(store, _ => null);
        Assistant = Create(new MemoryLessons());
        var empty = Path.Combine(_folder, "vazia.sqlite3");
        new SqliteImportStore(empty, catalog, clock).RecordState(SyncState.Idle);
        var missing = new SqliteImportReader(empty, catalog);
        WithoutBase = new ImportAssistant(missing, missing, catalog, new MemoryLessons(), new SimulatedModel(_ => null), clock);
        Questions = new QuestionReader(
            Coverage, catalog, await Reader.GetOptionsAsync(Coverage, ImportBase.General, CancellationToken.None), await Reader.GetOptionsAsync(Coverage, ImportBase.Municipal, CancellationToken.None));
    }

    public ValueTask DisposeAsync()
    {
        Directory.Delete(_folder, recursive: true);
        return ValueTask.CompletedTask;
    }

    public sealed class MemoryLessons : ILessonStore
    {
        public Lessons Saved { get; private set; } = Lessons.None;

        public Lessons Load() => Saved;

        public void Save(Lessons lessons) => Saved = lessons;
    }

    private sealed class SimulatedModel(Func<string, Intent?> model, Func<string, Topic?>? sense = null) : IIntentModel
    {
        public Task<Intent?> GuessAsync(string question, CancellationToken cancellationToken) => Task.FromResult(model(question));

        public Task<Topic?> SenseAsync(string said, CancellationToken cancellationToken) => Task.FromResult(sense?.Invoke(said));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
