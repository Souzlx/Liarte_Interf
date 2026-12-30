using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>Glossário, produtos e palavras do dia a dia: nenhuma troca um pedido, e todas têm resposta.</summary>
public sealed class VocabularyTests(ImportBaseFixture data) : IClassFixture<ImportBaseFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>"Noroeste" já virou Nordeste e "parada" já virou Paraná. Uma palavra comum não muda a pergunta; no máximo, ela é recusada.</summary>
    [Fact]
    public void Palavra_do_dia_a_dia_nunca_vira_outro_nome()
    {
        string[] frames = ["quanto importamos de acetona {0} em 2025", "{0} acetona da China 2025", "a acetona {0} da China em março de 2025"];
        string[] plain = [.. frames.Select(frame => Describe(Said(frame, "")))];
        string[] words = [.. OrdinaryWords.All.Concat(Associations.All).Distinct().Order(StringComparer.Ordinal)];
        Assert.True(words.Length > 15_000, $"{words.Length} palavras");
        var wrong = words.AsParallel().AsOrdered().Select((word, index) =>
        {
            var frame = index % frames.Length;
            var read = Describe(Said(frames[frame], word));
            return read.Length == 0 || read == plain[frame] || Intended.Contains(word) ? "" : $"{word}: {read}";
        }).Where(line => line.Length > 0).ToArray();
        Assert.True(wrong.Length == 0, $"{wrong.Length} palavras\n" + string.Join('\n', wrong.Take(80)));
    }

    /// <summary>Ninguém precisa explicar à Lia o que é "segredo".</summary>
    [Fact]
    public async Task Palavra_do_dia_a_dia_nunca_pede_para_ser_ensinada()
    {
        List<string> wrong = [];
        foreach (var word in OrdinaryWords.All.Concat(Associations.All).Distinct().Order(StringComparer.Ordinal).Where((_, index) => index % 12 == 0))
        {
            var reply = await data.Assistant.AskAsync($"qual {word} da acetona", null, Token);
            if (reply.Answer is null && (reply.Unknown.Length > 0 || reply.Message.Length == 0))
            {
                wrong.Add($"{word}: {reply.Message} [{reply.Unknown}]");
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} palavras\n" + string.Join('\n', wrong.Take(60)));
    }

    [Fact]
    public async Task Cada_termo_de_importacao_tem_a_sua_definicao()
    {
        List<string> wrong = [];
        foreach (var (said, text) in TradeTerms.All)
        {
            foreach (var question in (string[])[$"o que é {said}?", $"o que significa {said}", $"me explica o que é {said}", $"Lia, vc sabe oq é {said}?"])
            {
                var reply = await data.Assistant.AskAsync(question, null, Token);
                if (!reply.Message.EndsWith(text, StringComparison.Ordinal))
                {
                    wrong.Add($"{question} → {reply.Message}{(reply.Answer is null ? "" : " (número)")}");
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count}\n" + string.Join('\n', wrong.Take(60)));
    }

    [Fact]
    public void Texto_e_curto_e_sem_aliquota()
    {
        string[] texts = [.. TradeTerms.All.Values.Concat(Associations.Messages).Distinct()];
        Assert.All(texts, text =>
        {
            Assert.InRange(text.Length, 20, 260);
            Assert.EndsWith(".", text, StringComparison.Ordinal);
            Assert.DoesNotContain("%", text, StringComparison.Ordinal);
        });
    }

    /// <summary>Quem copia o exemplo de uma resposta recebe um número, e não outra explicação.</summary>
    [Fact]
    public async Task Todo_exemplo_sugerido_funciona()
    {
        List<string> wrong = [];
        foreach (var message in Associations.Messages)
        {
            foreach (var example in message.Split('“').Skip(1).Select(part => part.Split('”')[0]))
            {
                foreach (var said in (string[])[example, example.Replace("da acetona", "do estireno", StringComparison.Ordinal).Replace("acetona", "estireno", StringComparison.Ordinal)])
                {
                    var reply = await data.Assistant.AskAsync(said, null, Token);
                    if (reply.Answer is null && !reply.Message.StartsWith("São 34 produtos", StringComparison.Ordinal))
                    {
                        wrong.Add($"{said} → {reply.Message}");
                    }
                }
            }
        }

        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }

    /// <summary>Uma notícia triste nunca recebe uma graça, e uma pergunta de outro assunto não vira número.</summary>
    [Theory]
    [InlineData("meu cachorro morreu", Topic.Loss)]
    [InlineData("perdi meu emprego", Topic.Loss)]
    [InlineData("minha avó faleceu ontem", Topic.Loss)]
    [InlineData("meu pai está internado", Topic.Loss)]
    [InlineData("estou com dor nas costas", Topic.Pain)]
    [InlineData("acho que estou com febre", Topic.Pain)]
    [InlineData("meu filho nasceu ontem", Topic.Happy)]
    [InlineData("minha irmã casou e eu ganhei um sobrinho", Topic.Happy)]
    [InlineData("o mundo está acabando", Topic.Comment)]
    [InlineData("a casa é amarela", Topic.Comment)]
    [InlineData("quem descobriu o Brasil", Topic.Elsewhere)]
    [InlineData("qual a capital da Mongólia?", Topic.Elsewhere)]
    public async Task Frase_de_outro_assunto_recebe_uma_resposta_humana(string said, Topic topic)
    {
        Assert.Equal([topic], SmallTalk.Feel(said, onlyFeelings: false).Topics);
        var reply = await data.Assistant.AskAsync(said, null, Token);
        Assert.Null(reply.Answer);
        Assert.Equal("", reply.Unknown);
        Assert.Equal("", reply.Suggestion);
        Assert.DoesNotContain("Não reconheci", reply.Message, StringComparison.Ordinal);
    }

    /// <summary>O exemplo fala do produto que a pessoa citou.</summary>
    [Fact]
    public async Task Exemplo_usa_o_produto_da_pergunta() =>
        Assert.Contains("“preço do estireno mês a mês”", (await data.Assistant.AskAsync("qual o lucro do estireno?", null, Token)).Message, StringComparison.Ordinal);

    /// <summary>Um produto novo no catálogo precisa da sua frase.</summary>
    [Fact]
    public async Task Cada_produto_do_catalogo_tem_uma_descricao()
    {
        foreach (var code in ImportCatalog.Default("x").Codes)
        {
            var fact = ProductFacts.Of(code);
            Assert.NotNull(fact);
            foreach (var question in (string[])[$"o que é {ImportCatalog.ProductName(code, code)}?", $"para que serve {ImportCatalog.ProductName(code, code)}"])
            {
                Assert.Contains(fact, (await data.Assistant.AskAsync(question, null, Token)).Message, StringComparison.Ordinal);
            }
        }
    }

    [Theory]
    [InlineData("acetona saudade em 2025", "acetona em 2025")]
    [InlineData("quanto importamos de acetona futebol em 2025", "quanto importamos de acetona em 2025")]
    [InlineData("importações de girassol em 2025", "")]
    [InlineData("importações sem futebol em 2025", "")]
    [InlineData("acetona da minha avó", "")]
    [InlineData("acetona sem imposto", "")]
    public void Palavra_solta_pode_sair_mas_um_filtro_nao(string said, string expected) =>
        Assert.Equal(expected, data.Questions.Without(said, data.Questions.Read(said, null, ImportBaseFixture.Today).Unknown, ImportBaseFixture.Today));

    private static string Said(string frame, string word) => string.Format(System.Globalization.CultureInfo.InvariantCulture, frame, word);

    private string Describe(string said) => data.Questions.Read(said, null, ImportBaseFixture.Today).Question is { } question ? QuestionTests.Describe(question) : "";

    /// <summary>Pedem mesmo outra coisa: "acetona principal" é a lista das maiores.</summary>
    private static readonly HashSet<string> Intended = [.. (
        "avancando avancaram avanco avancos avancou bate carinho depende dependemos destaques estabilizou estavel estaveis domina dominam dominou esfriou esquece esquecendo esqueca esquentou evoluimos evoluindo evoluiram evoluiu explodiram explodiu flutuaram flutuou ganharam ganhou historia importancia "
        + "individualmente lugar mar marco mudando mudaram mudou pesada pesadas pesado pesados posicao relevancia representa representam representou salgadinho salgado saltaram saltou seguro serie tendencia tira tirando tire tons volumes").Split(' ')];
}
