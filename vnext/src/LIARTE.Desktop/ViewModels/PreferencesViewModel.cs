using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Desktop.Services;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using Microsoft.Extensions.Logging;

namespace LIARTE.Desktop.ViewModels;

/// <summary>Tela Preferências: tema, tamanho da interface, atualização da base, cópias de segurança e, no perfil de demonstração, a fonte simulada.</summary>
public sealed partial class PreferencesViewModel : ObservableObject
{
    private readonly SyncCoordinator _coordinator;
    private readonly UserSettingsStore _settings;
    private readonly ILogger<PreferencesViewModel> _logger;
    private readonly SyntheticComexSource? _simulated;

    [ObservableProperty]
    private int _theme;

    /// <summary>Tamanho da interface, em porcentagem.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScaleIndex))]
    [NotifyCanExecuteChangedFor(nameof(EnlargeCommand), nameof(ReduceCommand))]
    private int _scale;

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
    private int _scenario;

    [ObservableProperty]
    private string _simulatedRelease = "";

    public PreferencesViewModel(
        AppProfile profile, SyncCoordinator coordinator, UserSettingsStore settings, BackupsViewModel backups, ILogger<PreferencesViewModel> logger,
        IServiceProvider services)
    {
        Profile = profile;
        _coordinator = coordinator;
        _settings = settings;
        _logger = logger;
        _simulated = services.GetService(typeof(SyntheticComexSource)) as SyntheticComexSource;
        var saved = settings.Load();
        (_theme, _scale) = ((int)saved.Theme, saved.Scale);
        Backups = backups;
    }

    public AppProfile Profile { get; }
    public string Version => AppVersion.Current;
    public BackupsViewModel Backups { get; }
    public bool IsDemo => _simulated is not null;
    public IReadOnlyList<string> Scales { get; } = [.. UserSettings.Scales.Select(scale => $"{scale} %")];

    public int ScaleIndex
    {
        get => UserSettings.Scales.IndexOf(Scale);
        set => Scale = value >= 0 ? UserSettings.Scales[value] : Scale;
    }

    /// <summary>A lista de atalhos foi pedida.</summary>
    public event Action? ShortcutsRequested;

    public IReadOnlyList<string> Themes { get; } = ["Automático", "Claro", "Escuro"];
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
        Backups.Refresh();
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
                _ when status.Active is not null => ("Base local atualizada", ""),
                _ => ("Base local sem dados", ""),
            };
        if (status.Active is { } active)
        {
            Coverage = active.Coverage.Label;
            Publication = $"{active.Publication.CommonLatest.Label}, em {active.Publication.General.Updated:dd/MM/yyyy}";
            Revision = $"{active.Id}, de {active.AcceptedAt.ToLocalTime():dd/MM/yyyy HH:mm}";
        }

        LastCheck = status.LastCheck is { } check ? $"{check.ToLocalTime():dd/MM/yyyy HH:mm}" : "—";
        if (_simulated is not null)
        {
            Scenario = (int)_simulated.Fault;
            SimulatedRelease = $"Último mês publicado: {new Month(2026, 9).Add(_simulated.Release).InlineLabel}";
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

        Save(settings => settings with { Theme = preference });
    }

    partial void OnScaleChanged(int value) => Save(settings => settings with { Scale = value });

    private bool CanEnlarge => ScaleIndex < UserSettings.Scales.Length - 1;

    private bool CanReduce => ScaleIndex > 0;

    [RelayCommand(CanExecute = nameof(CanEnlarge))]
    private void Enlarge() => ScaleIndex++;

    [RelayCommand(CanExecute = nameof(CanReduce))]
    private void Reduce() => ScaleIndex--;

    [RelayCommand]
    private void ResetScale() => Scale = 100;

    [RelayCommand]
    private void ShowShortcuts() => ShortcutsRequested?.Invoke();

    private void Save(Func<UserSettings, UserSettings> change)
    {
        try
        {
            _settings.Save(change(_settings.Load()));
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

    private bool IsIdle => !IsUpdating;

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
