using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using LIARTE.Desktop.Services;
using LIARTE.Desktop.Views;
using LIARTE.Modules.Assistant.UI.ViewModels;
using LIARTE.Modules.Assistant.UI.Views;

namespace LIARTE.Desktop.Tests;

/// <summary>Conversa pela janela, com teclado e mouse, sobre a base sincronizada do perfil de demonstração.</summary>
public sealed class AssistantTests
{
    [AvaloniaFact]
    public async Task Perguntar_continuar_e_abrir_o_recorte_em_importacoes()
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        var assistant = host.Shell.Assistant;
        Click(window, "Lia");
        var input = window.GetVisualDescendants().OfType<AssistantView>().Single().GetVisualDescendants().OfType<TextBox>().Single();
        await TestApp.WaitUntilAsync(() => input.IsFocused, "campo pronto para digitar");
        Assert.False(assistant.AskCommand.CanExecute(null));

        // Enter pergunta; a segunda pergunta completa a primeira.
        await TypeAsync("Quanto importamos de acetona da China em 2025?");
        await TypeAsync("e da Índia?");
        Assert.Equal(["China", "Índia"], assistant.Exchanges.Select(item => item.Answer!.Question.Selection.Countries.Single()));
        Assert.Equal("", assistant.Text);

        // Uma dúvida não apaga o contexto nem vira número.
        await TypeAsync("quanto custa o frete marciano");
        Assert.Equal("Não reconheci “marciano”.", assistant.Exchanges[^1].Message);
        Assert.False(assistant.Exchanges[^1].HasAnswer);

        // O número da resposta é o mesmo da tela aberta por ela.
        var answered = assistant.Exchanges[1];
        assistant.OpenCommand.Execute(answered);
        await TestApp.WaitUntilAsync(() => !host.Shell.Imports.IsLoading, "recorte aberto");
        Assert.True(host.Shell.IsImports);
        Assert.Equal(["Índia"], host.Shell.Imports.View!.Result.Selection.Countries);
        Assert.Equal(answered.Answer!.Headline.Exact, host.Shell.Imports.View.Band[0].Exact!.Split(Environment.NewLine)[0]);

        // A conversa continua lá ao voltar, e só some quando pedido.
        Click(window, "Lia");
        Assert.Equal(3, assistant.Exchanges.Count);
        Click(window, "Limpar conversa");
        Assert.True(assistant.IsEmpty);
        Assert.DoesNotContain(Directory.GetFiles(profile.Folder, "*.*", SearchOption.AllDirectories).Where(file => Path.GetExtension(file) is ".json" or ".log" or ".txt"),
            file => File.ReadAllText(file).Contains("marciano", StringComparison.Ordinal));

        async Task TypeAsync(string text)
        {
            window.GetVisualDescendants().OfType<TextBox>().Single(box => box.IsEffectivelyVisible && AutomationProperties.GetName(box) == "Pergunta").Focus();
            window.KeyTextInput(text);
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            await TestApp.WaitUntilAsync(() => !assistant.IsBusy && assistant.Exchanges.Count > 0 && assistant.Exchanges[^1].Question == text, text);
        }
    }

    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(1093, 614, true)]
    [InlineData(760, 560, false)]
    [InlineData(760, 560, true)]
    public async Task Exemplos_respondem_e_cabem_na_janela(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.OpenCommand.Execute("assistant");
        var assistant = host.Shell.Assistant;
        string[] others = ["quanto importamos de MEK no último mês", "compare 2026 com 2025", "qual cidade mais importou acetona em 2025", "onde a acetona está mais barata?", "quais empresas importam acetona"];
        var index = 0;
        foreach (var question in assistant.Examples.Concat(others))
        {
            if (index == 0)
            {
                Click(window, question);
            }
            else
            {
                assistant.Text = question;
                assistant.AskCommand.Execute(null);
            }

            await TestApp.WaitUntilAsync(() => !assistant.IsBusy && assistant.Exchanges.Count > 0 && assistant.Exchanges[^1].Question == question, question);
            var exchange = assistant.Exchanges[^1];
            Assert.True(question == others[^1] ? exchange.HasMessage : exchange.Headline is { Value: not ("" or "—" or "Sem importações") }, $"{question}: {exchange.Message}");
            for (var pass = 0; pass < 3; pass++)
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            Capture(window, $"assistente-{++index}-{width}x{height}-{(dark ? "escuro" : "claro")}");
            var texts = window.GetVisualDescendants().OfType<AssistantView>().Single().GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text)).ToArray();
            Assert.All(texts, text =>
            {
                Assert.False(text.TextLayout.TextLines.Any(line => line.HasCollapsed || line.HasOverflowed), $"{question}: texto cortado '{text.Text}'");
                Assert.True(text.TranslatePoint(new Point(text.Bounds.Width, 0), window)!.Value.X <= width + 0.5, $"{question}: '{text.Text}' sai da janela");
            });

            // A resposta nova fica à vista desde a pergunta.
            var said = texts.Last(text => text.Text == question);
            Assert.InRange(said.TranslatePoint(default, window)!.Value.Y, 0, height - 60);
        }
    }

    /// <summary>Tabelas e variações: nada cortado, e o que não couber na janela rola dentro do cartão.</summary>
    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(1093, 614, true)]
    [InlineData(760, 560, false)]
    public async Task Tabelas_e_variacoes_cabem_na_janela(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.OpenCommand.Execute("assistant");
        var assistant = host.Shell.Assistant;
        string[] questions = ["importações por país e por porto", "preço da acetona por país mês a mês", "qual o principal país de cada porto?", "os 3 maiores portos por estado", "variação mensal da acetona em 2025", "valor, peso, preço, frete e seguro por porto", "valor e peso mês a mês", "importações por produto e por ano, sem a acetona da China"];
        var index = 0;
        foreach (var question in questions)
        {
            await assistant.AskExampleCommand.ExecuteAsync(question);
            var exchange = assistant.Exchanges[^1];
            Assert.True(exchange.HasAnswer, $"{question}: {exchange.Message}");
            for (var pass = 0; pass < 3; pass++)
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            Capture(window, $"lista-{++index}-{width}x{height}-{(dark ? "escuro" : "claro")}");
            var view = window.GetVisualDescendants().OfType<AssistantView>().Single();
            Assert.All(view.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text)), text =>
            {
                Assert.False(text.TextLayout.TextLines.Any(line => line.HasCollapsed || line.HasOverflowed), $"{question}: texto cortado '{text.Text}'");
                Assert.True(text.FindAncestorOfType<AnswerTableGrid>() is not null || text.TranslatePoint(new Point(text.Bounds.Width, 0), window)!.Value.X <= width + 0.5, $"{question}: '{text.Text}' sai da janela");
            });
            Assert.Equal(exchange.HasTable, exchange.Answer!.Table is not null);
            if (exchange.Answer.Table is { } table)
            {
                var grid = view.GetVisualDescendants().OfType<AnswerTableGrid>().Last(item => item.IsEffectivelyVisible);
                Assert.Same(table, grid.Table);
                Assert.Equal(table.Rows.Count + 1, grid.RowDefinitions.Count);
                var scroller = grid.FindAncestorOfType<ScrollViewer>()!;
                Assert.True(scroller.TranslatePoint(new Point(scroller.Bounds.Width, 0), window)!.Value.X <= width);
                Assert.True(width < 1000 || scroller.Extent.Width <= scroller.Viewport.Width + 0.5, $"{question}: a tabela não coube em {width}");
            }
        }

        // A tela de Importações não sabe tirar uma combinação: abrir mostraria outro número.
        Assert.False(assistant.Exchanges[^1].CanOpen);
        await assistant.AskExampleCommand.ExecuteAsync("abra isso em importações");
        Assert.True(host.Shell.IsAssistant);
        Assert.Equal("A tela de Importações não tem esse filtro.", assistant.Exchanges[^1].Message);
    }

    /// <summary>A barra de rolagem fica na margem: em janela estreita, ela passava por cima do que a pessoa escreveu.</summary>
    [AvaloniaTheory]
    [InlineData(1100, 700)]
    [InlineData(1440, 900)]
    public async Task Barra_de_rolagem_da_conversa_nao_cobre_o_texto(double width, double height)
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.OpenCommand.Execute("assistant");
        foreach (var question in new[] { "acetona em 2025", "acetona por país", "tô cansado" })
        {
            await host.Shell.Assistant.AskExampleCommand.ExecuteAsync(question);
        }

        window.UpdateLayout();
        var scroller = window.GetVisualDescendants().OfType<ScrollViewer>().Single(item => item.Name == "Scroller");
        var bar = scroller.GetVisualDescendants().OfType<ScrollBar>().First(item => item.Name == "PART_VerticalScrollBar");
        var conversation = scroller.GetVisualDescendants().OfType<ItemsControl>().Single(item => item.Name == "Conversation");
        Assert.True(scroller.Extent.Height > scroller.Viewport.Height);
        Assert.True(bar.TranslatePoint(default, window)!.Value.X >= conversation.TranslatePoint(new Point(conversation.Bounds.Width, 0), window)!.Value.X - 0.5);
    }

    /// <summary>O painel acompanha a última resposta, fica quieto durante a conversa e dá lugar à conversa quando falta largura.</summary>
    [AvaloniaTheory]
    [InlineData(1680, 945, true)]
    [InlineData(1366, 728, false)]
    [InlineData(1920, 1040, false)]
    public async Task Painel_acompanha_a_resposta(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.OpenCommand.Execute("assistant");
        var assistant = host.Shell.Assistant;
        Settle();
        var rail = window.GetVisualDescendants().OfType<Border>().Single(item => item.Name == "Rail");
        Assert.True(rail.IsEffectivelyVisible);
        Assert.Null(assistant.Overview);
        Shows("vazio", "Pergunte", assistant.Examples[0]);
        Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == assistant.Examples[0]);

        Click(window, assistant.Examples[0]);
        await TestApp.WaitUntilAsync(() => !assistant.IsBusy && assistant.HasOverview, "resposta do exemplo");
        await assistant.AskExampleCommand.ExecuteAsync("quanto importamos de acetona?");
        Shows("acetona", "Acetona", "Valor CIF", "CIF/kg", "Origens", "Abrir em Importações");
        Assert.Equal(5, assistant.Overview!.Lines.Count);
        Assert.Equal($"Ver as {assistant.Overview.Lines.Count + 4} origens", assistant.Overview.MoreLabel);
        Click(window, assistant.Overview.MoreLabel);
        Shows("acetona-todas", [.. assistant.Exchanges[^1].Answer!.Overview!.Rows.Select(row => row.Label)]);
        Click(window, "Ver menos");
        Assert.Equal(5, assistant.Overview.Lines.Count);

        // Agradecer não apaga o que está em análise; outro produto troca tudo.
        var acetone = assistant.Overview;
        await assistant.AskExampleCommand.ExecuteAsync("obrigado");
        Assert.Same(acetone, assistant.Overview);
        rail.GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, 200);
        await assistant.AskExampleCommand.ExecuteAsync("e MEK em agosto de 2026?");
        Settle();
        Assert.Equal(0, rail.GetVisualDescendants().OfType<ScrollViewer>().First().Offset.Y);
        Shows("mek", "Metiletilcetona");
        await assistant.AskExampleCommand.ExecuteAsync("preço da acetona mês a mês em 2025");
        Shows("preco", "Valor CIF");
        Assert.False(assistant.Overview!.HasPrices);
        await assistant.AskExampleCommand.ExecuteAsync("compare acetona e acetato de etila em 2026 com 2025");
        Shows("comparacao");

        // Uma tabela larga ocupa o lugar do painel até a próxima resposta; em janela larga, cabem os dois.
        var compared = assistant.Overview!.Exchange.Question;
        await assistant.AskExampleCommand.ExecuteAsync("importações por país e por porto");
        Settle();
        Capture(window, $"painel-tabela-{width}x{height}-{(dark ? "escuro" : "claro")}");
        Assert.Equal(width > 1650, rail.IsEffectivelyVisible);
        var table = window.GetVisualDescendants().OfType<AnswerTableGrid>().Last(item => item.IsEffectivelyVisible).FindAncestorOfType<ScrollViewer>()!;
        Assert.True(table.Extent.Width <= table.Viewport.Width + 0.5, $"a tabela não coube em {width}");
        await assistant.AskExampleCommand.ExecuteAsync(compared);
        Settle();
        Assert.True(rail.IsEffectivelyVisible);

        // O painel abre o mesmo recorte da resposta.
        var answer = assistant.Overview!.Exchange.Answer!;
        Click(window, "Abrir o painel em Importações");
        await TestApp.WaitUntilAsync(() => !host.Shell.Imports.IsLoading, "recorte aberto");
        Assert.True(host.Shell.IsImports);
        Assert.Equal(answer.Question.Selection.Codes, host.Shell.Imports.View!.Result.Selection.Codes);

        // Ao lado de uma tela e em janela estreita, só a conversa.
        host.Shell.ToggleLiaCommand.Execute(null);
        Settle();
        Assert.All(window.GetVisualDescendants().OfType<Border>().Where(item => item.Name == "Rail"), item => Assert.False(item.IsEffectivelyVisible));
        host.Shell.OpenCommand.Execute("assistant");
        window.Width = 1100;
        Settle();
        Assert.All(window.GetVisualDescendants().OfType<Border>().Where(item => item.Name == "Rail"), item => Assert.False(item.IsEffectivelyVisible));
        window.Width = width;
        assistant.ClearCommand.Execute(null);
        Shows("limpo", "Pergunte");
        Assert.Null(assistant.Overview);

        void Settle()
        {
            for (var pass = 0; pass < 3; pass++)
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
        }

        void Shows(string name, params string[] expected)
        {
            Settle();
            Capture(window, $"painel-{name}-{width}x{height}-{(dark ? "escuro" : "claro")}");
            var panel = window.GetVisualDescendants().OfType<Border>().Single(item => item.Name == "Rail" && item.IsEffectivelyVisible);
            var texts = panel.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text)).ToArray();
            Assert.All(expected, item => Assert.Contains(texts, text => text.Text == item));
            Assert.All(texts, text =>
            {
                Assert.False(text.TextLayout.TextLines.Any(line => line.HasCollapsed || line.HasOverflowed), $"{name}: texto cortado '{text.Text}'");
                Assert.True(text.TranslatePoint(new Point(text.Bounds.Width, 0), window)!.Value.X <= width - 28, $"{name}: '{text.Text}' sai do painel");
            });
            Assert.True(window.GetVisualDescendants().OfType<TextBox>().Single(box => box.IsEffectivelyVisible && AutomationProperties.GetName(box) == "Pergunta").Bounds.Width >= 480);
        }
    }

    /// <summary>A explicação de uso oferece a tela certa, e ela só abre com o clique.</summary>
    [AvaloniaFact]
    public async Task Duvida_de_uso_oferece_a_tela_e_abre_no_clique()
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.OpenCommand.Execute("assistant");
        var assistant = host.Shell.Assistant;

        await assistant.AskExampleCommand.ExecuteAsync("como exporto para o Excel?");
        window.UpdateLayout();
        Capture(window, "duvida-de-uso");
        var exchange = assistant.Exchanges[^1];
        Assert.False(exchange.HasAnswer);
        Assert.Equal("Abrir Importações", exchange.ScreenLabel);
        Assert.True(host.Shell.IsAssistant);
        var link = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible && button.Content as string == "Abrir Importações");
        link.Command!.Execute(link.CommandParameter);
        Assert.True(host.Shell.IsImports);

        host.Shell.OpenCommand.Execute("assistant");
        await assistant.AskExampleCommand.ExecuteAsync("como mudo o tema?");
        assistant.OpenScreenCommand.Execute(assistant.Exchanges[^1]);
        Assert.True(host.Shell.IsPreferences);

        // Um número não oferece tela.
        host.Shell.OpenCommand.Execute("assistant");
        await assistant.AskExampleCommand.ExecuteAsync("quanto importamos em 2025?");
        Assert.True(assistant.Exchanges[^1].HasAnswer);
        Assert.False(assistant.Exchanges[^1].HasScreen);
    }

    /// <summary>Um comando muda a janela de verdade, e o tema escolhido continua valendo depois de reabrir.</summary>
    [AvaloniaFact]
    public async Task Comandos_abrem_telas_mudam_o_tema_e_limpam_a_conversa()
    {
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.OpenCommand.Execute("assistant");
        var assistant = host.Shell.Assistant;

        await assistant.AskExampleCommand.ExecuteAsync("mude para o modo escuro");
        Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
        Assert.Equal(2, host.Shell.Preferences.Theme);
        Assert.Equal(ThemePreference.Dark, host.Settings.Load().Theme);
        Assert.True(host.Shell.IsAssistant);
        Assert.Equal("Modo escuro.", assistant.Exchanges[^1].Message);
        window.UpdateLayout();
        Capture(window, "comando-escuro");

        await assistant.AskExampleCommand.ExecuteAsync("abra o estoque");
        Assert.True(host.Shell.IsInventory);
        await assistant.AskExampleCommand.ExecuteAsync("abrir preferências");
        Assert.True(host.Shell.IsPreferences);
        await assistant.AskExampleCommand.ExecuteAsync("voltar ao início");
        Assert.True(host.Shell.IsHome);
        await assistant.AskExampleCommand.ExecuteAsync("voltar para a Lia");
        Assert.True(host.Shell.IsAssistant);

        await assistant.AskExampleCommand.ExecuteAsync("abra as importações da China em 2025");
        await TestApp.WaitUntilAsync(() => !host.Shell.Imports.IsLoading, "recorte aberto");
        Assert.True(host.Shell.IsImports);
        Assert.Equal(["China"], host.Shell.Imports.View!.Result.Selection.Countries);
        Assert.Equal(assistant.Exchanges[^1].Answer!.Headline.Exact, host.Shell.Imports.View.Band[0].Exact!.Split(Environment.NewLine)[0]);

        // Um comando no meio não apaga o contexto da pergunta anterior.
        host.Shell.OpenCommand.Execute("assistant");
        await assistant.AskExampleCommand.ExecuteAsync("modo claro");
        await assistant.AskExampleCommand.ExecuteAsync("e da Índia?");
        Assert.Equal(["Índia"], assistant.Exchanges[^1].Answer!.Question.Selection.Countries);

        await assistant.AskExampleCommand.ExecuteAsync("limpar conversa");
        Assert.True(assistant.IsEmpty);
        Assert.False(assistant.IsBusy);
    }

    [AvaloniaFact]
    public async Task Sem_base_explica_e_cancelar_devolve_o_campo()
    {
        await using var profile = new TestProfile("padrao");
        var (host, _) = await profile.OpenAsync();
        var assistant = host.Shell.Assistant;
        await assistant.AskExampleCommand.ExecuteAsync("De onde vem a acetona?");
        Assert.Contains("ainda não foi baixada", assistant.Exchanges[^1].Message);
        await assistant.AskExampleCommand.ExecuteAsync("abrir preferências");
        Assert.True(host.Shell.IsPreferences);

        var slow = new AssistantViewModel(new NeverAnswers(), Microsoft.Extensions.Logging.Abstractions.NullLogger<AssistantViewModel>.Instance) { Text = "importações de 2025" };
        var asking = slow.AskCommand.ExecuteAsync(null);
        Assert.True(slow.IsBusy);
        slow.Text = "outra";
        Assert.False(slow.AskCommand.CanExecute(null));
        slow.CancelCommand.Execute(null);
        await asking;
        Assert.Equal("Cancelado.", slow.Exchanges.Single().Message);
        Assert.True(slow.AskCommand.CanExecute(null));
    }

    /// <summary>A frase do modelo aparece como pergunta e só é respondida depois do clique.</summary>
    [AvaloniaTheory]
    [InlineData(1100, 700, false)]
    [InlineData(560, 560, true)]
    public async Task Confirmar_a_sugestao_responde_e_guarda(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var suggests = new Suggests();
        var assistant = new AssistantViewModel(suggests, Microsoft.Extensions.Logging.Abstractions.NullLogger<AssistantViewModel>.Instance) { Text = Suggests.Said };
        var window = new Window { Width = width, Height = height, Content = new AssistantView { DataContext = assistant } };
        window.Show();
        await assistant.AskCommand.ExecuteAsync(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Capture(window, $"sugestao-{width}");
        var exchange = Assert.Single(assistant.Exchanges);
        Assert.True(exchange.CanTeach);
        Assert.Null(suggests.Taught);

        Click(window, "Você quis dizer “De onde vem o estireno em 2025”?");
        await TestApp.WaitUntilAsync(() => !assistant.IsBusy && exchange.Message == "respondida", "resposta confirmada");
        Assert.Equal(new Modules.Assistant.Domain.Lesson(Suggests.Said, Suggests.Written, IsWholeQuestion: true), suggests.Taught);
        Assert.False(exchange.HasSuggestion);
        Assert.Single(assistant.Exchanges);
        window.Close();
    }

    /// <summary>Ensinar pela tela, com o teclado e o mouse, e encontrar tudo depois de reabrir.</summary>
    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(760, 560, true)]
    public async Task Ensinar_corrigir_marcar_e_esquecer(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var theme = $"{width}x{height}-{(dark ? "escuro" : "claro")}";
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.OpenCommand.Execute("assistant");
        var assistant = host.Shell.Assistant;

        await AskAsync("quanto importamos de solventes em 2025?");
        Capture(window, "ensinar-" + theme);
        Click(window, "Ensinar “solventes”");
        var field = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.IsEffectivelyVisible && AutomationProperties.GetName(box) == "“solventes” quer dizer");
        await TestApp.WaitUntilAsync(() => field.IsFocused, "campo da lição pronto");
        window.KeyTextInput("tíner");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await TestApp.WaitUntilAsync(() => assistant.Exchanges[^1].HasLessonError, "lição recusada");
        Assert.False(assistant.HasLearned);
        assistant.Exchanges[^1].Meaning = "acetona e MEK";
        window.UpdateLayout();
        Capture(window, "ensinando-" + theme);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await TestApp.WaitUntilAsync(() => !assistant.IsBusy && assistant.Exchanges[^1].HasAnswer, "resposta com a palavra ensinada");
        Assert.Equal("“solventes”: acetona e MEK", assistant.Exchanges[^1].Learned);
        Assert.Single(assistant.Exchanges);

        // "Não era isso" troca a leitura da pergunta inteira.
        await AskAsync("como foi a acetona?");
        Capture(window, "corrigir-" + theme);
        Click(window, "Não era isso");
        Assert.Equal("como foi a acetona?", assistant.Exchanges[^1].Meaning);
        assistant.Exchanges[^1].Meaning = "evolução do preço da acetona";
        Click(window, "Guardar");
        await TestApp.WaitUntilAsync(() => !assistant.IsBusy && assistant.Exchanges[^1].HasChart, "pergunta corrigida");

        await AskAsync("quais portos mais receberam estireno?");
        Click(window, "Acertou");
        Assert.True(assistant.Exchanges[^1].IsLiked);
        window.UpdateLayout();
        Capture(window, "aprendido-" + theme);
        Assert.True(assistant.Exchanges[^1].CanKeep);
        await AskAsync("e de acetona?");
        Assert.True(assistant.Exchanges[^1].HasAnswer);
        Assert.False(assistant.Exchanges[^1].CanKeep);

        (host, window) = await profile.OpenAsync(width, height);
        host.Shell.OpenCommand.Execute("assistant");
        assistant = host.Shell.Assistant;
        Assert.Equal("quais portos mais receberam estireno?", assistant.Examples[0]);
        window.UpdateLayout();
        Capture(window, "sugestoes-" + theme);
        Assert.Equal(["como foi a acetona?", "solventes"], assistant.Lessons.Select(lesson => lesson.Said));
        await AskAsync("importações de solventes em 2024");
        Assert.True(assistant.Exchanges[^1].HasAnswer);
        Click(window, "O que a Lia aprendeu");
        var flyout = (Flyout)window.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "O que a Lia aprendeu").Flyout!;
        var content = (Control)flyout.Content!;
        var popup = TopLevel.GetTopLevel(content)!;
        popup.UpdateLayout();
        popup.UpdateLayout();
        Capture(popup, "lista-" + theme);
        var forget = content.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Esquecer solventes");
        var center = forget.TranslatePoint(new Point(forget.Bounds.Width / 2, forget.Bounds.Height / 2), popup)!.Value;
        popup.MouseDown(center, MouseButton.Left);
        popup.MouseUp(center, MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(["como foi a acetona?"], assistant.Lessons.Select(lesson => lesson.Said));

        async Task AskAsync(string question)
        {
            assistant.Text = question;
            assistant.AskCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => !assistant.IsBusy && assistant.Exchanges.Count > 0 && assistant.Exchanges[^1].Question == question, question);
            window.UpdateLayout();
        }
    }

    /// <summary>A Lia conversa sem cartão nem botões, lembra o nome entre aberturas e esquece quando pedirem.</summary>
    [AvaloniaTheory]
    [InlineData(1440, 900, false)]
    [InlineData(760, 560, true)]
    public async Task Conversar_lembrar_e_esquecer(double width, double height, bool dark)
    {
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var theme = $"{width}x{height}-{(dark ? "escuro" : "claro")}";
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync(width, height);
        await TestApp.WaitUntilAsync(() => host.Shell.Imports.HasResult, "primeira carga");
        host.Shell.OpenCommand.Execute("assistant");
        var assistant = host.Shell.Assistant;
        Assert.False(assistant.HasLearned);

        await AskAsync("bom dia, Lia! Meu nome é Marina");
        Assert.StartsWith("Bom dia, Marina!", assistant.Exchanges[^1].Message, StringComparison.Ordinal);
        Assert.False(assistant.Exchanges[^1].HasAnswer || assistant.Exchanges[^1].CanTeach);
        Assert.True(assistant.HasLearned);
        await AskAsync("oi, quanto importamos de acetona em 2025?");
        Assert.True(assistant.Exchanges[^1].HasAnswer && assistant.Exchanges[^1].HasMessage && assistant.Exchanges[^1].CanKeep);
        await AskAsync("obrigado!");
        await AskAsync("e da Índia?");
        Assert.True(assistant.Exchanges[^1].HasAnswer);
        await AskAsync("que merda");
        Assert.True(assistant.Exchanges[^1].HasMessage && !assistant.Exchanges[^1].CanTeach && !assistant.Exchanges[^1].CanKeep);
        await AskAsync("preciso de ajuda");
        Capture(window, "conversa-" + theme);

        (host, window) = await profile.OpenAsync(width, height);
        host.Shell.OpenCommand.Execute("assistant");
        assistant = host.Shell.Assistant;
        await AskAsync("qual é o meu nome?");
        Assert.Equal("Você me disse que é Marina.", assistant.Exchanges[^1].Message);
        Click(window, "O que a Lia aprendeu");
        var flyout = (Flyout)window.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "O que a Lia aprendeu").Flyout!;
        var content = (Control)flyout.Content!;
        var popup = TopLevel.GetTopLevel(content)!;
        popup.UpdateLayout();
        popup.UpdateLayout();
        Capture(popup, "lembrancas-" + theme);
        var forget = content.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Esquecer Seu nome");
        var center = forget.TranslatePoint(new Point(forget.Bounds.Width / 2, forget.Bounds.Height / 2), popup)!.Value;
        popup.MouseDown(center, MouseButton.Left);
        popup.MouseUp(center, MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.False(assistant.HasLearned);

        async Task AskAsync(string question)
        {
            assistant.Text = question;
            assistant.AskCommand.Execute(null);
            await TestApp.WaitUntilAsync(() => !assistant.IsBusy && assistant.Exchanges.Count > 0 && assistant.Exchanges[^1].Question == question, question);
            window.UpdateLayout();
        }
    }

    [Fact]
    public void Aprendizado_ilegivel_nao_impede_o_uso_e_deixa_copia()
    {
        var folder = Directory.CreateTempSubdirectory("liarte-licoes-").FullName;
        var file = Path.Combine(folder, "aprendizado.json");
        try
        {
            var store = new Services.LessonStore(file);
            Assert.Empty(store.Load().Corrections);
            store.Save(Modules.Assistant.Domain.Lessons.None.With(new("solventes", "acetona")).WithLiked("importações de 2025", true));
            Assert.Equal("acetona", new Services.LessonStore(file).Load().Corrections.Single().Meaning);
            File.WriteAllText(file, "{\"Corrections\":[null,{\"Said\":\"\",\"Meaning\":\"x\"}],\"Liked\":null}");
            Assert.Empty(store.Load().Corrections);
            File.WriteAllText(file, "{\"Manner\":{\"Name\":\"<x>\",\"Casual\":-1}}");
            Assert.Equal(Modules.Assistant.Domain.Manner.Unknown, store.Load().Manner);
            store.Save(new Modules.Assistant.Domain.Lessons { Manner = new() { Name = "Ana", Formal = 4, Greeted = new DateOnly(2026, 12, 27) } });
            Assert.Equal(new Modules.Assistant.Domain.Manner { Name = "Ana", Formal = 4, Greeted = new DateOnly(2026, 12, 27) }, new Services.LessonStore(file).Load().Manner);
            File.WriteAllText(file, "não é json");
            Assert.Empty(store.Load().Corrections);
            Assert.Equal("não é json", File.ReadAllText(file + ".ilegivel"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class Suggests : Modules.Assistant.Application.IAssistant
    {
        public const string Said = "quem é que anda abastecendo a gente de estireno em 2025";
        public const string Written = "De onde vem o estireno em 2025?";

        public Modules.Assistant.Domain.Lesson? Taught { get; private set; }
        public Modules.Assistant.Domain.Lessons Learned => Modules.Assistant.Domain.Lessons.None;

        public Task<Modules.Assistant.Domain.Reply> AskAsync(string text, Modules.Assistant.Domain.ImportQuestion? previous, CancellationToken cancellationToken) =>
            Task.FromResult(Taught is null
                ? new Modules.Assistant.Domain.Reply(null, "Não reconheci “abastecendo”.") { Unknown = "abastecendo", Suggestion = Written }
                : new Modules.Assistant.Domain.Reply(null, "respondida"));

        public Task<string> TeachAsync(Modules.Assistant.Domain.Lesson lesson, Modules.Assistant.Domain.ImportQuestion? previous, CancellationToken cancellationToken)
        {
            Taught = lesson;
            return Task.FromResult("");
        }

        public void Forget(Modules.Assistant.Domain.Lesson lesson)
        {
        }

        public void Forget(Modules.Assistant.Domain.Trait trait)
        {
        }

        public void Like(string question, bool liked)
        {
        }
    }

    private sealed class NeverAnswers : Modules.Assistant.Application.IAssistant
    {
        public Modules.Assistant.Domain.Lessons Learned => Modules.Assistant.Domain.Lessons.None;

        public Task<string> TeachAsync(Modules.Assistant.Domain.Lesson lesson, Modules.Assistant.Domain.ImportQuestion? previous, CancellationToken cancellationToken) => Task.FromResult("");

        public void Forget(Modules.Assistant.Domain.Lesson lesson)
        {
        }

        public void Forget(Modules.Assistant.Domain.Trait trait)
        {
        }

        public void Like(string question, bool liked)
        {
        }

        public async Task<Modules.Assistant.Domain.Reply> AskAsync(string text, Modules.Assistant.Domain.ImportQuestion? previous, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException();
        }
    }

    private static void Click(Window window, string name)
    {
        window.UpdateLayout();
        var button = window.GetVisualDescendants().OfType<Button>().Last(item => item.IsEffectivelyVisible && (AutomationProperties.GetName(item) == name || item.Content as string == name));
        button.BringIntoView();
        window.UpdateLayout();
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static void Capture(TopLevel window, string name)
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
