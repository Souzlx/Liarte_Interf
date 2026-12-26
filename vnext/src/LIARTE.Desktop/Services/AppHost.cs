using LIARTE.Core;
using LIARTE.Desktop.ViewModels;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using LIARTE.Modules.Imports.Reports;
using LIARTE.Modules.Imports.UI.ViewModels;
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
    public static AppHost Create(AppProfile profile, ILoggerProvider? log = null, TimeSpan? stageLatency = null)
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
        services.AddSingleton(new UserSettingsStore(profile.SettingsFile));
        services.AddSingleton(new ModuleRegistry(
            [new ModuleDescriptor("imports", "Importações", "Preços, volumes e origens das importações brasileiras, consultados na base local.", IsAvailable: true)]));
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
            services.AddSingleton<IComexSource, DisabledComexSource>();
            services.AddSingleton(SyncOptions.Default);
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
        services.AddSingleton(provider => new ImportSynchronizer(
            provider.GetRequiredService<IImportStore>(), provider.GetRequiredService<IComexSource>(), provider.GetRequiredService<SyncOptions>()));
        services.AddSingleton(provider => new SyncCoordinator(
            provider.GetRequiredService<ImportSynchronizer>(), provider.GetRequiredService<IImportStore>(), provider.GetRequiredService<IBackupService>(),
            provider.GetRequiredService<SyncOptions>(), provider.GetRequiredService<ILogger<SyncCoordinator>>()));
        services.AddSingleton(provider => profile.IsDemo
            ? ActivatorUtilities.CreateInstance<ImportsViewModel>(provider)
            : new ImportsViewModel(provider.GetRequiredService<IImportReader>(), provider.GetRequiredService<IQuerySessionStore>(),
                provider.GetRequiredService<ExportViewModel>(), provider.GetRequiredService<ILogger<ImportsViewModel>>())
            {
                EmptyMessage = "A aquisição do Comex Stat ainda não está habilitada nesta versão. Para conhecer o módulo, abra o aplicativo com o perfil de demonstração.",
            });
        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<BackupsViewModel>();
        services.AddSingleton<PreferencesViewModel>();
        services.AddSingleton<ShellViewModel>();
        return new AppHost(profile, services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }));
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
