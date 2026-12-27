using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>Comandos ditos do jeito que se fala, e frases parecidas que não podem acionar nada.</summary>
public sealed class CommandTests(ImportBaseFixture data)
{
    [Fact]
    public void Pedidos_simulados_acionam_so_o_que_foi_dito()
    {
        using var file = new StreamReader(typeof(CommandTests).Assembly.GetManifestResourceStream("comandos-simulados.txt")!);
        List<string> wrong = [];
        var count = 0;
        while (file.ReadLine() is { } line)
        {
            if (line.StartsWith('#') || line.Split(" => ") is not [var said, var expected])
            {
                continue;
            }

            count++;
            var read = CommandReader.Read(said) switch
            {
                null => "?",
                { Command: AssistantCommand.None } reading => "!! " + reading.Message,
                { Question.Length: > 0 } reading => $"{reading.Command}: {reading.Question}",
                var reading => $"{reading.Command}",
            };
            if (read != expected)
            {
                wrong.Add($"{said}\n  esperado: {expected}\n  lido:     {read}");
            }
        }

        Assert.True(count > 100, $"{count} pedidos");
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }

    [Fact]
    public async Task Abrir_com_recorte_responde_e_leva_a_mesma_consulta()
    {
        var token = TestContext.Current.CancellationToken;
        var asked = await data.Assistant.AskAsync("importações da China em 2025", null, token);
        var opened = await data.Assistant.AskAsync("abra as importações da China em 2025", null, token);
        Assert.Equal(AssistantCommand.None, asked.Command);
        Assert.Equal(AssistantCommand.OpenAnswer, opened.Command);
        Assert.Equal(asked.Answer!.Headline, opened.Answer!.Headline);

        // Sem uma resposta anterior não há o que abrir; com ela, nada é recalculado.
        Assert.Equal("Faça uma pergunta antes.", (await data.Assistant.AskAsync("abra isso", null, token)).Message);
        Assert.Equal(AssistantCommand.OpenAnswer, (await data.Assistant.AskAsync("abra isso", asked.Answer.Question, token)).Command);

        // O que não foi entendido não abre nada.
        var unknown = await data.Assistant.AskAsync("abra as importações de solventes", null, token);
        Assert.Equal((AssistantCommand.None, "solventes"), (unknown.Command, unknown.Unknown));
    }
}
