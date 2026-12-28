using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LIARTE.Desktop.Services;
using LIARTE.Desktop.ViewModels;
using LIARTE.Desktop.Views;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.UI.ViewModels;
using LIARTE.Modules.Imports.UI.Views;
using static LIARTE.Desktop.Tests.AcceptanceTests;

namespace LIARTE.Desktop.Tests;

/// <summary>Consultas salvas, tamanho da interface, atalhos, "Ir para" e cor de destaque.</summary>
public sealed class ComfortTests
{
    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(1440, 900, true)]
    [InlineData(960, 600, false)]
    public async Task Salvar_abrir_renomear_e_excluir_uma_consulta(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        Section(host, 0);
        await FilterAsync(host, "China");
        var imports = host.Shell.Imports;
        var china = imports.View!.Result.Analysis.Total;

        // O atalho abre o painel com um nome sugerido e o período que acompanha a base.
        window.KeyPressQwerty(PhysicalKey.S, RawInputModifiers.Control);
        var (popup, content) = SavePanel(window);
        Assert.Equal(("China", true, "Sempre os últimos 12 meses"), (imports.Saved.Name, imports.Saved.IsRolling, imports.Saved.RollingLabel));
        Assert.Equal("China", content.GetVisualDescendants().OfType<TextBox>().Single().Text);
        Capture(popup, $"consulta-painel-{width}-{dark}");
        Press(popup, content.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Cancelar"));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((false, 0), (SaveButton(window).Flyout!.IsOpen, imports.Saved.Items.Count));
        window.KeyPressQwerty(PhysicalKey.S, RawInputModifiers.Control);
        (popup, _) = SavePanel(window);
        popup.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.False(SaveButton(window).Flyout!.IsOpen);
        Assert.True(Assert.Single(imports.Saved.Items).IsActive);
        Capture(window, $"consulta-ativa-{width}-{dark}");

        // Mudar um filtro sai da consulta salva sem alterá-la; o clique volta a ela, com os mesmos números.
        await imports.ClearFiltersCommand.ExecuteAsync(null);
        Assert.False(imports.Saved.Items[0].IsActive);
        Click(window, "Consulta salva China");
        await TestApp.WaitUntilAsync(() => !imports.IsLoading && imports.Saved.IsSaved, "consulta aberta");
        Assert.Equal(["China"], imports.View.Result.Selection.Countries);
        Assert.Equal(china, imports.View.Result.Analysis.Total);

        // Continua depois de reabrir; renomear e excluir usam o mesmo painel.
        (host, window) = await profile.OpenAsync(width, height);
        imports = host.Shell.Imports;
        Section(host, 0);
        Assert.True(Assert.Single(imports.Saved.Items).IsActive);
        Click(window, "Consulta salva");
        (popup, content) = SavePanel(window);
        imports.Saved.Name = "Compras da China";
        popup.UpdateLayout();
        Press(popup, content.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Salvar"));
        Assert.Equal("Compras da China", Assert.Single(imports.Saved.Items).Name);
        Click(window, "Consulta salva");
        (popup, content) = SavePanel(window);
        Press(popup, content.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Excluir"));
        Assert.Empty(imports.Saved.Items);
        Assert.False(imports.Saved.IsSaved);
        await profile.CloseAsync();
        Assert.Empty(new Modules.Imports.Application.JsonSavedQueryStore(Path.Combine(profile.Folder, "dados", "consultas-salvas.json")).Load());
    }

    /// <summary>Uma consulta "sempre os últimos 12 meses" anda com a base; uma fixa, não.</summary>
    [AvaloniaFact]
    public async Task Mes_novo_so_muda_a_consulta_que_acompanha_a_base()
    {
        await using var profile = new TestProfile();
        var (host, _) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        var imports = host.Shell.Imports;
        Save(imports.Saved, "Acompanha", rolling: true);
        await FilterAsync(host, "China");
        Save(imports.Saved, "Fixa", rolling: false);
        host.Shell.Preferences.PublishSimulatedCommand.Execute(null);
        host.Shell.Preferences.UpdateCommand.Execute(null);
        await TestApp.WaitUntilAsync(() => imports.IsOutdated, "mês novo");
        foreach (var (name, start, end) in new[] { ("Acompanha", "2025-11", "2026-10"), ("Fixa", "2025-10", "2026-09") })
        {
            imports.Saved.OpenCommand.Execute(imports.Saved.Items.Single(item => item.Name == name));
            await TestApp.WaitUntilAsync(() => !imports.IsLoading && imports.Saved.Active?.Name == name, name);
            Assert.Equal((start, end), (imports.View!.Result.Selection.Period.Start.ToString(), imports.View.Result.Selection.Period.End.ToString()));
        }
    }

    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(1920, 1040, true)]
    public async Task Tamanho_da_interface_amplia_tudo_e_e_lembrado(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        Section(host, 0);
        host.Shell.Imports.IsFiltersOpen = true;
        window.UpdateLayout();
        var normal = FilterMenu(window);
        foreach (var expected in new[] { 110, 125, 150, 150 })
        {
            window.KeyPressQwerty(PhysicalKey.Equal, RawInputModifiers.Control);
            Assert.Equal(expected, host.Shell.Preferences.Scale);
        }

        var large = FilterMenu(window);

        // O tema abre o menu com uma animação de 98 % a 100 % do tamanho. Até onde ela chegou em cada medida depende da máquina.
        Assert.InRange(large.Width / normal.Width, 1.5 * 0.98, 1.5 / 0.98);
        Assert.InRange(large.Height / normal.Height, 1.5 * 0.98, 1.5 / 0.98);

        // As dicas também são janelas próprias.
        var tip = new Border { Width = 100, Height = 20 };
        ToolTip.SetTip(ExportButton(window), tip);
        ToolTip.SetIsOpen(ExportButton(window), true);
        Dispatcher.UIThread.RunJobs();
        var surface = TopLevel.GetTopLevel(tip)!;
        surface.UpdateLayout();
        Assert.Equal(150, tip.TranslatePoint(new Point(100, 0), surface)!.Value.X - tip.TranslatePoint(default, surface)!.Value.X, 1.0);
        ToolTip.SetIsOpen(ExportButton(window), false);
        foreach (var (name, open) in new (string, Action)[]
        {
            ("inicio", () => host.Shell.OpenHomeCommand.Execute(null)), ("resumo", () => Section(host, 0)), ("compras", () => Section(host, 1)), ("registros", () => Section(host, 2)),
            ("estoque", () => Inventory(host, 0)), ("assistente", () => host.Shell.OpenCommand.Execute("assistant")), ("preferencias", () => host.Shell.OpenPreferencesCommand.Execute(null)),
        })
        {
            open();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Capture(window, $"tamanho-150-{name}-{width}");
            Assert.All(window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && button.TemplatedParent is null && !button.Classes.Contains("header")), button =>
                Assert.True(button.TranslatePoint(new Point(button.Bounds.Width, 0), window)!.Value.X <= width + 0.5, $"{name}: '{button.Content}' fora da janela"));
        }

        (host, window) = await profile.OpenAsync(width, height);
        Assert.Equal(150, host.Shell.Preferences.Scale);
        window.KeyPressQwerty(PhysicalKey.Minus, RawInputModifiers.Control);
        Assert.Equal(125, host.Shell.Preferences.Scale);
        window.KeyPressQwerty(PhysicalKey.Digit0, RawInputModifiers.Control);
        Assert.Equal(100, host.Shell.Preferences.Scale);

        // Um valor estranho no arquivo não pode deixar a janela inutilizável, e mudar o tamanho não troca o tema.
        host.Shell.Preferences.Theme = (int)ThemePreference.Dark;
        host.Shell.OpenPreferencesCommand.Execute(null);
        window.UpdateLayout();
        window.GetVisualDescendants().OfType<ListBox>().Single(list => AutomationProperties.GetName(list) == "Tamanho da interface").SelectedIndex = 1;
        await profile.CloseAsync();
        var file = AppProfile.Resolve("demo", profile.Folder).SettingsFile;
        Assert.Equal(new UserSettings(ThemePreference.Dark, 110), new UserSettingsStore(file).Load());
        await File.WriteAllTextAsync(file, """{"Theme":"Light","Scale":4000}""", TestContext.Current.CancellationToken);
        Assert.Equal(new UserSettings(ThemePreference.Light, 100), new UserSettingsStore(file).Load());
        await File.WriteAllTextAsync(file, """{"Theme":"Light"}""", TestContext.Current.CancellationToken);
        Assert.Equal(100, new UserSettingsStore(file).Load().Scale);
    }

    /// <summary>A lista mostrada ao usuário é a que é testada: um atalho novo sem ação falha aqui.</summary>
    [AvaloniaFact]
    public async Task Cada_atalho_da_lista_funciona()
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        var shell = host.Shell;
        void Press(PhysicalKey key, bool control = true)
        {
            window.KeyPressQwerty(key, control ? RawInputModifiers.Control : RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        var checks = new Dictionary<string, Func<Task>>
        {
            ["Buscar"] = () => { Press(PhysicalKey.K); Assert.True(shell.Palette.IsOpen); Press(PhysicalKey.K); Assert.False(shell.Palette.IsOpen); return Task.CompletedTask; },
            ["Lia ao lado"] = () => { Press(PhysicalKey.L); Assert.True(shell.ShowsLia); Press(PhysicalKey.L); Assert.False(shell.ShowsLia); return Task.CompletedTask; },
            ["Salvar consulta"] = () => { shell.OpenHomeCommand.Execute(null); Press(PhysicalKey.S); Assert.True(SaveButton(window).Flyout!.IsOpen); SaveButton(window).Flyout!.Hide(); return Task.CompletedTask; },
            ["Exportar"] = () => { shell.OpenHomeCommand.Execute(null); Press(PhysicalKey.E); Assert.True(shell.IsImports); Assert.True(ExportButton(window).Flyout!.IsOpen); ExportButton(window).Flyout!.Hide(); return Task.CompletedTask; },
            ["Atualizar"] = async () => { var before = shell.Imports.View; Press(PhysicalKey.F5, control: false); await TestApp.WaitUntilAsync(() => !shell.Imports.IsLoading && shell.Imports.View != before, "atualização"); },
            ["Aumentar"] = () => { Press(PhysicalKey.Equal); Assert.Equal(110, shell.Preferences.Scale); return Task.CompletedTask; },
            ["Diminuir"] = () => { shell.Preferences.Scale = 125; Press(PhysicalKey.Minus); Assert.Equal(110, shell.Preferences.Scale); return Task.CompletedTask; },
            ["Voltar a 100 %"] = () => { shell.Preferences.Scale = 125; Press(PhysicalKey.Digit0); Assert.Equal(100, shell.Preferences.Scale); return Task.CompletedTask; },
            ["Início"] = () => { Press(PhysicalKey.Digit1); Assert.True(shell.IsHome); return Task.CompletedTask; },
            ["Importações"] = () => { Press(PhysicalKey.Digit2); Assert.True(shell.IsImports); return Task.CompletedTask; },
            ["Estoque"] = () => { Press(PhysicalKey.Digit3); Assert.True(shell.IsInventory); return Task.CompletedTask; },
            ["Lia"] = () => { Press(PhysicalKey.Digit4); Assert.True(shell.IsAssistant); return Task.CompletedTask; },
            ["Preferências"] = () => { Press(PhysicalKey.Digit5); Assert.True(shell.IsPreferences); return Task.CompletedTask; },
            ["Tela cheia"] = () => { Press(PhysicalKey.F11, control: false); Assert.Equal(WindowState.FullScreen, window.WindowState); return Task.CompletedTask; },
            ["Sair ou cancelar"] = () =>
            {
                // Esc fecha primeiro o que está por cima; só depois sai da tela cheia.
                window.WindowState = WindowState.FullScreen;
                Press(PhysicalKey.K);
                Press(PhysicalKey.Escape, control: false);
                Assert.Equal((false, WindowState.FullScreen), (shell.Palette.IsOpen, window.WindowState));
                Press(PhysicalKey.Escape, control: false);
                Assert.Equal(WindowState.Normal, window.WindowState);
                return Task.CompletedTask;
            },
            ["Atalhos"] = () => { Press(PhysicalKey.F1, control: false); Assert.True(shell.ShowsShortcuts); Press(PhysicalKey.Escape, control: false); Assert.False(shell.ShowsShortcuts); return Task.CompletedTask; },
        };
        var listed = Shortcuts.Actions.Concat(Shortcuts.Screens).SelectMany(group => group.Shortcuts).ToArray();
        Assert.Equal(checks.Keys.Order(), listed.Select(shortcut => shortcut.Title).Order());
        foreach (var shortcut in listed)
        {
            await checks[shortcut.Title]();
        }
    }

    [AvaloniaTheory]
    [InlineData(1440, 900, 100, false)]
    [InlineData(1440, 900, 150, true)]
    [InlineData(760, 560, 100, true)]
    public async Task Buscar_encontra_e_abre_so_com_o_teclado(double width, double height, int scale, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        var shell = host.Shell;
        shell.Preferences.Scale = scale;
        await FilterAsync(host, "China");
        Save(shell.Imports.Saved, "Compras da China", rolling: true);
        await shell.Imports.ClearFiltersCommand.ExecuteAsync(null);
        var name = $"{width}-{scale}-{dark}";

        void Key(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            window.KeyPressQwerty(key, modifiers);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        void Type(string text)
        {
            window.KeyTextInput(text);
            Dispatcher.UIThread.RunJobs();
        }

        Key(PhysicalKey.K, RawInputModifiers.Control);
        Assert.IsType<TextBox>(window.FocusManager!.GetFocusedElement());
        Assert.Equal("Compras da China", shell.Palette.Selected?.Title);
        Capture(window, "buscar-" + name);
        Key(PhysicalKey.ArrowUp);
        Assert.Equal("Atalhos do teclado", shell.Palette.Selected?.Title);
        var last = window.GetVisualDescendants().OfType<Button>().Single(button => button.DataContext == shell.Palette.Selected);
        Assert.InRange(last.TranslatePoint(new Point(0, last.Bounds.Height), window)!.Value.Y, 0, window.ClientSize.Height);
        Key(PhysicalKey.ArrowDown);
        Assert.Equal("Compras da China", shell.Palette.Selected?.Title);
        Type("zzz");
        Assert.Equal("Perguntar à Lia: zzz", shell.Palette.Selected?.Title);
        Key(PhysicalKey.Escape);
        Assert.False(shell.Palette.IsOpen);

        // Sem acento, sem maiúsculas e em qualquer ordem.
        Key(PhysicalKey.K, RawInputModifiers.Control);
        Type("assist");
        Assert.Equal("Lia", shell.Palette.Selected?.Title);
        Key(PhysicalKey.Enter);
        Assert.True(shell.IsAssistant);
        shell.OpenHomeCommand.Execute(null);
        Key(PhysicalKey.K, RawInputModifiers.Control);
        Type("lia");
        Key(PhysicalKey.Enter);
        Assert.True(shell.IsAssistant);
        Key(PhysicalKey.K, RawInputModifiers.Control);
        Type("preferenc");
        Key(PhysicalKey.Enter);
        Assert.True(shell.IsPreferences);
        Key(PhysicalKey.K, RawInputModifiers.Control);
        Type("china compras");
        Key(PhysicalKey.Enter);
        await TestApp.WaitUntilAsync(() => shell.IsImports && !shell.Imports.IsLoading && shell.Imports.Saved.IsSaved, "consulta aberta");
        Assert.Equal(["China"], shell.Imports.View!.Result.Selection.Countries);

        // Um clique fora fecha; um clique em uma entrada executa.
        Key(PhysicalKey.K, RawInputModifiers.Control);
        window.MouseDown(new Point(6, window.ClientSize.Height - 6), MouseButton.Left);
        window.MouseUp(new Point(6, window.ClientSize.Height - 6), MouseButton.Left);
        Assert.False(shell.Palette.IsOpen);
        Key(PhysicalKey.K, RawInputModifiers.Control);
        Type("atalhos");
        Press(window, window.GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains("entry") && button.IsEffectivelyVisible));
        Assert.True(shell.ShowsShortcuts);
        window.UpdateLayout();
        Capture(window, "atalhos-" + name);
        Click(window, "Fechar");
        Assert.False(shell.ShowsShortcuts);
    }

    /// <summary>O destaque precisa ser distinto das outras barras também com protanopia, deuteranopia e tritanopia.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Destaque_do_grafico_se_distingue_com_daltonismo(bool dark)
    {
        double[][][] visions =
        [
            [[1, 0, 0], [0, 1, 0], [0, 0, 1]],
            [[0.152286, 1.052583, -0.204868], [0.114503, 0.786281, 0.099216], [-0.003882, -0.048116, 1.051998]],
            [[0.367322, 0.860646, -0.227968], [0.280085, 0.672501, 0.047413], [-0.011820, 0.042940, 0.968881]],
            [[1.255528, -0.076749, -0.178779], [-0.078411, 0.930809, 0.147602], [0.004733, 0.691367, 0.303900]],
        ];
        var theme = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        Color Token(string key) => Application.Current!.TryGetResource(key, theme, out var brush) ? ((ISolidColorBrush)brush!).Color : throw new KeyNotFoundException(key);
        Assert.All(visions, vision =>
        {
            var (bar, highlight) = (Perceived(Token("PrimaryBrush"), vision), Perceived(Token("HighlightBrush"), vision));
            var distance = Math.Sqrt(bar.Zip(highlight, (a, b) => (a - b) * (a - b)).Sum());
            Assert.True(distance >= 0.15, $"diferença de {distance:0.000}");
        });
    }

    /// <summary>Cor como a visão indicada a percebe, em OKLab.</summary>
    private static double[] Perceived(Color color, double[][] vision)
    {
        static double Linear(byte channel) => channel / 255d is var value && value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        double[] rgb = [Linear(color.R), Linear(color.G), Linear(color.B)];
        double[] seen = [.. vision.Select(row => Math.Clamp(row.Zip(rgb, (a, b) => a * b).Sum(), 0, 1))];
        var (l, m, s) = (
            Math.Cbrt((0.4122214708 * seen[0]) + (0.5363325363 * seen[1]) + (0.0514459929 * seen[2])),
            Math.Cbrt((0.2119034982 * seen[0]) + (0.6806995451 * seen[1]) + (0.1073969566 * seen[2])),
            Math.Cbrt((0.0883024619 * seen[0]) + (0.2817188376 * seen[1]) + (0.6299787005 * seen[2])));
        return
        [
            (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s),
            (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s),
            (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s),
        ];
    }

    private static async Task FilterAsync(AppHost host, string country)
    {
        var countries = host.Shell.Imports.Countries;
        countries.Begin();
        countries.Visible.Single(option => option.Value == country).IsSelected = true;
        await countries.ApplyCommand.ExecuteAsync(null);
    }

    private static void Save(SavedQueriesViewModel saved, string name, bool rolling)
    {
        saved.Begin();
        (saved.Name, saved.IsRolling) = (name, rolling);
        saved.SaveCommand.Execute(null);
        Assert.Equal("", saved.Error);
    }

    private static Button SaveButton(MainWindow window) => Named(window, "SaveButton");

    private static Button ExportButton(MainWindow window) => Named(window, "ExportButton");

    private static Button Named(MainWindow window, string name) =>
        window.GetVisualDescendants().OfType<ImportsView>().Single().GetVisualDescendants().OfType<Button>().Single(button => button.Name == name);

    private static (TopLevel Popup, Control Content) SavePanel(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var content = (Control)((Flyout)SaveButton(window).Flyout!).Content!;
        var popup = TopLevel.GetTopLevel(content);
        Assert.NotNull(popup);
        popup.UpdateLayout();
        return (popup, content);
    }

    /// <summary>Tamanho na tela do menu de origens aberto.</summary>
    private static Size FilterMenu(MainWindow window)
    {
        Click(window, "Origens");
        var pill = window.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Origens");
        var content = (Control)((Flyout)pill.Flyout!).Content!;
        var popup = TopLevel.GetTopLevel(content)!;
        popup.UpdateLayout();
        var size = new Rect(content.TranslatePoint(default, popup)!.Value, content.TranslatePoint(new Point(content.Bounds.Width, content.Bounds.Height), popup)!.Value).Size;
        pill.Flyout!.Hide();
        Dispatcher.UIThread.RunJobs();
        return size;
    }
}
