using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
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
        Click(window, "Assistente");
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
        Assert.Equal(answered.Answer!.Headline.Exact, host.Shell.Imports.View.Hero.Exact);

        // A conversa continua lá ao voltar, e só some quando pedido.
        Click(window, "Assistente");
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

    [AvaloniaFact]
    public async Task Sem_base_explica_e_cancelar_devolve_o_campo()
    {
        await using var profile = new TestProfile("padrao");
        var (host, _) = await profile.OpenAsync();
        var assistant = host.Shell.Assistant;
        await assistant.AskExampleCommand.ExecuteAsync("De onde vem a acetona?");
        Assert.Contains("ainda não foi baixada", assistant.Exchanges[^1].Message);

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

    private sealed class NeverAnswers : Modules.Assistant.Application.IAssistant
    {
        public async Task<Modules.Assistant.Domain.Reply> AskAsync(string text, Modules.Assistant.Domain.ImportQuestion? previous, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException();
        }
    }

    private static void Click(MainWindow window, string name)
    {
        window.UpdateLayout();
        var button = window.GetVisualDescendants().OfType<Button>().First(item => item.IsEffectivelyVisible && (AutomationProperties.GetName(item) == name || item.Content as string == name));
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static void Capture(MainWindow window, string name)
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
