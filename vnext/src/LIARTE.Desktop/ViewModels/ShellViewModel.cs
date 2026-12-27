using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Desktop.Services;
using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Assistant.UI.ViewModels;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.UI.ViewModels;
using LIARTE.Modules.Inventory.UI.ViewModels;

namespace LIARTE.Desktop.ViewModels;

/// <summary>Janela principal: menu, módulo aberto, "Ir para", atalhos, comandos do Assistente e avisos de atualização da base e do aplicativo.</summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private readonly ModuleRegistry _modules;
    private readonly SyncCoordinator _coordinator;
    private readonly AppProfile _profile;

    private readonly IAppUpdates _updates;
    private readonly CancellationTokenSource _closing = new();

    /// <summary>Versão pronta para instalar; nula quando não há.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdate))]
    private string? _readyVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHome), nameof(IsImports), nameof(IsInventory), nameof(IsAssistant), nameof(IsPreferences))]
    private ObservableObject _page;

    [ObservableProperty]
    private bool _showsShortcuts;

    public ShellViewModel(
        AppProfile profile, ModuleRegistry modules, SyncCoordinator coordinator, HomeViewModel home, ImportsViewModel imports, InventoryViewModel inventory, AssistantViewModel assistant,
        PreferencesViewModel preferences, IAppUpdates updates)
    {
        _updates = updates;
        _profile = profile;
        _modules = modules;
        _coordinator = coordinator;
        Home = home;
        Imports = imports;
        Inventory = inventory;
        Assistant = assistant;
        Preferences = preferences;
        _page = home;
        Palette = new PaletteViewModel(Entries);
        preferences.ShortcutsRequested += OpenShortcuts;
        imports.Saved.OpenRequested += _ => Page = Imports!;
        Home.OpenRequested += Open;
        Assistant.OpenRequested += question =>
        {
            Page = Imports;
            _ = Imports!.OpenAsync(question.Selection, showsRecords: question.Kind == QuestionKind.Records);
        };
        Assistant.CommandRequested += Execute;
        Imports.UpdateRequested += () => _ = _coordinator.RequestAsync(force: true);
        preferences.Backups.Restored += () =>
        {
            Preferences!.Refresh();
            _ = Imports!.OnDatabaseReplacedAsync();
        };
        coordinator.Changed += () => Dispatcher.UIThread.Post(OnSynchronizationChanged);
    }

    /// <summary>A janela deve fechar para que a nova versão seja instalada.</summary>
    public event Action? RestartRequested;

    /// <summary>A janela deve entrar em tela cheia ou sair dela.</summary>
    public event Action? FullScreenRequested;

    public HomeViewModel Home { get; }
    public ImportsViewModel Imports { get; }
    public InventoryViewModel Inventory { get; }
    public AssistantViewModel Assistant { get; }
    public PreferencesViewModel Preferences { get; }
    public PaletteViewModel Palette { get; }
    public bool IsDemo => _profile.IsDemo;
    public bool HasUpdate => ReadyVersion is not null;
    public bool IsHome => Page == Home;
    public bool IsImports => Page == Imports;
    public bool IsInventory => Page == Inventory;
    public bool IsAssistant => Page == Assistant;
    public bool IsPreferences => Page == Preferences;

    /// <summary>A tela lê a base local primeiro; a atualização começa depois e corre em segundo plano.</summary>
    public async Task StartAsync()
    {
        Preferences.Refresh();
        await Task.WhenAll(Imports.InitializeAsync(), Inventory.InitializeAsync());
        _coordinator.Start();
        _ = WatchUpdatesAsync();
    }

    /// <summary>Uma consulta ao abrir e outra por dia, para quem deixa a janela aberta.</summary>
    private async Task WatchUpdatesAsync()
    {
        var closing = _closing.Token;
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        try
        {
            do
            {
                await Task.Run(() => _updates.CheckAsync(closing), closing);
                ReadyVersion = _updates.Ready;
            }
            while (ReadyVersion is null && await timer.WaitForNextTickAsync(closing));
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Dispose()
    {
        _closing.Cancel();
        _closing.Dispose();
    }

    [RelayCommand]
    private void InstallUpdate()
    {
        _updates.ApplyAndRestart();
        RestartRequested?.Invoke();
    }

    [RelayCommand]
    private void OpenHome() => Page = Home;

    [RelayCommand]
    private void Open(string module)
    {
        if (_modules.CanOpen(module))
        {
            Page = module switch
            {
                "inventory" => Inventory,
                "assistant" => Assistant,
                _ => Imports,
            };
        }
    }

    [RelayCommand]
    private void OpenPreferences()
    {
        Preferences.Refresh();
        Page = Preferences;
    }

    /// <summary>Refaz a consulta na base local.</summary>
    [RelayCommand]
    private Task RefreshAsync() => Imports.RetryCommand.ExecuteAsync(null);

    [RelayCommand]
    private void SaveQuery() => OpenMenu(ImportsMenu.SaveQuery);

    /// <summary>Exporta o que está na tela: no Estoque, a base aberta; nas demais, Importações.</summary>
    [RelayCommand]
    private void Export()
    {
        if (!IsInventory)
        {
            OpenMenu(ImportsMenu.Export);
        }
        else if (Inventory.HasResult && Inventory.Export.ExportCommand.CanExecute(null))
        {
            Inventory.Export.ExportCommand.Execute(null);
        }
    }

    [RelayCommand]
    private void OpenPalette()
    {
        ShowsShortcuts = false;
        Palette.ToggleCommand.Execute(null);
    }

    [RelayCommand]
    private void OpenShortcuts()
    {
        Palette.Close();
        ShowsShortcuts = true;
    }

    [RelayCommand]
    private void CloseShortcuts() => ShowsShortcuts = false;

    partial void OnPageChanged(ObservableObject value) => CloseOverlays();

    private void CloseOverlays()
    {
        Palette.Close();
        ShowsShortcuts = false;
    }

    /// <summary>O menu fica em Importações; se a tela acabou de ser trocada, ele espera ela aparecer.</summary>
    private void OpenMenu(ImportsMenu menu)
    {
        CloseOverlays();
        Page = Imports;
        Dispatcher.UIThread.Post(() => Imports.RequestMenu(menu), DispatcherPriority.Background);
    }

    private IReadOnlyList<PaletteEntry> Entries()
    {
        var saved = Imports.Saved.Items.Select(item => new PaletteEntry("Consultas salvas", item.Name, "StarIcon", "", () => Imports.Saved.OpenCommand.Execute(item)));
        var dark = Avalonia.Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
        return
        [
            .. saved,
            new("Ações", "Salvar consulta", "SaveIcon", "Ctrl+S", SaveQuery),
            new("Ações", "Exportar", "ExportIcon", "Ctrl+E", Export),
            new("Ações", dark ? "Usar tema claro" : "Usar tema escuro", "SettingsIcon", "", () => Preferences.Theme = (int)(dark ? ThemePreference.Light : ThemePreference.Dark)),
            new("Ações", "Tela cheia", "FullScreenIcon", "F11", () => FullScreenRequested?.Invoke()),
            new("Ações", "Atalhos do teclado", "KeyboardIcon", "F1", OpenShortcuts),
            new("Telas", "Início", "HomeIcon", "Ctrl+1", OpenHome),
            new("Telas", "Importações", "ImportsIcon", "Ctrl+2", () => Open("imports")),
            new("Telas", "Estoque", "InventoryIcon", "Ctrl+3", () => Open("inventory")),
            new("Telas", "Lia", "AssistantIcon", "Ctrl+4", () => Open("assistant"), "Assistente"),
            new("Telas", "Preferências", "SettingsIcon", "Ctrl+5", OpenPreferences),
        ];
    }

    /// <summary>A lista fechada do que o Assistente pode acionar. Nada aqui altera dados.</summary>
    private void Execute(AssistantCommand command)
    {
        switch (command)
        {
            case AssistantCommand.OpenHome:
                OpenHome();
                break;
            case AssistantCommand.OpenImports:
                Open("imports");
                break;
            case AssistantCommand.OpenInventory:
                Open("inventory");
                break;
            case AssistantCommand.OpenAssistant:
                Open("assistant");
                break;
            case AssistantCommand.OpenPreferences:
                OpenPreferences();
                break;
            case AssistantCommand.UseLightTheme:
                Preferences.Theme = (int)ThemePreference.Light;
                break;
            case AssistantCommand.UseDarkTheme:
                Preferences.Theme = (int)ThemePreference.Dark;
                break;
            case AssistantCommand.UseSystemTheme:
                Preferences.Theme = (int)ThemePreference.System;
                break;
        }
    }

    private void OnSynchronizationChanged()
    {
        Preferences.Refresh();
        var running = _coordinator.IsRunning;
        Imports.ReportAcquisition(running, _coordinator.Progress, Preferences.HasFailure ? Preferences.StateDetail : "");
        if (!running)
        {
            _ = Imports.OnRevisionMayHaveChangedAsync();
        }
    }
}
