using LIARTE.Desktop.ViewModels;
using LIARTE.Modules.Assistant.Application;
using LIARTE.Modules.Assistant.Model;
using LIARTE.Modules.Assistant.UI.ViewModels;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using LIARTE.Modules.Imports.Reports;
using LIARTE.Modules.Imports.UI.ViewModels;
using LIARTE.Modules.Inventory.Application;
using LIARTE.Modules.Inventory.Infrastructure;
using LIARTE.Modules.Inventory.UI.ViewModels;
using LIARTE.Modules.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LIARTE.Desktop.Services;

/// <summary>Raiz de composição: único lugar que escolhe implementações concretas.</summary>
public sealed class AppHost : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    private AppHost(AppProfile profile, ServiceProvider services)
    {
        Profile = profile;
        _services = services;
    }

    public AppProfile Profile { get; }
    public ShellViewModel Shell => _services.GetRequiredService<ShellViewModel>();
    public UserSettingsStore Settings => _services.GetRequiredService<UserSettingsStore>();
    public SyncCoordinator Synchronization => _services.GetRequiredService<SyncCoordinator>();

    /// <param name="profile">Perfil já preparado.</param>
    /// <param name="log">Destino dos registros técnicos.</param>
    /// <param name="stageLatency">Demora artificial por etapa da fonte simulada, para que o andamento e o cancelamento sejam visíveis.</param>
    /// <param name="transport">Transporte HTTP do perfil de trabalho. Os testes sempre informam um; omitido, usa a rede.</param>
    /// <param name="updates">Atualização do aplicativo; omitida quando ele não foi instalado.</param>
    public static AppHost Create(AppProfile profile, ILoggerProvider? log = null, TimeSpan? stageLatency = null, HttpMessageHandler? transport = null, IAppUpdates? updates = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            if (log is not null)
            {
                builder.AddProvider(log);
            }
        });
        services.AddSingleton(profile);
        services.AddSingleton(updates ?? new NoAppUpdates());
        services.AddSingleton(new UserSettingsStore(profile.SettingsFile));
        services.AddSingleton(new ModuleRegistry(
        [
            new ModuleDescriptor("imports", "Importações", "Preços, volumes e origens das importações brasileiras, consultados na base local.", IsAvailable: true),
            new ModuleDescriptor("inventory", "Estoque", "Posição, giro, cobertura e alertas da última base aberta.", IsAvailable: true),
            new ModuleDescriptor("assistant", "Lia", "Perguntas sobre Importações, respondidas pela base local.", IsAvailable: true),
        ]));
        if (profile.IsDemo)
        {
            services.AddSingleton(new SyntheticComexSource(Path.Combine(profile.DataDirectory, "fonte-simulada.json"))
            {
                Latency = stageLatency ?? TimeSpan.FromMilliseconds(400),
            });
            services.AddSingleton<IComexSource>(provider => provider.GetRequiredService<SyntheticComexSource>());
            services.AddSingleton(SyncOptions.Default with { FirstMonth = new Month(2023, 1) });
        }
        else
        {
            services.AddSingleton<IComexSource>(_ => new ComexApiSource(
                transport ?? ComexApiSource.CreateHandler(), Path.Combine(profile.DataDirectory, "pausa-da-fonte.json")));

            // A carga integral transfere mais de 500 MB. Uma publicação nova já a exige; a repetição sem novidade é semanal.
            services.AddSingleton(SyncOptions.Default with { AuditInterval = TimeSpan.FromDays(7) });
        }

        var database = Path.Combine(profile.DataDirectory, "importacoes.sqlite3");
        services.AddSingleton(provider => ImportCatalog.Default(provider.GetRequiredService<IComexSource>().Name));
        services.AddSingleton<IImportStore>(provider => new SqliteImportStore(
            database, provider.GetRequiredService<ImportCatalog>(), logger: provider.GetRequiredService<ILogger<SqliteImportStore>>()));
        services.AddSingleton<IImportReader>(provider => new SqliteImportReader(database, provider.GetRequiredService<ImportCatalog>()));
        services.AddSingleton<IBackupService>(provider => new SqliteBackupService(
            database, provider.GetRequiredService<ImportCatalog>(), Path.Combine(profile.DataDirectory, "copias")));
        services.AddSingleton<IImportSnapshotReader>(provider => (SqliteImportReader)provider.GetRequiredService<IImportReader>());
        services.AddSingleton<IImportExporter>(provider => new ImportExporter(
            provider.GetRequiredService<IImportSnapshotReader>(), provider.GetRequiredService<ImportCatalog>(), ReportResources.Load,
            Path.Combine(profile.DataDirectory, "exportacoes")));
        services.AddSingleton<ExportViewModel>();
        services.AddSingleton<IQuerySessionStore>(provider => new JsonQuerySessionStore(
            Path.Combine(profile.DataDirectory, "ultima-consulta.json"), provider.GetRequiredService<ImportCatalog>()));
        services.AddSingleton<ISavedQueryStore>(_ => new JsonSavedQueryStore(Path.Combine(profile.DataDirectory, "consultas-salvas.json")));
        services.AddSingleton<SavedQueriesViewModel>();
        services.AddSingleton(provider => new ImportSynchronizer(
            provider.GetRequiredService<IImportStore>(), provider.GetRequiredService<IComexSource>(), provider.GetRequiredService<SyncOptions>()));
        services.AddSingleton(provider => new SyncCoordinator(
            provider.GetRequiredService<ImportSynchronizer>(), provider.GetRequiredService<IImportStore>(), provider.GetRequiredService<IBackupService>(),
            provider.GetRequiredService<SyncOptions>(), provider.GetRequiredService<ILogger<SyncCoordinator>>()));
        services.AddSingleton<IColumnStore>(_ => new ColumnStore(Path.Combine(profile.DataDirectory, "colunas.json")));
        services.AddSingleton<ImportsViewModel>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IInventoryStore>(_ => new InventoryFileStore(
            profile.DataDirectory, profile.IsDemo, profile.IsDemo ? () => SyntheticInventory.Create(DateOnly.FromDateTime(DateTime.Today)) : null));
        services.AddSingleton<IAlertPolicyStore>(_ => new AlertPolicyStore(profile.DataDirectory));
        services.AddSingleton<IInventoryExporter>(_ => new InventoryExporter());
        services.AddSingleton<InventoryExportViewModel>();
        services.AddSingleton<InventoryViewModel>();
        services.AddSingleton<ILessonStore>(_ => new LessonStore(Path.Combine(profile.DataDirectory, "assistente-aprendizado.json")));
        services.AddSingleton<IIntentModel>(provider => new LocalIntentModel(
            Path.Combine(AppContext.BaseDirectory, "modelo", LocalIntentModel.FileName), Path.Combine(profile.DataDirectory, "modelo"), provider.GetRequiredService<ILogger<LocalIntentModel>>()));
        services.AddSingleton<IAssistant, ImportAssistant>();
        services.AddSingleton<AssistantViewModel>();
        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<BackupsViewModel>();
        services.AddSingleton<PreferencesViewModel>();
        services.AddSingleton<ShellViewModel>();
        return new AppHost(profile, services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }));
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
