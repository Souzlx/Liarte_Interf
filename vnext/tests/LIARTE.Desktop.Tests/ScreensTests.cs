using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LIARTE.Desktop.Views;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.UI.Views;
using static LIARTE.Desktop.Tests.AcceptanceTests;

namespace LIARTE.Desktop.Tests;

/// <summary>Início, página do produto, busca, Lia ao lado e colunas, na janela e com uma base verdadeira.</summary>
public sealed class ScreensTests
{
    /// <summary>Cada número do Início abre uma tela com o mesmo número.</summary>
    [AvaloniaFact]
    public async Task O_que_o_Inicio_abre_tem_os_mesmos_numeros()
    {
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        var shell = host.Shell;
        await TestApp.WaitUntilAsync(() => shell.Home.HasMonth && shell.Home.HasNotices, "Início");
        window.UpdateLayout();
        var month = shell.Home.Month!;
        var end = month.Month;
        Assert.Equal(["Valor CIF", "Peso", "CIF/kg", "Estoque"], shell.Home.Figures.Select(figure => figure.Figure.Title));

        Click(window, "Abrir Peso");
        await TestApp.WaitUntilAsync(() => shell.IsImports && !shell.Imports.IsLoading, "mês em Importações");
        Assert.Equal(month.Band.Select(figure => figure.Value), shell.Imports.View!.Band.Take(3).Select(figure => figure.Value));
        Assert.Equal((new MonthRange(end, end), 12, "Peso"), (shell.Imports.View.Result.Selection.Period, shell.Imports.ChartPoints.Count, shell.Imports.MetricLabel));

        Click(window, "Início");
        Click(window, month.Origins[0].Country);
        await TestApp.WaitUntilAsync(() => shell.IsImports && !shell.Imports.IsLoading && shell.Imports.View!.Result.Selection.Countries.Count == 1, "origem do mês");
        Assert.Equal(month.Origins[0].Value, shell.Imports.View!.Band[0].Value);

        // O filtro de Importações não muda o Início, e a página do produto volta para ele.
        Click(window, "Início");
        Assert.Same(month, shell.Home.Month);
        var fall = month.Falls[0];
        Click(window, $"Abrir {fall.Name}");
        await TestApp.WaitUntilAsync(() => shell.Imports.HasProduct && shell.IsImports, "página do produto");
        window.UpdateLayout();
        Assert.Single(window.GetVisualDescendants().OfType<ProductView>());
        Assert.Equal((fall.Name, fall.Price, fall.Change + " no mês"), (shell.Imports.Product!.Name, shell.Imports.Product.Band[0].Value, shell.Imports.Product.Band[0].Detail));
        Capture(window, "produto-pagina");
        Click(window, "Acompanhar");
        Assert.Equal(fall.Name, Assert.Single(shell.Imports.Saved.Items).Name);
        Click(window, "Acompanhando");
        Assert.Empty(shell.Imports.Saved.Items);
        Click(window, "Voltar");
        Assert.True(shell.IsHome);

        // Cada aviso abre a lista com a mesma quantidade.
        foreach (var notice in shell.Home.Notices.Where(notice => notice.IsActive).ToArray())
        {
            Click(window, notice.Text);
            Assert.True(shell.IsInventory && shell.Inventory.ShowsAlerts);
            Assert.Equal(notice.Count, Core.ExactNumbers.Format(shell.Inventory.AlertRows.Count));
            Click(window, "Início");
        }

        Click(window, "Mês anterior");
        await TestApp.WaitUntilAsync(() => shell.Home.Month!.Month == end.Add(-1), "mês anterior");
        Assert.True(shell.Home.NextMonthCommand.CanExecute(null));
        Click(window, "Mês seguinte");
        await TestApp.WaitUntilAsync(() => shell.Home.Month!.Month == end, "mês seguinte");
        Assert.False(shell.Home.NextMonthCommand.CanExecute(null));
        Assert.Equal(month.Band, shell.Home.Month!.Band);
    }

    [AvaloniaTheory]
    [InlineData("isopro", "Álcool isopropílico", true)]
    [InlineData("2905.12.20", "Álcool isopropílico", true)]
    [InlineData("coreia", "Coreia do Sul", false)]
    public async Task A_busca_encontra_produtos_codigos_e_paises(string typed, string expected, bool isProduct)
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        var shell = host.Shell;
        await TestApp.WaitUntilAsync(() => shell.Home.HasMonth, "Início");
        await TestApp.WaitUntilAsync(() => shell.Imports.HasResult && !shell.Imports.IsAcquiring, "nomes da base");
        Click(window, "Buscar produto, NCM, país ou tela");
        Assert.True(shell.Palette.IsOpen);
        window.UpdateLayout();
        window.KeyTextInput(typed);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(expected, shell.Palette.Selected?.Title);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await TestApp.WaitUntilAsync(() => shell.IsImports && !shell.Imports.IsLoading && (isProduct ? shell.Imports.HasProduct : shell.Imports.View!.Result.Selection.Countries.Count == 1), "resultado aberto");
        if (isProduct)
        {
            Assert.Equal(expected, shell.Imports.Product!.Name);
        }
        else
        {
            Assert.Equal([expected], shell.Imports.View!.Result.Selection.Countries);
        }
    }

    /// <summary>A pergunta escrita na busca é respondida ao lado, e o botão da resposta leva o recorte para a tela.</summary>
    [AvaloniaFact]
    public async Task Lia_responde_ao_lado_e_leva_a_resposta_para_a_tela()
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        var shell = host.Shell;
        await TestApp.WaitUntilAsync(() => shell.Imports.HasResult, "primeira carga");
        shell.OpenCommand.Execute("imports");
        window.KeyPressQwerty(PhysicalKey.K, RawInputModifiers.Control);
        window.UpdateLayout();
        window.KeyTextInput("quanto importamos da Índia em 2025?");
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await TestApp.WaitUntilAsync(() => shell.Assistant.Exchanges.Count == 1 && !shell.Assistant.IsBusy, "resposta");
        Assert.True(shell.ShowsLia && shell.IsImports);
        window.UpdateLayout();
        Capture(window, "lia-ao-lado");
        Click(window, "Mostrar na tela");
        await TestApp.WaitUntilAsync(() => !shell.Imports.IsLoading && shell.Imports.View!.Result.Selection.Countries.Count == 1, "resposta na tela");
        Assert.True(shell.ShowsLia && shell.IsImports);
        Assert.Equal(shell.Assistant.Exchanges[0].Answer!.Headline.Exact, shell.Imports.View!.Band[0].Exact!.Split(Environment.NewLine)[0]);

        // Sem espaço para as duas, a conversa ocupa a tela inteira.
        window.Width = 900;
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        Assert.False(shell.ShowsLia);
        window.KeyPressQwerty(PhysicalKey.L, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.True(shell.IsAssistant);
        Assert.Single(shell.Assistant.Exchanges);
    }

    /// <summary>Regressão: a conversa e as Preferências ficavam no centro, fora do alinhamento da busca e das outras telas.</summary>
    [AvaloniaTheory]
    [InlineData(1920, 1040)]
    [InlineData(1440, 900)]
    [InlineData(960, 640)]
    public async Task Todas_as_telas_comecam_na_margem_da_busca(double width, double height)
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        var shell = host.Shell;
        await TestApp.WaitUntilAsync(() => shell.Imports.HasResult && shell.Home.HasMonth, "primeira carga");
        foreach (var page in new[] { "home", "imports", "inventory", "assistant", "preferences" })
        {
            Click(window, page switch { "home" => "Início", "imports" => "Importações", "inventory" => "Estoque", "assistant" => "Lia", _ => "Preferências" });
            if (page == "assistant")
            {
                shell.Assistant.AskExampleCommand.Execute("quais países mais venderam em 2025?");
                await TestApp.WaitUntilAsync(() => shell.Assistant.Exchanges.Count == 1 && !shell.Assistant.IsBusy, "resposta");
            }

            window.UpdateLayout();
            Capture(window, $"margem-{page}-{width}");
            var search = Left("Buscar produto, NCM, país ou tela");
            var title = window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.IsEffectivelyVisible && AutomationProperties.GetHeadingLevel(text) == 1);
            Assert.Equal(search, title.TranslatePoint(default, window)!.Value.X, 1.0);
            if (page == "assistant")
            {
                Assert.Equal(search, Left("Pergunta"), 1.0);
            }
        }

        double Left(string name) => window.GetVisualDescendants().OfType<Control>()
            .First(control => control.IsEffectivelyVisible && AutomationProperties.GetName(control) == name).TranslatePoint(default, window)!.Value.X;
    }

    /// <summary>Uma coluna escondida some do cabeçalho e das linhas, as outras continuam alinhadas, e a escolha volta ao reabrir.</summary>
    [AvaloniaFact]
    public async Task Coluna_escondida_continua_escondida_ao_reabrir()
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.Imports.Section = 2;
        host.Shell.OpenCommand.Execute("imports");
        window.UpdateLayout();
        Click(window, "Colunas da tabela");
        var button = window.GetVisualDescendants().OfType<Button>().Single(item => item.IsEffectivelyVisible && AutomationProperties.GetName(item) == "Colunas da tabela");
        var content = (Control)((Flyout)button.Flyout!).Content!;
        Capture(TopLevel.GetTopLevel(content)!, "colunas");
        content.GetVisualDescendants().OfType<CheckBox>().Single(box => box.Content as string == "Seguro").IsChecked = false;
        button.Flyout!.Hide();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AssertAligned(window, 11);
        host.Shell.Inventory.PositionColumns.Choices.Single(choice => choice.Title == "Giro").IsShown = false;

        (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult && host.Shell.Inventory.HasResult, "reaberto");
        Assert.Equal((11, 10), (host.Shell.Imports.Headers.Count, host.Shell.Inventory.Headers.Count));
        host.Shell.Imports.Section = 2;
        host.Shell.OpenCommand.Execute("imports");
        window.UpdateLayout();
        AssertAligned(window, 11);
    }

    /// <summary>Compara a borda de cada cabeçalho com a da célula da primeira linha.</summary>
    private static void AssertAligned(MainWindow window, int expected)
    {
        var view = window.GetVisualDescendants().OfType<RecordsView>().Single();
        var headers = view.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("header") && button.IsEffectivelyVisible).ToArray();
        Assert.Equal(expected, headers.Length);
        var row = view.GetVisualDescendants().OfType<ListBoxItem>().First();
        var cells = row.GetVisualDescendants().OfType<TextBlock>().Where(cell => cell.Bounds.Width > 0 && cell.TranslatePoint(default, view)!.Value.X >= 0).ToArray();
        Assert.Equal(expected, cells.Length);
        foreach (var (header, cell) in headers.Zip(cells))
        {
            var (first, second) = (header.TranslatePoint(new Point(header.Bounds.Width / 2, 0), view)!.Value.X, cell.TranslatePoint(new Point(cell.Bounds.Width / 2, 0), view)!.Value.X);
            Assert.True(Math.Abs(first - second) < 12, $"{header.Content}: {first} e {second}");
        }
    }

    /// <summary>O aviso só aparece na linha em que a troca de origem explica o preço, e cabe na janela menor.</summary>
    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(1093, 614, true)]
    [InlineData(760, 560, false)]
    public async Task Inicio_avisa_a_troca_de_origem(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        host.Shell.OpenHomeCommand.Execute(null);
        var home = host.Shell.Home;
        await TestApp.WaitUntilAsync(() => home.HasMonth, "último mês");
        while (!home.Month!.Rises.Concat(home.Month.Falls).Any(row => row.OriginChanged))
        {
            var shown = home.Month;
            await home.PreviousMonthCommand.ExecuteAsync(null);
            await TestApp.WaitUntilAsync(() => home.Month != shown, "mês anterior");
        }

        window.UpdateLayout();
        AcceptanceTests.Capture(window, $"inicio-origem-{width}");
        TextBlock[] notices = [.. window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Text == "Mudou a origem" && text.IsEffectivelyVisible)];
        Assert.Equal(home.Month.Rises.Concat(home.Month.Falls).Count(row => row.OriginChanged), notices.Length);
        Assert.All(notices, notice => Assert.True(notice.TranslatePoint(new Point(notice.Bounds.Width, 0), window)!.Value.X <= width));
        Assert.All(home.Month.Rises.Concat(home.Month.Falls).Where(row => row.OriginChanged), row => Assert.Matches(@": de .+ % para .+ % do peso", row.Tip));
    }
}
