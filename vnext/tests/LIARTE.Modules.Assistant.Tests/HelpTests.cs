using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>Dúvidas de uso: a resposta certa para cada jeito de perguntar, e textos que dizem a verdade sobre a tela.</summary>
public sealed partial class HelpTests(ImportBaseFixture data)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cada_duvida_recebe_a_resposta_do_seu_assunto()
    {
        List<string> wrong = [];
        HashSet<string> answered = [];
        foreach (var (said, expected) in Lines())
        {
            var reply = await data.Assistant.AskAsync(said, null, Token);
            var topic = UsageHelp.All.FirstOrDefault(help => reply.Message.EndsWith(help.Message, StringComparison.Ordinal))?.Topic ?? "!";
            answered.Add(topic);
            if (topic != expected)
            {
                wrong.Add($"{said}\n    esperado: {expected}\n    lido:     {topic} {(topic == "!" ? reply.Message : "")}");
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} dúvidas\n{string.Join('\n', wrong)}");
        Assert.Empty(UsageHelp.All.Select(help => help.Topic).Except(answered));
    }

    [Fact]
    public void Limites_dos_precos_do_Inicio_sao_os_da_regra()
    {
        var message = UsageHelp.All.Single(help => help.Topic == "precos-inicio").Message;
        Assert.Contains($"{Imports.Domain.PriceMovements.MinimumKg / 1000} toneladas", message);
        Assert.Contains($"{Imports.Domain.PriceMovements.MaximumUnweighedPercent} %", message);
    }

    [Fact]
    public void Cada_regra_pode_ser_alcancada() => Assert.Empty(UsageHelp.UnreachableIdeas);

    [Fact]
    public void Cada_botao_citado_existe_na_tela()
    {
        // Do Windows; ou montados na hora, com o número de meses, o período ou a palavra.
        string[] fromWindows = ["Mais informações", "Executar assim mesmo"];
        string[] composed = ["Sempre os últimos 12 meses", "Fixo", "Ensinar"];
        var screens = string.Join('\n', Directory.EnumerateFiles(Source(), "*.*", SearchOption.AllDirectories)
            .Where(file => (file.EndsWith(".axaml", StringComparison.Ordinal) || file.EndsWith(".cs", StringComparison.Ordinal))
                && !file.Contains(Path.DirectorySeparatorChar + "LIARTE.Modules.Assistant" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Select(File.ReadAllText));
        var missing = Quoted().Where(quote => char.IsUpper(quote.Text[0]) && !fromWindows.Contains(quote.Text) && !composed.Contains(quote.Text)
            && !Regex.IsMatch(screens, "[\">]" + Regex.Escape(quote.Text) + "[\"<]")).Select(quote => $"{quote.Topic}: {quote.Text}").Distinct();
        Assert.Empty(missing);
    }

    [Fact]
    public async Task Cada_exemplo_citado_funciona()
    {
        List<string> failed = [];
        foreach (var (topic, example) in Quoted().Where(quote => char.IsLower(quote.Text[0]) && quote.Text != "solventes").Distinct())
        {
            var reply = await data.Assistant.AskAsync(example, null, Token);
            if (reply is { Answer: null, Informs: false, Command: AssistantCommand.None })
            {
                failed.Add($"{topic}: {example} => {reply.Message}");
            }
        }

        Assert.Empty(failed);
    }

    [Fact]
    public async Task Sem_base_as_duvidas_continuam_respondidas()
    {
        foreach (var said in new[] { "como exporto?", "onde ficam as cópias de segurança?", "precisa de internet?", "está vazio, sem dados" })
        {
            var reply = await data.WithoutBase.AskAsync(said, null, Token);
            Assert.True(reply.Informs, said);
        }

        Assert.False((await data.WithoutBase.AskAsync("quanto importamos em 2025?", null, Token)).Informs);
    }

    [Fact]
    public async Task Duvida_sem_resposta_diz_que_nao_sabe()
    {
        Assert.Equal(UsageHelp.NotCovered, (await data.Assistant.AskAsync("como o aplicativo calibra a balança?", null, Token)).Message);
        Assert.NotEqual(UsageHelp.NotCovered, (await data.Assistant.AskAsync("como anda o preço do xpto?", null, Token)).Message);
    }

    private static IEnumerable<(string Topic, string Text)> Quoted() =>
        UsageHelp.All.SelectMany(help => Quote().Matches(help.Message).Select(match => (help.Topic, match.Groups[1].Value)));

    private static string Source([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "src"));

    [GeneratedRegex("“([^”]+)”")]
    private static partial Regex Quote();

    private static IEnumerable<(string Said, string Expected)> Lines()
    {
        using var file = new StreamReader(typeof(HelpTests).Assembly.GetManifestResourceStream("duvidas-simuladas.txt")!);
        while (file.ReadLine() is { } line)
        {
            if (!line.StartsWith('#') && line.Split(" => ") is [var said, var expected])
            {
                yield return (said, expected);
            }
        }
    }
}
