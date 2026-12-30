using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using LIARTE.Modules.Assistant.Application;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>Acentos, pontuação e símbolos mudam o jeito de escrever, não o pedido.</summary>
public sealed class TypedTests(ImportBaseFixture data)
{
    /// <summary>Cada linha tem escritas que valem o mesmo; a primeira é a de referência.</summary>
    private const string Same = """
        acetona em US$ | acetona em U$ | acetona em $ | acetona em US $ | acetona em dólar
        preço da acetona | acetona US$/kg | acetona $/kg | acetona U$/kg | acetona US$ / quilo | acetona $ por kg | acetona US$/ton | acetona usd/ton | CIF / kg da acetona | CIF-kg da acetona
        acetona em reais por quilo | acetona R$/kg
        importações acima de 1 milhão | importações acima de US$ 1 milhão | importações acima de U$1.000.000,00
        países com mais de 100 mil de acetona | países com mais de US$ 100 mil de acetona
        29141100 | 2914.11.00 | 2914-11-00 | 2914 11 00 | 2914.11-00 | 2914.1100 | ncm n° 2914.11.00 | ncm nº. 29141100 | NCM: (2914.11.00)
        acetona 01/2025 | acetona 01.2025 | acetona 01-2025 | acetona jan.25 | acetona jan–25
        acetona primeira metade de 2025 | acetona 1ª metade de 2025
        acetona x MEK | acetona × MEK | acetona vs. MEK
        valor e peso da acetona | valor + peso da acetona | valor & peso da acetona
        valor FOB da acetona | F.O.B. da acetona
        kg de acetona | kg. de acetona | Kg's de acetona
        acetona dos Estados Unidos | acetona dos EUA | acetona dos E.U.A. | acetona dos e.u.a
        acetona da União Europeia | acetona da UE | acetona da u.e.
        acetona sem a China | acetona ≠ China | acetona (sem China)
        importações de São Paulo | importações de S. Paulo | importações de S.Paulo | importações de S.P. | importações de São-Paulo
        importações de Santa Catarina | importações de Sta. Catarina | importações de sta catarina
        importações do Rio de Janeiro | importações do R.J. | importações do R. J.
        importações do Rio Grande do Sul | importações do R. G. do Sul | importações do Rio G. do Sul
        preço do MEK em 2025 | preço do M.E.K. em 2025 | preço do metil-etil-cetona em 2025
        isobutanol | iso-butanol | iso butanol
        importação de acetona | importac~ao de acetona | importaçao de acetona | importácao de acetona
        importações em 2024 | importações em 24: | (importações em 24) | importações em 24 -
        o que é NCM | o que e NCM | O QUE E NCM | o que è NCM | o que é NCM;
        quanto usa São Paulo de acetona | QUANTO USA SÃO PAULO DE ACETONA
        valor, peso e preço por país | valor peso e preço por país | VALOR, PESO E PREÇO POR PAÍS
        peso, frete e seguro por produto | peso frete e seguro por produto
        qual o valor, o peso e o preço da acetona | qual o valor o peso e o preço da acetona
        24 vs 25 | ...24 vs 25 | • 24 vs 25
        acetona do PA em 2025 | ACETONA DO PA EM 2025
        acetatos menos o acetato de etila | acetatos menos o acetato de etila | acetatos menos​ o acetato de etila
        """;

    [Fact]
    public async Task Cada_sinal_vale_o_mesmo()
    {
        var assistant = data.Create(new ImportBaseFixture.MemoryLessons());
        List<string> different = [];
        foreach (var line in Same.ReplaceLineEndings("\n").Split('\n'))
        {
            var ways = line.Split(" | ");
            var expected = Kind(await assistant.AskAsync(ways[0], null, TestContext.Current.CancellationToken));
            foreach (var way in ways[1..])
            {
                var kind = Kind(await assistant.AskAsync(way, null, TestContext.Current.CancellationToken));
                if (kind != expected)
                {
                    different.Add($"{ways[0]}: {expected}\n  {way}: {kind}");
                }
            }
        }

        Assert.True(different.Count == 0, string.Join('\n', different));
    }

    [Theory]
    [InlineData("perguntas-simuladas.txt", 9)]
    [InlineData("duvidas-simuladas.txt", 7)]
    [InlineData("conversas-simuladas.txt", 7)]
    [InlineData("comandos-simulados.txt", 3)]
    public async Task Acentos_e_pontuacao_nao_mudam_a_resposta(string file, int every)
    {
        using var lines = new StreamReader(typeof(TypedTests).Assembly.GetManifestResourceStream(file)!);
        string[] phrases = [.. (await lines.ReadToEndAsync(TestContext.Current.CancellationToken)).ReplaceLineEndings("\n").Split('\n')
            .Where(line => line.Contains(" =>", StringComparison.Ordinal) && line[0] is not ('#' or '>'))
            .Select(line => line[..line.LastIndexOf(" =>", StringComparison.Ordinal)].Trim()).Where(line => line.Any(char.IsLetter)).Distinct().Where((_, index) => index % every == 0)];
        Func<string, string>[] ways =
        [
            Bare, said => said.Normalize(NormalizationForm.FormD), said => Bare(said).ToUpperInvariant(), said => said.TrimEnd('?', '.', '!') + "...", said => said.TrimEnd('?', '.', '!') + ";",
            said => $"“{said}”", said => $"- {said}", said => said.Replace(" ", " \u200b", StringComparison.Ordinal), said => said.Replace(' ', '\u00a0'), said => said.Replace('-', '–'),
        ];
        ConcurrentBag<string> different = [];
        await Parallel.ForEachAsync(phrases.Chunk(20), new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = TestContext.Current.CancellationToken }, async (chunk, token) =>
        {
            var assistant = data.Create(new ImportBaseFixture.MemoryLessons());
            foreach (var phrase in chunk)
            {
                var expected = Kind(await assistant.AskAsync(phrase, null, token));
                foreach (var said in ways.Select(way => way(phrase)).Where(said => said != phrase).Distinct())
                {
                    var kind = Kind(await assistant.AskAsync(said, null, token));
                    if (kind != expected)
                    {
                        different.Add($"{phrase}: {expected}\n  {said}: {kind}");
                    }
                }
            }
        });

        Assert.True(different.IsEmpty, $"{different.Count} de {phrases.Length}\n{string.Join('\n', different.Order(StringComparer.Ordinal))}");
    }

    [Theory]
    [InlineData("vou me  jogar da ponte")]
    [InlineData("vou me jogar, da ponte")]
    [InlineData("eu quero... morrer")]
    [InlineData("não aguento,\nmais viver")]
    [InlineData("QUERIA NÃO ACORDAR MAIS")]
    public void Nenhum_sinal_esconde_um_pedido_de_ajuda(string said) => Assert.Equal([Topic.Distress], SmallTalk.Read(said)!.Topics);

    [Theory]
    [InlineData("acetona em 2025-01-15")]
    [InlineData("👨‍👩‍👧 obrigado 👍🏽")]
    [InlineData("preço em R$ 10,50")]
    [InlineData("o que é a UE?")]
    [InlineData("P.S. da costa d'água")]
    [InlineData("\ud83d solto")]
    public void Repetir_a_limpeza_nao_muda_nada(string said)
    {
        var once = Typed.Clean(said);

        Assert.Equal(once, Typed.Clean(once));
    }

    private static string Bare(string said) =>
        string.Concat(said.Normalize(NormalizationForm.FormD).Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)).Normalize(NormalizationForm.FormC);

    private static string Kind(Reply reply) =>
        reply.Answer is { } answer ? QuestionTests.Describe(answer.Question) : reply.Command != 0 ? reply.Command.ToString() : reply.Unknown.Length > 0 ? $"não reconheci {Bare(reply.Unknown).ToLowerInvariant()}" : reply.Informs ? reply.Message : "conversa";
}
