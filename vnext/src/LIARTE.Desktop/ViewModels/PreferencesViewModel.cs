using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Core;
using LIARTE.Desktop.Services;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using Microsoft.Extensions.Logging;

namespace LIARTE.Desktop.ViewModels;

public sealed partial class PreferencesViewModel : ObservableObject
{
    private readonly SyncCoordinator _coordinator;
    private readonly UserSettingsStore _settings;
    private readonly ILogger<PreferencesViewModel> _logger;
    private readonly SyntheticComexSource? _simulated;

    [ObservableProperty]
    private int _theme;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpdateCommand), nameof(AuditCommand), nameof(CancelCommand))]
    private bool _isUpdating;

    [ObservableProperty]
    private string _stateTitle = "";

    [ObservableProperty]
    private string _stateDetail = "";

    [ObservableProperty]
    private bool _hasFailure;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private bool _isIndeterminate;

    [ObservableProperty]
    private string _coverage = "—";

    [ObservableProperty]
    private string _publication = "—";

    [ObservableProperty]
    private string _revision = "—";

    [ObservableProperty]
    private string _lastCheck = "—";

    [ObservableProperty]
    private string _backup = "—";

    [ObservableProperty]
    private int _scenario;

    [ObservableProperty]
    private string _simulatedRelease = "";

    public PreferencesViewModel(
        AppProfile profile, SyncCoordinator coordinator, UserSettingsStore settings, ILogger<PreferencesViewModel> logger, IServiceProvider services)
    {
        Profile = profile;
        _coordinator = coordinator;
        _settings = settings;
        _logger = logger;
        _simulated = services.GetService(typeof(SyntheticComexSource)) as SyntheticComexSource;
        _theme = (int)settings.Load().Theme;
    }

    public AppProfile Profile { get; }
    public bool IsDemo => _simulated is not null;

    /// <summary>Sem fonte habilitada não há comando de atualização para oferecer.</summary>
    public bool CanUpdate => IsDemo;
    public bool CannotUpdate => !CanUpdate;
    public IReadOnlyList<string> Themes { get; } = ["Igual ao Windows", "Claro", "Escuro"];
    public IReadOnlyList<string> Scenarios { get; } =
        ["Concluir sem falhas", "Perder a conexão no meio", "Receber um pedido de pausa (HTTP 429)", "Mudar a publicação durante a carga"];

    public static ThemeVariant Variant(ThemePreference preference) => preference switch
    {
        ThemePreference.Light => ThemeVariant.Light,
        ThemePreference.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };

    public void Refresh()
    {
        SyncStatus status;
        try
        {
            status = _coordinator.GetStatus();
        }
        catch (ImportStoreException exception)
        {
            _logger.LogWarning(exception, "O estado da base não pôde ser lido.");
            (StateTitle, StateDetail, HasFailure) = ("A base local não pôde ser lida", exception.Message, true);
            return;
        }

        IsUpdating = _coordinator.IsRunning;
        var progress = _coordinator.Progress;
        Progress = (progress?.Fraction ?? 0) * 100;
        IsIndeterminate = IsUpdating && progress?.Fraction is null;
        HasFailure = !IsUpdating && status.State is SyncState.Failed or SyncState.Paused;
        var kept = status.Active is null ? "" : $" A revisão {status.Active.Id} continua disponível para consulta.";
        (StateTitle, StateDetail) = IsUpdating
            ? ("Atualizando a base local", progress?.Message ?? "Preparando")
            : status.State switch
            {
                SyncState.Failed => ("A última atualização não foi concluída", status.Error + kept),
                SyncState.Paused => ("A fonte pediu uma pausa", status.Error + kept),
                SyncState.Cancelled => ("Atualização cancelada", "As etapas já recebidas serão aproveitadas na próxima atualização." + kept),
                SyncState.Checking or SyncState.Syncing => ("Atualização interrompida", "Ela continuará da última etapa aceita." + kept),
                _ when status.Active is not null => ("Base local pronta", "As consultas funcionam sem internet."),
                _ => ("Base local sem dados", CanUpdate ? "A primeira atualização ainda não terminou." : ""),
            };
        if (status.Active is { } active)
        {
            Coverage = active.Coverage.Label;
            Publication = $"{active.Publication.CommonLatest.Label}, divulgada em {active.Publication.General.Updated:dd/MM/yyyy}";
            Revision = $"{active.Id}, aceita em {active.AcceptedAt.ToLocalTime():dd/MM/yyyy HH:mm} · {active.Digest[..12]}";
        }

        LastCheck = status.LastCheck is { } check ? $"{check.ToLocalTime():dd/MM/yyyy HH:mm}" : "—";
        Backup = _coordinator.LastBackup is { } path ? Path.GetFileName(path) : "—";
        if (_simulated is not null)
        {
            Scenario = (int)_simulated.Fault;
            SimulatedRelease = $"Última publicação da fonte simulada: {new Month(2026, 9).Add(_simulated.Release).InlineLabel}";
            PublishSimulatedCommand.NotifyCanExecuteChanged();
        }
    }

    partial void OnThemeChanged(int value)
    {
        if (value < 0)
        {
            return;
        }

        var preference = (ThemePreference)value;
        if (Avalonia.Application.Current is { } application)
        {
            application.RequestedThemeVariant = Variant(preference);
        }

        try
        {
            _settings.Save(_settings.Load() with { Theme = preference });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "As preferências não puderam ser gravadas.");
        }
    }

    partial void OnScenarioChanged(int value)
    {
        if (_simulated is not null && value >= 0)
        {
            _simulated.Fault = (SyntheticFault)value;
        }
    }

    private bool IsIdle => CanUpdate && !IsUpdating;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Update() => Request(audit: false);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Audit() => Request(audit: true);

    [RelayCommand(CanExecute = nameof(IsUpdating))]
    private void Cancel() => _coordinator.Cancel();

    private bool CanPublish => _simulated is { Release: < 3 };

    [RelayCommand(CanExecute = nameof(CanPublish))]
    private void PublishSimulated()
    {
        _simulated!.PublishNext();
        Refresh();
    }

    private void Request(bool audit)
    {
        _ = _coordinator.RequestAsync(force: true, audit);
        Refresh();
    }
}
