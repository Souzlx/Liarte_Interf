using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>Abreviações, gírias e palavras escritas errado: ou a leitura é a da frase certa, ou não há resposta.</summary>
public sealed class WritingTests(ImportBaseFixture data)
{
    /// <summary>Cada linha tem a escrita de mensagem e a mesma pergunta por extenso.</summary>
    [Fact]
    public void Escrita_de_mensagem_e_lida_como_por_extenso()
    {
        using var stream = typeof(WritingTests).Assembly.GetManifestResourceStream("escrita-simulada.txt")!;
        using var file = new StreamReader(stream);
        List<string> wrong = [];
        var count = 0;
        while (file.ReadLine() is { } line)
        {
            if (line.StartsWith('#') || line.Split(" => ") is not [var said, var full])
            {
                continue;
            }

            count++;
            var (read, expected) = (Read(said), Read(full));
            if (read != expected || expected.StartsWith("!!", StringComparison.Ordinal))
            {
                wrong.Add($"{said}\n  por extenso: {expected}\n  lido:        {read}");
            }
        }

        Assert.True(count > 330, $"{count} frases");
        Assert.True(wrong.Count == 0, $"{wrong.Count}\n{string.Join('\n', wrong)}");
    }

    /// <summary>Todo erro de uma letra, em toda palavra de todo produto e país: nunca pode virar outro nome.</summary>
    [Fact]
    public void Erro_de_escrita_nunca_vira_outro_produto_nem_outro_pais()
    {
        string[] names =
        [
            .. ImportCatalog.Default("teste").Codes.Select(code => ImportCatalog.ProductName(code, code).ToLowerInvariant()).Distinct(StringComparer.Ordinal),
            "China", "Estados Unidos", "Alemanha", "Coreia do Sul", "Índia", "Bélgica", "Taiwan", "África do Sul", "Arábia Saudita",
        ];
        var tried = 0;
        var understood = 0;
        List<string> wrong = [];
        foreach (var name in names)
        {
            var expected = Read($"quanto importamos de {name} em 2025");
            Assert.False(expected.StartsWith("!!", StringComparison.Ordinal), $"{name}: {expected}");
            // "Óleo e silicone" são dois produtos: aí não há erro para perceber.
            foreach (var slip in Slips(name).Distinct(StringComparer.Ordinal).Where(slip => slip != "óleo e silicone"))
            {
                tried++;
                var read = Read($"quanto importamos de {slip} em 2025");
                if (read == expected)
                {
                    understood++;
                }
                else if (!read.StartsWith("!!", StringComparison.Ordinal))
                {
                    wrong.Add($"{name} → {slip}\n  certo: {expected}\n  lido:  {read}");
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} de {tried}\n{string.Join('\n', wrong.Take(40))}");
        Assert.True(understood * 100 >= tried * 85, $"{understood} de {tried} entendidas");
    }

    [Fact]
    public void Produto_que_nao_e_acompanhado_nunca_e_trocado_por_outro()
    {
        var answered = Chemicals.Others.Select(name => (name, Read: Read($"quanto importamos de {name} em 2025"))).Where(item => !item.Read.StartsWith("!!", StringComparison.Ordinal)).ToArray();
        Assert.True(answered.Length == 0, string.Join('\n', answered.Select(item => $"{item.name}: {item.Read}")));
    }

    /// <summary>Longe demais para corrigir sozinha, a Lia pergunta antes de responder.</summary>
    [Theory]
    [InlineData("quanto importamos de estirona em 2025", "quanto importamos de estireno em 2025")]
    [InlineData("quanto importamos de ciclohexanol em 2025", "quanto importamos de ciclohexano em 2025")]
    [InlineData("quanto importamos de bicicleta em 2025", "")]
    [InlineData("quanto importamos de metanol em 2025", "")]
    public async Task Nome_parecido_vira_pergunta_de_volta(string said, string suggestion)
    {
        var reply = await data.CreateWithModel(new ImportBaseFixture.MemoryLessons(), _ => null).AskAsync(said, null, TestContext.Current.CancellationToken);
        Assert.Null(reply.Answer);
        Assert.Equal(suggestion, reply.Suggestion);
    }

    [Theory]
    [InlineData("o que é CIF?", "CIF é o custo")]
    [InlineData("oq significa fob", "FOB é o valor")]
    [InlineData("oq eh ncm", "NCM é a Nomenclatura")]
    [InlineData("qual a diferença entre cif e fob?", "CIF é o custo")]
    [InlineData("como vc calcula o preço médio?", "Preço médio é")]
    [InlineData("de onde vêm os dados?", "Do Comex Stat")]
    [InlineData("até quando vão os dados?", "A base vai de janeiro de 2023 a setembro de 2026.")]
    [InlineData("a base está atualizada?", "A base vai de janeiro de 2023 a setembro de 2026.")]
    [InlineData("quais produtos vocês acompanham?", "São 34 produtos: acetato de butila,")]
    [InlineData("qual o ncm da acetona?", "Acetona: NCM 2914.11.00.")]
    [InlineData("que produto é o ncm 29141100?", "Acetona: NCM 2914.11.00.")]
    [InlineData("qual o ncm do óleo de silicone", "Óleo de silicone: NCM 3910.00.11 e 3910.00.12.")]
    public async Task Perguntas_sobre_a_base_tem_resposta_sem_conta(string said, string start)
    {
        var reply = await data.Assistant.AskAsync(said, null, TestContext.Current.CancellationToken);
        Assert.Null(reply.Answer);
        Assert.StartsWith(start, reply.Message, StringComparison.Ordinal);
        Assert.Equal(("", ""), (reply.Suggestion, reply.Unknown));
    }

    [Theory]
    [InlineData("de onde vem a acetona")]
    [InlineData("qual o valor do ncm 29141100")]
    [InlineData("qual o último mês de acetona")]
    [InlineData("quais produtos vêm da China")]
    [InlineData("qual a diferença do preço da acetona entre 2024 e 2025")]
    [InlineData("qual o valor cif da acetona")]
    public void Perguntas_de_numeros_continuam_sendo_de_numeros(string said) => Assert.False(data.Questions.Read(said, null, ImportBaseFixture.Today).Informs);

    private string Read(string said) => data.Questions.Read(said, null, ImportBaseFixture.Today) is var read && read.Question is { } question ? QuestionTests.Describe(question) : "!! " + read.Message;

    private static IEnumerable<string> Slips(string name)
    {
        const string Swaps = "s:ç,ç:s,c:s,s:z,z:s,x:ch,i:e,e:i,o:u,u:o,m:n,n:m,l:r,r:l,g:j,b:p,t:d,l:u,a:e,k:c";
        for (var index = 0; index < name.Length; index++)
        {
            if (!char.IsLetter(name[index]))
            {
                continue;
            }

            yield return name.Remove(index, 1);
            yield return name.Insert(index, name[index].ToString());
            if (index + 1 < name.Length && char.IsLetter(name[index + 1]))
            {
                yield return name[..index] + name[index + 1] + name[index] + name[(index + 2)..];
            }

            foreach (var swap in Swaps.Split(','))
            {
                if (char.ToLowerInvariant(name[index]) == swap[0])
                {
                    yield return name[..index] + swap[2..] + name[(index + 1)..];
                }
            }
        }
    }
}
