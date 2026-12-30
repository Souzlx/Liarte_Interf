using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Desktop.Services;
using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Assistant.UI.ViewModels;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.UI.ViewModels;
using LIARTE.Modules.Inventory.UI.ViewModels;
using LIARTE.Modules.UI.ViewModels;
using Microsoft.Extensions.Logging;

namespace LIARTE.Desktop.ViewModels;

/// <summary>Janela principal: menu, módulo aberto, busca, Lia ao lado, atalhos, comandos do Assistente e avisos de atualização da base e do aplicativo.</summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private readonly ModuleRegistry _modules;
    private readonly SyncCoordinator _coordinator;
    private readonly AppProfile _profile;
    private readonly IImportReader _reader;
    private readonly ILogger<ShellViewModel> _logger;
    private (string Digest, MonthRange Coverage, FilterOptions Options)? _names;
    private ObservableObject? _productFrom;

    private readonly IAppUpdates _updates;
    private readonly UpdateWatch _watch;
    private readonly CancellationTokenSource _closing = new();

    /// <summary>Versão pronta para instalar; nula quando não há.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdate))]
    private string? _readyVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHome), nameof(IsImports), nameof(IsInventory), nameof(IsAssistant), nameof(IsPreferences), nameof(ShowsLia), nameof(ShowsLiaButton), nameof(SidePanel))]
    private ObservableObject _page;

    [ObservableProperty]
    private bool _showsShortcuts;

    /// <summary>O usuário abriu a Lia ao lado da tela.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLia), nameof(ShowsLiaButton), nameof(SidePanel))]
    private bool _isLiaOpen;

    /// <summary>A janela tem largura para a tela e a Lia juntas. Sem ela, a Lia abre na tela inteira.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLia), nameof(ShowsLiaButton), nameof(SidePanel))]
    private bool _hasRoomForLia = true;

    public ShellViewModel(
        AppProfile profile, IImportReader reader, ModuleRegistry modules, SyncCoordinator coordinator, HomeViewModel home, ImportsViewModel imports, InventoryViewModel inventory, AssistantViewModel assistant,
        PreferencesViewModel preferences, IAppUpdates updates, TimeProvider time, ILogger<ShellViewModel> logger)
    {
        (_reader, _logger) = (reader, logger);
        _updates = updates;
        _watch = new UpdateWatch(updates, time);
        _profile = profile;
        _modules = modules;
        _coordinator = coordinator;
        Home = home;
        Imports = imports;
        Inventory = inventory;
        Assistant = assistant;
        Preferences = preferences;
        _page = home;
        Palette = new PaletteViewModel(Entries, Ask);
        preferences.ShortcutsRequested += OpenShortcuts;
        imports.Saved.OpenRequested += _ => Page = Imports!;
        Home.SelectionRequested += (selection, metric) => _ = ShowSelectionAsync(selection, metric);
        Home.ProductRequested += (code, months) => _ = ShowProductAsync(code, months);
        Home.InventoryRequested += alerts =>
        {
            Show(Inventory!);
            _ = alerts is { } kind ? Inventory!.OpenAlertsAsync(kind) : Task.CompletedTask;
        };
        Imports.ProductClosed += () =>
        {
            if (_productFrom is { } from)
            {
                Page = from;
            }
        };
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
            _ = RefreshNamesAsync();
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
    public bool ShowsLia => IsLiaOpen && HasRoomForLia && !IsAssistant;
    public bool ShowsLiaButton => !ShowsLia && !IsAssistant;

    /// <summary>A conversa ao lado; nula quando fechada, para que só uma tela a mostre por vez.</summary>
    public AssistantViewModel? SidePanel => ShowsLia ? Assistant : null;

    /// <summary>A tela lê a base local primeiro; a atualização começa depois e corre em segundo plano.</summary>
    public async Task StartAsync()
    {
        Preferences.Refresh();
        await Task.WhenAll(Imports.InitializeAsync(), Inventory.InitializeAsync());
        await RefreshNamesAsync();
        _coordinator.Start();
        _ = WatchUpdatesAsync();
    }

    private async Task WatchUpdatesAsync()
    {
        try
        {
            ReadyVersion = await _watch.WaitAsync(_closing.Token);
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
    private void OpenHome() => Show(Home);

    private void Show(ObservableObject page)
    {
        CloseOverlays();
        Page = page;
    }

    [RelayCommand]
    private void ToggleLia()
    {
        CloseOverlays();
        if (HasRoomForLia)
        {
            IsLiaOpen = !ShowsLia && !IsAssistant;
        }
        else
        {
            Page = Assistant;
        }
    }

    [RelayCommand]
    private void CloseLia() => IsLiaOpen = false;

    /// <summary>Pergunta escrita na busca.</summary>
    private void Ask(string question)
    {
        if (!ShowsLia && !IsAssistant)
        {
            ToggleLia();
        }

        Assistant.AskExampleCommand.Execute(question);
    }

    private async Task ShowSelectionAsync(Selection selection, ChartMetric metric)
    {
        Imports.Metric = metric;
        await Imports.OpenAsync(selection, showsRecords: false);
        Page = Imports;
    }

    /// <summary>Voltar, na página do produto, leva à tela de onde ela foi aberta.</summary>
    private async Task ShowProductAsync(string code, MonthRange? months = null)
    {
        var from = Page;
        await Imports.OpenProductAsync(code, ImportBase.General, months);
        Page = Imports;
        _productFrom = from == Imports ? null : from;
    }

    /// <summary>Início e nomes da busca, relidos quando a base local muda.</summary>
    private async Task RefreshNamesAsync()
    {
        await Home.RefreshAsync();
        try
        {
            if (await _reader.GetActiveRevisionAsync(CancellationToken.None) is not { } active)
            {
                _names = null;
            }
            else if (active.Digest != _names?.Digest)
            {
                _names = (active.Digest, active.Coverage, await _reader.GetOptionsAsync(active.Coverage, ImportBase.General, CancellationToken.None));
                Palette.Reload();
            }
        }
        catch (Exception exception) when (exception is ImportStoreException or CoverageUnavailableException)
        {
            _logger.LogWarning("Os nomes da busca não foram lidos: {Message}", exception.Message);
        }
    }

    [RelayCommand]
    private void Open(string module)
    {
        if (_modules.CanOpen(module))
        {
            if (module == "imports" && IsImports)
            {
                // Já em Importações, o menu volta da página do produto para a consulta.
                Imports.Product = null;
            }

            Show(module switch
            {
                "inventory" => Inventory,
                "assistant" => Assistant,
                _ => Imports,
            });
        }
    }

    [RelayCommand]
    private void OpenPreferences()
    {
        Preferences.Refresh();
        Show(Preferences);
    }

    /// <summary>Refaz a consulta na base local.</summary>
    [RelayCommand]
    private Task RefreshAsync() => Imports.RetryCommand.ExecuteAsync(null);

    [RelayCommand]
    private void SaveQuery()
    {
        if (IsImports && Imports.HasProduct)
        {
            Imports.FollowCommand.Execute(null);
        }
        else
        {
            OpenMenu(ImportsMenu.SaveQuery);
        }
    }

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

    partial void OnPageChanged(ObservableObject value)
    {
        _productFrom = null;
        CloseOverlays();
    }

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
        var products = (_names?.Options.Codes ?? []).Select(product => new PaletteEntry("Produtos", product.Name, "", "", () => _ = ShowProductAsync(product.Code), Detail: product.Code, IsListed: false));
        var countries = (_names?.Options.Countries ?? []).Select(country => new PaletteEntry("Países", country, "", "", () => _ = ShowSelectionAsync(
            new Selection { Period = PeriodFilter.Default(_names!.Value.Coverage), Countries = [country] }, ChartMetric.Value), IsListed: false));
        PaletteEntry Part(string title, Action open, string alias = "") => new("Telas", title, "", "", open, alias, IsListed: false);
        void ShowImports(int section)
        {
            Imports.Product = null;
            Imports.Section = section;
            Show(Imports);
        }

        void ShowInventory(int section)
        {
            Inventory.Section = section;
            Show(Inventory);
        }

        return
        [
            .. saved, .. products, .. countries,
            new("Telas", "Início", "HomeIcon", "Ctrl+1", OpenHome),
            new("Telas", "Importações", "ImportsIcon", "Ctrl+2", () => Open("imports")),
            new("Telas", "Estoque", "InventoryIcon", "Ctrl+3", () => Open("inventory")),
            new("Telas", "Lia", "AssistantIcon", "Ctrl+4", () => Open("assistant"), "Assistente"),
            new("Telas", "Preferências", "SettingsIcon", "Ctrl+5", OpenPreferences),
            Part("Importações: compras", () => ShowImports(1), "Preços por origem"), Part("Importações: registros", () => ShowImports(2)),
            Part("Estoque: posições", () => ShowInventory(1)), Part("Estoque: produtos", () => ShowInventory(2), "Desempenho Giro"),
            Part("Estoque: comparar", () => ShowInventory(3), "Comparação"), Part("Estoque: alertas", () => ShowInventory(4), "Avisos Parados Cobertura"),
            new("Ações", "Salvar consulta", "SaveIcon", "Ctrl+S", SaveQuery),
            new("Ações", "Exportar", "ExportIcon", "Ctrl+E", Export),
            new("Ações", dark ? "Usar tema claro" : "Usar tema escuro", "SettingsIcon", "", () => Preferences.Theme = (int)(dark ? ThemePreference.Light : ThemePreference.Dark)),
            new("Ações", "Tela cheia", "FullScreenIcon", "F11", () => FullScreenRequested?.Invoke()),
            new("Ações", "Atalhos do teclado", "KeyboardIcon", "F1", OpenShortcuts),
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
            _ = RefreshNamesAsync();
        }
    }
}
