using System.Collections.Concurrent;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>Muita gente não escreve o "?". Com ou sem ele, toda frase dos arquivos recebe a mesma leitura.</summary>
public sealed class QuestionMarkTests(ImportBaseFixture data)
{
    [Theory]
    [InlineData("perguntas-simuladas.txt")]
    [InlineData("frases-simuladas.txt")]
    [InlineData("duvidas-simuladas.txt")]
    [InlineData("conversas-simuladas.txt")]
    [InlineData("comandos-simulados.txt")]
    public async Task A_interrogacao_nao_muda_a_resposta(string file)
    {
        using var lines = new StreamReader(typeof(QuestionMarkTests).Assembly.GetManifestResourceStream(file)!);
        string[] phrases = [.. (await lines.ReadToEndAsync(TestContext.Current.CancellationToken)).ReplaceLineEndings("\n").Split('\n')
            .Where(line => line.Contains(" =>", StringComparison.Ordinal) && line[0] is not ('#' or '>'))
            .Select(line => line[..line.LastIndexOf(" =>", StringComparison.Ordinal)].TrimEnd(' ', '?', '!', '.')).Where(line => line.Any(char.IsLetter)).Distinct()];
        ConcurrentBag<string> different = [];
        await Parallel.ForEachAsync(phrases.Chunk(40), new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = TestContext.Current.CancellationToken }, async (chunk, token) =>
        {
            var assistant = data.Create(new ImportBaseFixture.MemoryLessons());
            foreach (var phrase in chunk)
            {
                var (without, with) = (Kind(await assistant.AskAsync(phrase, null, token)), Kind(await assistant.AskAsync(phrase + "?", null, token)));
                if (without != with)
                {
                    different.Add($"{phrase}\n  sem: {without}\n  com: {with}");
                }
            }
        });

        Assert.True(different.IsEmpty, $"{different.Count} de {phrases.Length}\n{string.Join('\n', different.Order(StringComparer.Ordinal))}");
    }

    /// <summary>O que foi entendido, sem o cumprimento nem a frase de conversa, que variam de uma vez para outra.</summary>
    private static string Kind(Reply reply) => reply.Answer is { } answer ? $"{reply.Command} {QuestionTests.Describe(answer.Question)}"
        : $"{reply.Command} {(reply.Informs || reply.Command != 0 ? reply.Message[Math.Max(0, reply.Message.Length - 90)..] : "")} [{reply.Unknown}] {reply.Suggestion.TrimEnd('?')}".Trim();
}
