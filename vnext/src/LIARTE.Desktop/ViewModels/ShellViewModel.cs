using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Core;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.UI.ViewModels;

namespace LIARTE.Desktop.ViewModels;

public sealed partial class ShellViewModel : ObservableObject
{
    private readonly ModuleRegistry _modules;
    private readonly SyncCoordinator _coordinator;
    private readonly AppProfile _profile;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHome), nameof(IsImports), nameof(IsPreferences), nameof(Location))]
    private ObservableObject _page;

    public ShellViewModel(
        AppProfile profile, ModuleRegistry modules, SyncCoordinator coordinator, HomeViewModel home, ImportsViewModel imports, PreferencesViewModel preferences)
    {
        _profile = profile;
        _modules = modules;
        _coordinator = coordinator;
        Home = home;
        Imports = imports;
        Preferences = preferences;
        _page = home;
        Home.OpenRequested += () => Open("imports");
        Home.PreferencesRequested += OpenPreferences;
        preferences.Backups.Restored += () =>
        {
            Preferences!.Refresh();
            _ = Imports!.OnDatabaseReplacedAsync();
        };
        coordinator.Changed += () => Dispatcher.UIThread.Post(OnSynchronizationChanged);
    }

    public HomeViewModel Home { get; }
    public ImportsViewModel Imports { get; }
    public PreferencesViewModel Preferences { get; }
    public bool IsDemo => _profile.IsDemo;
    public bool IsHome => Page == Home;
    public bool IsImports => Page == Imports;
    public bool IsPreferences => Page == Preferences;
    public string Location => IsHome ? "Início" : IsImports ? "Importações" : "Preferências";

    /// <summary>A tela lê a base local primeiro; a atualização começa depois e corre em segundo plano.</summary>
    public async Task StartAsync()
    {
        Preferences.Refresh();
        await Imports.InitializeAsync();
        if (_profile.IsDemo)
        {
            _coordinator.Start();
        }
    }

    [RelayCommand]
    private void OpenHome() => Page = Home;

    [RelayCommand]
    private void Open(string module)
    {
        if (_modules.CanOpen(module))
        {
            Page = Imports;
        }
    }

    [RelayCommand]
    private void OpenPreferences()
    {
        Preferences.Refresh();
        Page = Preferences;
    }

    private void OnSynchronizationChanged()
    {
        Preferences.Refresh();
        if (!_coordinator.IsRunning)
        {
            _ = Imports.OnRevisionMayHaveChangedAsync();
        }
    }
}
