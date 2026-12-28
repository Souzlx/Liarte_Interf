using System.Numerics;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using LIARTE.Design.Controls;
using LIARTE.Desktop.Services;
using LIARTE.Desktop.Views;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.UI.Views;
using LIARTE.Tools;

namespace LIARTE.Desktop.Tests;

/// <summary>Fluxo de aceite da Fase 01 com janela, SQLite e sincronização verdadeiros; só a fonte é simulada.</summary>
public sealed class AcceptanceTests
{
    [AvaloniaFact]
    public async Task Consultar_filtrar_reabrir_sem_rede_e_preservar_a_revisao_apos_falha()
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        await TestApp.WaitUntilAsync(() => host.Shell.Home.HasMonth, "mês do Início");

        Click(window, "Importações");
        var imports = host.Shell.Imports;
        Assert.Single(window.GetVisualDescendants().OfType<ImportsView>());
        var all = imports.View!.Result;

        // Filtra pela própria lista da interface e confere o resumo contra os registros gravados.
        imports.Countries.Begin();
        imports.Countries.Visible.Single(option => option.Value == "China").IsSelected = true;
        imports.PageSize = 200;
        await TestApp.WaitUntilAsync(() => !imports.IsLoading && imports.View!.Result.Selection.PageSize == 200, "tamanho da página");
        imports.Countries.Begin();
        imports.Countries.Visible.Single(option => option.Value == "China").IsSelected = true;
        await imports.Countries.ApplyCommand.ExecuteAsync(null);
        var filtered = imports.View!.Result;
        Assert.True(filtered.Analysis.Total.Records < all.Analysis.Total.Records);
        Assert.Equal(filtered.Analysis.Total.Records, filtered.Records.Total);
        var sum = BigInteger.Zero;
        for (var page = 1; ; page++)
        {
            sum = imports.View!.Result.Records.Rows.Aggregate(sum, (total, row) => total + row.ValueCents);
            Assert.All(imports.View.Records, row => Assert.Equal("China", row.Country));
            if (!imports.NextPageCommand.CanExecute(null))
            {
                break;
            }

            await imports.NextPageCommand.ExecuteAsync(null);
        }

        Assert.Equal(filtered.Analysis.Total.ValueCents, sum);
        Assert.Equal(filtered.Analysis.Total.ValueCents, filtered.Analysis.Months.Aggregate(BigInteger.Zero, (total, month) => total + month.Total.ValueCents));
        Assert.Equal(imports.ChartPoints.Reverse().Select(point => point.Text), imports.View.Months.Select(month => month.Value));

        // Reabre: mesma revisão, mesmo filtro e mesmos números, sem nova aquisição.
        (host, window) = await profile.OpenAsync();
        var reopened = host.Shell.Imports.View!.Result;
        Assert.Equal(filtered.Revision, reopened.Revision);
        Assert.Equal(["China"], reopened.Selection.Countries);
        Assert.Equal(filtered.Analysis.Total, reopened.Analysis.Total);

        // Atualização com falha: o estado informa o problema e a revisão anterior continua consultável.
        var preferences = host.Shell.Preferences;
        Click(window, "Preferências");
        preferences.PublishSimulatedCommand.Execute(null);
        preferences.Scenario = 1;
        Click(window, "Verificar atualizações");
        await TestApp.WaitUntilAsync(() => preferences.HasFailure && !preferences.IsUpdating, "falha informada");
        Assert.Contains("continua disponível", preferences.StateDetail);
        await host.Shell.Imports.RetryCommand.ExecuteAsync(null);
        Assert.Equal(filtered.Revision, host.Shell.Imports.View!.Result.Revision);
        Assert.Equal(filtered.Analysis.Total, host.Shell.Imports.View.Result.Analysis.Total);

        // A tentativa seguinte retoma e ativa a nova revisão; a tela avisa antes de trocar os números.
        Click(window, "Verificar atualizações");
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.IsOutdated, "aviso de revisão nova");
        Assert.Equal(filtered.Revision, host.Shell.Imports.View.Result.Revision);
        await host.Shell.Imports.ReloadCommand.ExecuteAsync(null);
        Assert.Equal("2026-10", host.Shell.Imports.View.Result.Selection.Period.End.ToString());
        Assert.False(host.Shell.Imports.IsOutdated);
    }

    [AvaloniaFact]
    public async Task Perfil_de_trabalho_explica_a_falha_e_carrega_na_nova_tentativa()
    {
        using var rows = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "fixtures", "linhas.json"), TestContext.Current.CancellationToken));
        var transport = new RefusingThenAnswering(new SimulatedComexHandler(rows.RootElement));
        await using var profile = new TestProfile("padrao", transport);
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.EmptyMessage.Length > 0 && !host.Shell.Imports.IsAcquiring, "falha da primeira carga");
        Assert.False(host.Shell.IsDemo);
        Assert.True(host.Shell.Imports.ShowsCoverageMissing);
        Assert.Contains("recusou a consulta", host.Shell.Imports.EmptyMessage);
        Assert.False(Directory.Exists(Path.Combine(profile.Folder, "dados", "copias")));

        host.Shell.OpenCommand.Execute("imports");
        transport.Answers = true;
        Click(window, "Tentar de novo");
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "carga completa");
        Assert.Equal("1997-01", host.Shell.Imports.View!.Result.Revision.Coverage.Start.ToString());
        Assert.Equal("2026-09", host.Shell.Imports.View.Result.Revision.Coverage.End.ToString());
        await TestApp.WaitUntilAsync(() => Directory.Exists(Path.Combine(profile.Folder, "dados", "copias")), "cópia de segurança");
    }

    [AvaloniaFact]
    public async Task Trocar_a_base_mantem_a_metrica_visivel_no_seletor()
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.OpenCommand.Execute("imports");
        window.UpdateLayout();
        var selector = window.GetVisualDescendants().OfType<ListBox>().Single(box => AutomationProperties.GetName(box) == "Métrica do gráfico");
        foreach (var (target, label) in new[] { (Modules.Imports.Domain.ImportBase.Municipal, "Valor FOB"), (Modules.Imports.Domain.ImportBase.General, "Valor CIF") })
        {
            await host.Shell.Imports.SelectBaseCommand.ExecuteAsync(target);
            await TestApp.WaitUntilAsync(() => !host.Shell.Imports.IsLoading, "troca de base");
            window.UpdateLayout();
            Assert.Equal((label, label), ((selector.SelectedItem as ListBoxItem)?.Content, host.Shell.Imports.MetricLabel));
        }
    }

    [AvaloniaFact]
    public async Task Versao_baixada_so_e_instalada_por_comando()
    {
        var updates = new FakeUpdates();
        await using var profile = new TestProfile(updates: updates);
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => updates.Checks == 1, "verificação ao abrir");
        await TestApp.WaitUntilAsync(() => host.Shell.HasUpdate, "aviso de versão nova");
        Assert.Equal(0, updates.Applied);
        var closing = false;
        host.Shell.RestartRequested += () => closing = true;
        window.UpdateLayout();
        Capture(window, "atualizar-claro");
        host.Shell.InstallUpdateCommand.Execute(null);
        Assert.Equal(1, updates.Applied);
        Assert.True(closing);
    }

    private sealed class FakeUpdates : IAppUpdates
    {
        public int Checks { get; private set; }
        public int Applied { get; private set; }
        public string? Ready => Checks > 0 ? "6.0.1" : null;

        public Task CheckAsync(CancellationToken cancellationToken)
        {
            Checks++;
            return Task.CompletedTask;
        }

        public void ApplyAndRestart() => Applied++;
    }

    private sealed class RefusingThenAnswering(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        public bool Answers { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Answers ? base.SendAsync(request, cancellationToken) : Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden));
    }

    [AvaloniaFact]
    public async Task Teclado_navega_e_le_o_grafico()
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        window.KeyPressQwerty(PhysicalKey.Digit2, RawInputModifiers.Control);
        Assert.True(host.Shell.IsImports);
        window.UpdateLayout();
        var chart = window.GetVisualDescendants().OfType<ColumnChart>().Single();
        Assert.True(chart.Focus());
        window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
        Assert.Contains("set/26", AutomationProperties.GetName(chart));
        Assert.Contains("US$", AutomationProperties.GetName(chart));
        window.KeyPressQwerty(PhysicalKey.Digit3, RawInputModifiers.Control);
        Assert.True(host.Shell.IsInventory);
        window.KeyPressQwerty(PhysicalKey.Digit4, RawInputModifiers.Control);
        Assert.True(host.Shell.IsAssistant);
        window.KeyPressQwerty(PhysicalKey.Digit5, RawInputModifiers.Control);
        Assert.True(host.Shell.IsPreferences);
        window.KeyPressQwerty(PhysicalKey.Digit1, RawInputModifiers.Control);
        Assert.True(host.Shell.IsHome);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Filtro_aberto_busca_seleciona_e_aplica(bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.OpenCommand.Execute("imports");
        Click(window, "Filtros");
        Click(window, "Produtos");
        var pill = window.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Produtos");
        var content = (Control)((Flyout)pill.Flyout!).Content!;
        var popup = TopLevel.GetTopLevel(content)!;
        var search = content.GetVisualDescendants().OfType<TextBox>().Single();
        search.Focus();
        popup.KeyTextInput("álcool iso");
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        popup.UpdateLayout();
        var option = Assert.Single(content.GetVisualDescendants().OfType<CheckBox>(), item => item.IsEffectivelyVisible);
        option.IsChecked = true;
        Capture(popup, $"filtro-{(dark ? "escuro" : "claro")}");
        popup.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.View!.Result.Selection.Codes.Count == 1, "filtro aplicado");
        Assert.Equal(["29051220"], host.Shell.Imports.View!.Result.Selection.Codes);
        Assert.All(host.Shell.Imports.View.Result.Records.Rows, row => Assert.Equal("29051220", row.Fact.Code));
    }

    /// <summary>Regressão: fechar o menu no próprio clique impedia o comando do botão.</summary>
    [AvaloniaFact]
    public async Task Botoes_dos_menus_executam_com_o_mouse()
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        var imports = host.Shell.Imports;
        Section(host, 0);
        window.UpdateLayout();
        Click(window, "Filtros");
        void Choose(string pill, Func<Button, bool> choice)
        {
            Click(window, pill);
            var flyout = (Flyout)window.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == pill).Flyout!;
            var content = (Control)flyout.Content!;
            Press(TopLevel.GetTopLevel(content)!, content.GetVisualDescendants().OfType<Button>().Single(choice));
            Assert.False(flyout.IsOpen);
        }

        Choose("Base de dados", button => button.CommandParameter is Modules.Imports.Domain.ImportBase.Municipal);
        await TestApp.WaitUntilAsync(() => !imports.IsLoading && !imports.View!.HasCosts, "base municipal");
        var end = imports.View!.Result.Selection.Period.End;
        Choose("Período", button =>
        {
            imports.Period.Start = imports.Period.Months.Single(option => option.Month == end);
            return button.Content as string == "Aplicar";
        });
        await TestApp.WaitUntilAsync(() => !imports.IsLoading && imports.View!.Result.Selection.Period.Start == end, "período aplicado");
        Choose("Origens", button =>
        {
            imports.Countries.Visible.Single(option => option.Value == "China").IsSelected = true;
            return button.Content as string == "Aplicar";
        });
        await TestApp.WaitUntilAsync(() => !imports.IsLoading && imports.View!.Result.Selection.Countries.Count == 1, "origem aplicada");
    }

    /// <summary>Todas as origens cabem no cartão, rolando, e um clique em uma delas filtra e desfaz o filtro.</summary>
    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(1093, 614, true)]
    [InlineData(760, 560, false)]
    public async Task Origens_aparecem_todas_e_filtram_com_um_clique(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        var imports = host.Shell.Imports;
        Section(host, 0);
        window.UpdateLayout();
        var before = imports.View!;
        var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().Single(item => item.Name == "OriginsScroll");
        Assert.Equal(before.Result.Analysis.Origins.Count, before.Origins.Count);
        Assert.True(scroll.Bounds.Height <= imports.ChartHeight + 0.5);
        scroll.ScrollToEnd();
        window.UpdateLayout();
        var last = scroll.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == before.Origins[^1].Country);
        Assert.InRange(last.TranslatePoint(default, scroll)!.Value.Y, 0, scroll.Bounds.Height);
        scroll.ScrollToHome();

        Click(window, "China");
        await TestApp.WaitUntilAsync(() => !imports.IsLoading && imports.View!.Result.Selection.Countries.Count == 1, "filtro pela origem");
        window.UpdateLayout();
        Capture(window, $"origens-{width}x{height}");

        // A lista continua com todas, e os números passam a ser os do país escolhido.
        Assert.Equal(before.Origins.Select(origin => (origin.Country, origin.Value)), imports.View!.Origins.Select(origin => (origin.Country, origin.Value)));
        Assert.Equal("China", imports.View.Origins.Single(origin => origin.IsSelected).Country);
        Assert.Equal(before.Origins.Single(origin => origin.Country == "China").Value, imports.View.Band[0].Value);
        Assert.Equal("China", Assert.Single(imports.Chips).Label);

        Click(window, "China");
        await TestApp.WaitUntilAsync(() => !imports.IsLoading && imports.View!.Result.Selection.Countries.Count == 0, "filtro desfeito");
        Assert.Equal(before.Result.Analysis.Total, imports.View!.Result.Analysis.Total);
        Assert.Empty(imports.Chips);
    }

    /// <summary>F11 e Esc voltam ao tamanho de antes; o botão de sair, que pede o tamanho normal, também.</summary>
    [AvaloniaTheory]
    [InlineData(WindowState.Normal)]
    [InlineData(WindowState.Maximized)]
    public async Task Tela_cheia_volta_ao_tamanho_de_antes(WindowState before)
    {
        await using var profile = new TestProfile();
        var (_, window) = await profile.OpenAsync();
        window.WindowState = before;
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.Equal(before, window.WindowState);

        foreach (var leave in new Action[]
        {
            () => window.KeyPressQwerty(PhysicalKey.F11, RawInputModifiers.None),
            () => window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None),
            () => window.WindowState = WindowState.Normal,
        })
        {
            window.KeyPressQwerty(PhysicalKey.F11, RawInputModifiers.None);
            Assert.Equal(WindowState.FullScreen, window.WindowState);
            leave();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(before, window.WindowState);
        }
    }

    /// <summary>Blocos do ano anterior: nada cortado, lista completa de preços e leitura pelo teclado.</summary>
    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(1440, 900, true)]
    [InlineData(1136, 700, false)]  // a menor largura com os gráficos lado a lado
    [InlineData(1236, 700, false)]  // a menor largura com as tabelas lado a lado
    [InlineData(1093, 614, true)]
    [InlineData(760, 560, false)]
    public async Task Comparacao_com_o_ano_anterior_cabe_e_responde(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        var imports = host.Shell.Imports;
        Section(host, 0);
        window.UpdateLayout();
        var comparison = imports.View!.Comparison;
        var section = window.GetVisualDescendants().OfType<ComparisonView>().Single();
        var charts = section.GetVisualDescendants().OfType<ComparisonChart>().ToArray();
        Assert.Equal(2, charts.Length);
        var page = section.FindAncestorOfType<ScrollViewer>()!;
        for (var step = 0; ; step++)
        {
            Capture(window, $"comparacao-{width}x{height}-{(dark ? "escuro" : "claro")}-{step}");
            if (page.Offset.Y + page.Viewport.Height >= page.Extent.Height - 1)
            {
                break;
            }

            page.Offset = new Avalonia.Vector(0, page.Offset.Y + page.Viewport.Height - 40);
            window.UpdateLayout();
        }

        void NothingIsCut() => Assert.All(section.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text)), text =>
        {
            Assert.False(text.TextLayout.TextLines.Any(line => line.HasCollapsed || line.HasOverflowed), $"texto cortado '{text.Text}'");
            Assert.True(text.TextLayout.Width <= text.Bounds.Width + 0.5, $"texto maior que o espaço '{text.Text}'");
        });
        NothingIsCut();

        // Com mais de 12 meses, a comparação recua dois anos e os nomes ficam mais longos.
        var year = imports.View.Result.Selection;
        await imports.OpenAsync(year with { Period = new Core.MonthRange(year.Period.Start.Add(-1), year.Period.End) }, false);
        window.UpdateLayout();
        Assert.Equal("Período anterior", imports.View.Comparison.PreviousName);
        NothingIsCut();
        await imports.OpenAsync(year, false);
        window.UpdateLayout();
        comparison = imports.View.Comparison;

        Assert.True(charts[0].Focus());
        window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
        var reading = AutomationProperties.GetName(charts[0])!;
        Assert.Contains($"{comparison.Value!.Points[^1].Label}, {comparison.Value.Points[^1].Text} · {comparison.Value.Points[^1].ReferenceText}", reading);
        charts[0].BringIntoView();
        window.UpdateLayout();
        Capture(window, $"comparacao-leitura-{width}x{height}-{(dark ? "escuro" : "claro")}");

        Assert.Equal(6, imports.OriginPrices.Count);
        Click(window, "Ver todas no preço por origem");
        Assert.Equal(imports.View.Result.Analysis.Origins.Count, imports.OriginPrices.Count);
        Capture(window, $"comparacao-precos-{width}x{height}-{(dark ? "escuro" : "claro")}");
        Click(window, "Ver menos no preço por origem");
        Assert.Equal(6, imports.OriginPrices.Count);
    }

    /// <summary>O eixo não parte do zero, então as marcas precisam ser redondas e conter todos os valores.</summary>
    [Theory]
    [InlineData(21.6, 33.1, new[] { 20.0, 25, 30, 35 })]
    [InlineData(6.8, 10.4, new[] { 6.0, 7, 8, 9, 10, 11 })]
    [InlineData(0, 3, new[] { 0.0, 1, 2, 3 })]
    [InlineData(0, 0, new[] { 0.0, 1 })]
    [InlineData(100, 100, new[] { 80.0, 85, 90, 95, 100 })]
    [InlineData(1.02, 1.05, new[] { 0.8, 0.9, 1, 1.1 })]
    public void Marcas_do_eixo_sao_redondas(double minimum, double maximum, double[] expected) =>
        Assert.Equal(expected, ComparisonChart.Ticks(minimum, maximum).Select(tick => Math.Round(tick, 6)));

    /// <summary>Exportação, gráfico e restauração pela interface, com arquivos verdadeiros.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Exportar_trocar_a_metrica_e_restaurar_uma_copia(bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var theme = dark ? "escuro" : "claro";
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        var imports = host.Shell.Imports;
        Section(host, 0);

        // Cada escolha do menu gera o arquivo correspondente e informa onde ele está.
        imports.Export.AskDestination = (_, name) => Task.FromResult<string?>(Path.Combine(profile.Folder, name));
        foreach (var (choice, extension) in new[] { ("Excel do período completo", ".xlsx"), ("Excel com os filtros atuais", ".xlsx"), ("PDF com os filtros atuais", ".pdf") })
        {
            Click(window, "Exportar");
            var flyout = (Flyout)window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "ExportButton").Flyout!;
            var content = (Control)flyout.Content!;
            var popup = TopLevel.GetTopLevel(content)!;
            Capture(popup, "exportar-" + theme);
            Press(popup, content.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == choice));
            await TestApp.WaitUntilAsync(() => !imports.Export.IsExporting && (imports.Export.HasFile || imports.Export.HasError), choice);
            Assert.Equal("", imports.Export.Error);
            Assert.False(flyout.IsOpen);
            Assert.True(new FileInfo(imports.Export.File!.Path).Length > 1000);
            Assert.EndsWith(extension, imports.Export.File.Path);
            Assert.StartsWith("DEMONSTRACAO_", Path.GetFileName(imports.Export.File.Path));
        }

        Capture(window, "exportado-" + theme);
        Click(window, "Fechar aviso");
        Assert.False(imports.Export.HasFile);

        // Todas as métricas desenham, e a cópia leva os mesmos meses da tela.
        var chart = window.GetVisualDescendants().OfType<ColumnChart>().Single();
        foreach (var option in imports.View!.Metrics)
        {
            imports.Metric = option.Metric;
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(imports.View!.Result.Analysis.Months.Count, chart.Points!.Count);
            Capture(window, $"grafico-{option.Metric}-{theme}");
        }

        string? copied = null;
        imports.CopyText = text =>
        {
            copied = text;
            return Task.CompletedTask;
        };
        ChartOption("Copiar");
        Assert.Equal(imports.ChartPoints.Count + 1, copied!.Split('\n').Length);
        ChartOption("Ampliar");
        Assert.True(chart.Bounds.Height > 400);

        void ChartOption(string label)
        {
            Click(window, "Mais opções do gráfico");
            var menu = (Flyout)window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "ChartMenu").Flyout!;
            var content = (Control)menu.Content!;
            var popup = TopLevel.GetTopLevel(content)!;
            Capture(popup, "opcoes-grafico-" + theme);
            Press(popup, content.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == label));
            menu.Hide();
            window.UpdateLayout();
        }

        // Avança uma revisão e volta para a cópia da anterior.
        var before = imports.View!.Result;
        var preferences = host.Shell.Preferences;
        Click(window, "Preferências");
        preferences.PublishSimulatedCommand.Execute(null);
        Click(window, "Verificar atualizações");
        await TestApp.WaitUntilAsync(() => !preferences.IsUpdating && preferences.Backups.Copies.Count == 2, "segunda cópia");
        var backups = preferences.Backups;
        var original = backups.Copies.Single(copy => copy.Info.Revision == before.Revision.Id);
        backups.AskRestoreCommand.Execute(original);
        window.UpdateLayout();
        Capture(window, "restaurar-" + theme);
        await backups.ConfirmRestoreCommand.ExecuteAsync(null);
        Assert.False(backups.HasFailure, backups.Message);
        await TestApp.WaitUntilAsync(() => !imports.IsLoading && imports.View!.Result.Revision == before.Revision, "base restaurada");
        Assert.Equal(before.Analysis.Total, imports.View!.Result.Analysis.Total);
        Assert.StartsWith(before.Revision.Id + ",", preferences.Revision);
        Assert.Single(Directory.GetDirectories(Path.Combine(profile.Folder, "dados", "copias", "substituidas")));
    }

    /// <summary>Todo controle acionável precisa de nome para o leitor de tela, e nenhum texto pode sair da janela.</summary>
    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(1440, 900, true)]
    [InlineData(960, 640, false)]
    [InlineData(960, 600, false)]  // 1440 × 900 com escala de 150%
    [InlineData(1093, 614, true)]  // 1366 × 768 com escala de 125%
    [InlineData(910, 485, false)]  // 1366 × 768 com a interface em 150%
    [InlineData(760, 560, true)]
    public async Task Telas_cabem_na_janela_e_tem_nomes_acessiveis(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.Imports.SortCommand.Execute(Modules.Imports.Domain.SortColumn.Cif);
        await TestApp.WaitUntilAsync(() => !host.Shell.Imports.IsLoading, "ordenação");
        await TestApp.WaitUntilAsync(() => host.Shell.Home.HasMonth && host.Shell.Home.HasNotices, "Início");
        (string Name, Func<Task> Open)[] pages =
        [
            ("mes", async () =>
            {
                Section(host, 0);
                host.Shell.Imports.ChooseMonthCommand.Execute(host.Shell.Imports.ChartPoints.Count - 1);
                await TestApp.WaitUntilAsync(() => !host.Shell.Imports.IsLoading, "mês escolhido");
            }),
            ("produto-importado", async () =>
            {
                await host.Shell.Imports.OpenProductAsync(host.Shell.Imports.View!.Products[0].Code, Modules.Imports.Domain.ImportBase.General);
                await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasProduct, "página do produto");
            }),
            ("lia-ao-lado", async () =>
            {
                host.Shell.Imports.LeaveCommand.Execute(null);
                host.Shell.ToggleLiaCommand.Execute(null);
                await TestApp.WaitUntilAsync(() => host.Shell.ShowsLia || host.Shell.IsAssistant, "Lia");
            }),
        ];
        foreach (var (name, open) in pages)
        {
            await open();
            Fits(name);
        }

        host.Shell.IsLiaOpen = false;
        (string Name, Action Open)[] screens =
        [
            ("home", () => host.Shell.OpenHomeCommand.Execute(null)),
            ("resumo", () => Section(host, 0)),
            ("compras", () => Section(host, 1)),
            ("registros", () => Section(host, 2)),
            ("estoque", () => Inventory(host, 0)),
            ("posicoes", () => Inventory(host, 1)),
            ("produtos", () => Inventory(host, 2)),
            ("produto", () =>
            {
                Inventory(host, 2);
                host.Shell.Inventory.Performance.OpenCommand.Execute(host.Shell.Inventory.Performance.Rows[0]);
            }),
            ("comparar", () => Inventory(host, 3)),
            ("alertas", () => Inventory(host, 4)),
            ("assistente", () => host.Shell.OpenCommand.Execute("assistant")),
            ("preferencias", () => host.Shell.OpenPreferencesCommand.Execute(null)),
        ];
        foreach (var (name, open) in screens)
        {
            open();
            Fits(name);
        }

        void Fits(string name)
        {
            window.UpdateLayout();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Capture(window, $"{name}-{width}x{height}-{(dark ? "escuro" : "claro")}");
            Assert.All(window.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible && control is Button or ComboBox or TextBox), control =>
            {
                var peer = Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(control);
                Assert.False(control.TemplatedParent is null && string.IsNullOrWhiteSpace(peer.GetName()), $"{name}: {control.GetType().Name} sem nome");
            });
            Assert.All(window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && button.TemplatedParent is null && !button.Classes.Contains("header")), button =>
            {
                var right = button.TranslatePoint(new Point(button.Bounds.Width, 0), window)!.Value.X;
                Assert.True(right <= width + 0.5, $"{name}: '{button.Content}' termina em {right} de {width}");
            });
            Assert.All(window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && text.Classes.Contains("figure")), figure =>
                Assert.False(figure.TextLayout.TextLines.Any(line => line.HasCollapsed || line.HasOverflowed), $"{name}: número cortado '{figure.Text}'"));

            // Regressão: medida sem limite de largura, a primeira linha de uma tabela perdia o texto da coluna proporcional.
            Assert.All(window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && text.Classes.Contains("cell") && !string.IsNullOrEmpty(text.Text)), cell =>
                Assert.True(cell.TextLayout.Width > 0 && cell.TextLayout.MaxWidth > 0, $"{name}: célula '{cell.Text}' sem espaço"));
            if (name is "registros" or "posicoes" or "produtos")
            {
                // Regressão: colunas proporcionais já foram medidas com largura zero no cabeçalho.
                Assert.All(window.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("header")), header =>
                    Assert.True(header.GetVisualDescendants().OfType<TextBlock>().First().Bounds.Width > 10, $"Cabeçalho '{header.Content}' sem texto visível"));
            }
        }
    }

    internal static void Section(AppHost host, int section)
    {
        host.Shell.OpenCommand.Execute("imports");
        host.Shell.Imports.Section = section;
    }

    internal static void Inventory(AppHost host, int section)
    {
        host.Shell.OpenCommand.Execute("inventory");
        host.Shell.Inventory.Section = section;
    }

    internal static void Click(MainWindow window, string name)
    {
        window.UpdateLayout();
        var button = window.GetVisualDescendants().OfType<Button>().First(item =>
            item.IsEffectivelyVisible && (AutomationProperties.GetName(item) == name || item.Content as string == name));
        Press(window, button);
    }

    internal static void Press(TopLevel window, Button button)
    {
        button.BringIntoView();
        window.UpdateLayout();
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    /// <summary>Gera imagens somente quando LIARTE_CAPTURAS aponta para uma pasta.</summary>
    internal static void Capture(TopLevel window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("LIARTE_CAPTURAS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            frame.Save(Path.Combine(folder, name + ".png"), PngBitmapEncoderOptions.Default);
        }
    }
}
