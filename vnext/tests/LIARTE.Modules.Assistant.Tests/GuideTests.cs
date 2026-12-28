using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>O guia de uso promete exemplos que funcionam: cada um é perguntado à Lia.</summary>
public sealed partial class GuideTests(ImportBaseFixture data)
{
    [Fact]
    public async Task Exemplos_do_guia_sao_respondidos()
    {
        var token = TestContext.Current.CancellationToken;
        var section = File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "docs", "GUIA_DE_USO.md")))
            .Split("## Lia, a assistente")[1].Split("**Confira o recorte.**")[0];
        var (spoken, commands) = (section.Split("Ela também obedece a")[0], section.Split("Ela também obedece a")[1]);
        var (table, talks) = (spoken.Split("**Conversa.**")[0], spoken.Split("**Conversa.**")[1]);

        List<string> wrong = [];
        ImportQuestion? previous = null;
        var questions = Quoted().Matches(table).Select(match => match.Groups[1].Value).ToArray();
        Assert.True(questions.Length >= 8, $"{questions.Length} perguntas no guia");
        foreach (var question in questions)
        {
            var reply = await data.Assistant.AskAsync(question, previous, token);
            previous = reply.Answer?.Question;
            if (reply is { Answer: null, Informs: false })
            {
                wrong.Add($"{question}: {reply.Message}");
            }
        }

        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
        Assert.All(Quoted().Matches(talks).Select(match => match.Groups[1].Value), said => Assert.NotNull(SmallTalk.Read(said)));
        Assert.Equal(
            [AssistantCommand.OpenInventory, AssistantCommand.UseDarkTheme, AssistantCommand.ClearConversation],
            Quoted().Matches(commands).Select(match => CommandReader.Read(match.Groups[1].Value)?.Command ?? AssistantCommand.None));
    }

    [GeneratedRegex("\"([^\"]+)\"")]
    private static partial Regex Quoted();

    private static string ThisFile([CallerFilePath] string path = "") => path;
}
