using System.Text.RegularExpressions;
using LIARTE.Modules.Assistant.Application;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>Cumprimentos, personalidade, lembranças e limites. Uma gentileza nunca pode tomar o lugar de uma pergunta.</summary>
public sealed partial class ConversationTests(ImportBaseFixture data)
{
    private static readonly DateTime Morning = new(2026, 11, 16, 9, 0, 0);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Conversas_simuladas_sao_lidas_como_esperado()
    {
        List<string> wrong = [];
        foreach (var (said, expected) in Lines("conversas-simuladas.txt"))
        {
            var read = SmallTalk.Read(said);
            if (string.Join(' ', read?.Topics ?? []) != expected)
            {
                wrong.Add($"{said}: {string.Join(' ', read?.Topics ?? [])}");
            }

            var reply = await data.Create(new ImportBaseFixture.MemoryLessons()).AskAsync(said, null, Token);
            Assert.True(read is null || (reply is { Answer: null, Unknown: "", Command: AssistantCommand.None } && reply.Message.Length > 0), said);
        }

        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }

    /// <summary>Um erro de digitação ou uma figurinha não escondem o que a pessoa quis dizer.</summary>
    [Theory]
    [InlineData("bmo dia", Topic.Greeting)]
    [InlineData("obrgada", Topic.Thanks)]
    [InlineData("tô cançado", Topic.Tired)]
    [InlineData("q dia loco", Topic.Tired)]
    [InlineData("👍", Topic.Agreement)]
    [InlineData("😂", Topic.Laugh)]
    [InlineData("❤️", Topic.Affection)]
    [InlineData("😢", Topic.Sad)]
    [InlineData("👋", Topic.Greeting)]
    public async Task Erro_de_digitacao_e_figurinha_sao_entendidos(string said, Topic topic)
    {
        var reply = await data.Create(new ImportBaseFixture.MemoryLessons()).AskAsync(said, null, Token);
        Assert.True(reply is { Answer: null, Unknown: "", Command: AssistantCommand.None });
        var texts = Enumerable.Range(0, 12).SelectMany(turn => Enum.GetValues<Tone>().Select(tone => SmallTalk.Reply(new Talk([topic]), tone, Manner.Unknown with { Turn = turn }, ImportBaseFixture.Today.ToDateTime(new TimeOnly(9, 0))).Text.Split('!', '.', ',')[0]));
        Assert.Contains(reply.Message.Split('!', '.', ',')[0], texts);
    }

    /// <summary>Tudo o que recebe um número hoje continua recebendo, com ou sem cumprimento antes, e o número é o mesmo.</summary>
    [Fact]
    public async Task Nenhuma_pergunta_vira_conversa()
    {
        List<string> wrong = [];
        ImportQuestion? previous = null;
        foreach (var (line, expected) in Lines("perguntas-simuladas.txt"))
        {
            var said = line.TrimStart('>', ' ');
            var before = line.StartsWith('>') ? previous : null;
            if (expected.StartsWith("!!", StringComparison.Ordinal))
            {
                continue;
            }

            if (SmallTalk.Read(said) is not null || Courtesy.Crosses(said))
            {
                wrong.Add(said);
            }

            previous = data.Questions.Read(said, before, ImportBaseFixture.Today).Question ?? previous;
        }

        wrong.AddRange(new RandomQuestions(2026).Take(3000).Where(item => item.Expected is not null && (SmallTalk.Read(item.Text) is not null || Courtesy.Crosses(item.Text))).Select(item => item.Text));
        Assert.True(wrong.Count == 0, string.Join('\n', wrong.Take(20)));

        var plain = await Ask("quanto importamos de acetona da China em 2025?");
        var greeted = await Ask("Bom dia, tudo bem? Quanto importamos de acetona da China em 2025?");
        Assert.Equal("", plain.Message);
        Assert.StartsWith("Bom dia!", greeted.Message, StringComparison.Ordinal);
        Assert.DoesNotContain('?', greeted.Message);
        Assert.Equal((plain.Answer!.Headline, plain.Answer.Question.Kind), (greeted.Answer!.Headline, greeted.Answer.Question.Kind));

        Task<Reply> Ask(string text) => data.Create(new ImportBaseFixture.MemoryLessons()).AskAsync(text, null, Token);
    }

    [Fact]
    public async Task O_cumprimento_nao_perde_o_assunto_nem_esconde_o_que_nao_foi_entendido()
    {
        var assistant = data.Create(new ImportBaseFixture.MemoryLessons());
        var first = (await assistant.AskAsync("quanto importamos de acetona em 2025?", null, Token)).Answer!.Question;
        Assert.Null((await assistant.AskAsync("obrigada!", first, Token)).Answer);
        Assert.Equal(first.Selection.Period, (await assistant.AskAsync("e da Índia?", first, Token)).Answer!.Question.Selection.Period);

        var refused = await assistant.AskAsync("bom dia, quanto importamos de tíner?", null, Token);
        Assert.Equal(("tíner", true, true), (refused.Unknown, refused.Message.StartsWith("Bom dia", StringComparison.Ordinal), refused.Message.EndsWith("Não reconheci “tíner”.", StringComparison.Ordinal)));
    }

    /// <summary>Toda frase, em todo tom, é apresentável: sem número, sem marca por preencher, sem palavra dos limites.</summary>
    [Fact]
    public void Toda_resposta_e_cordial_e_varia()
    {
        foreach (var topic in Enum.GetValues<Topic>().Where(topic => topic is not (Topic.None or Topic.AllGood)))
        {
            foreach (var tone in Enum.GetValues<Tone>())
            {
                foreach (var name in new[] { "", "Marina" })
                {
                    var manner = Manner.Unknown with { Name = name };
                    var last = "";
                    HashSet<string> different = [];
                    for (var turn = 0; turn < 12; turn++)
                    {
                        (var said, manner) = SmallTalk.Reply(new Talk([topic], topic == Topic.Greeting ? "bom dia" : ""), tone, manner with { Name = name }, Morning.AddDays(turn));
                        Assert.True(topic is Topic.Distress or Topic.WhoAmI || said != last, $"{topic} {tone} repetiu: {said}");
                        Assert.True(topic == Topic.Distress ? said.Contains("188", StringComparison.Ordinal) : !Digit().IsMatch(said), said);
                        Assert.Matches(@"^[\p{Lu}].*[.!?]$", said);
                        Assert.DoesNotContain("{0}", said, StringComparison.Ordinal);
                        Assert.False(Courtesy.Crosses(said), said);
                        Assert.True(name.Length == 0 || said.Split(name).Length <= 2, said);
                        different.Add(said);
                        last = said;
                    }

                    Assert.True(topic is Topic.Distress or Topic.WhoAmI || different.Count >= 3, $"{topic} {tone}: {different.Count}");
                }
            }
        }
    }

    /// <summary>Um exemplo sugerido pela Lia que ela mesma não entendesse seria pior do que nenhum.</summary>
    [Fact]
    public void Os_exemplos_das_respostas_sao_entendidos()
    {
        HashSet<string> examples = [];
        foreach (var topic in new[] { Topic.Help, Topic.Lost, Topic.Complaint, Topic.WhoAreYou, Topic.AreYouHuman })
        {
            for (var turn = 0; turn < 6; turn++)
            {
                examples.UnionWith(Example().Matches(SmallTalk.Reply(new Talk([topic]), Tone.Neutral, Manner.Unknown with { Turn = turn }, Morning).Text).Select(match => match.Groups[1].Value));
            }
        }

        var previous = data.Questions.Read("preço do estireno mês a mês", null, ImportBaseFixture.Today).Question;
        Assert.True(examples.Count >= 8, string.Join('\n', examples));
        Assert.All(examples.Where(example => UsageHelp.Read(example) is null), example => Assert.NotNull(data.Questions.Read(example, example.StartsWith("e ", StringComparison.Ordinal) ? previous : null, ImportBaseFixture.Today).Question));
    }

    [Theory]
    [InlineData("oi", 9, "Bom dia|Olá|Oi")]
    [InlineData("oi", 15, "Boa tarde|Olá|Oi")]
    [InlineData("oi", 22, "Boa noite|Olá|Oi")]
    [InlineData("oi", 3, "Boa noite|Olá|Oi")]
    [InlineData("bom dia", 22, "Bom dia")]
    [InlineData("boa noite", 19, "Boa noite")]
    public void O_cumprimento_acompanha_a_hora_ou_o_que_foi_dito(string said, int hour, string expected)
    {
        var heard = Enumerable.Range(0, 6).Select(turn => SmallTalk.Reply(SmallTalk.Read(said)!, Tone.Neutral, Manner.Unknown with { Turn = turn }, Morning.Date.AddHours(hour)).Text.Split('!')[0]).Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(expected.Split('|').Order(StringComparer.Ordinal), heard);
    }

    /// <summary>O tom de costume aparece quando a mensagem não tem um próprio, e muda se a pessoa mudar.</summary>
    [Fact]
    public async Task O_jeito_de_falar_acompanha_o_da_pessoa_e_fica_guardado()
    {
        var store = new ImportBaseFixture.MemoryLessons();
        var assistant = data.Create(store);
        foreach (var said in new[] { "eae blz?", "vlw", "quanto vc importou de mek em 2025?" })
        {
            await assistant.AskAsync(said, null, Token);
        }

        Assert.Equal(Tone.Casual, store.Saved.Manner.Usual());
        Assert.Equal([new Trait("Seu jeito de falar", "Informal")], store.Saved.Manner.Traits());

        // Outra sessão lembra, e nada do que foi escrito foi guardado.
        assistant = data.Create(store);
        Assert.Equal(Tone.Casual, assistant.Learned.Manner.Usual());
        Assert.Empty(assistant.Learned.Corrections);
        Assert.Empty(assistant.Learned.Liked);

        for (var turn = 0; turn < 12; turn++)
        {
            await assistant.AskAsync("agradeço a gentileza", null, Token);
            await assistant.AskAsync("grato pela atenção", null, Token);
        }

        Assert.Equal(Tone.Formal, assistant.Learned.Manner.Usual());
        assistant.Forget(assistant.Learned.Manner.Traits().Single());
        Assert.Empty(store.Saved.Manner.Traits());
    }

    [Theory]
    [InlineData("me chamo marina", "Marina")]
    [InlineData("Oi, meu nome é ANA PAULA!", "Ana Paula")]
    [InlineData("sou o João da Silva, bom dia", "João da Silva")]
    [InlineData("pode me chamar de Zé, por favor", "Zé")]
    public async Task O_nome_so_e_lembrado_quando_a_pessoa_diz(string said, string name)
    {
        var store = new ImportBaseFixture.MemoryLessons();
        var assistant = data.Create(store);
        Assert.Contains("ainda não me disse", (await assistant.AskAsync("qual é o meu nome?", null, Token)).Message, StringComparison.Ordinal);
        Assert.Contains(name, (await assistant.AskAsync(said, null, Token)).Message, StringComparison.Ordinal);
        Assert.Equal(name, store.Saved.Manner.Name);
        Assert.Contains(name, (await data.Create(store).AskAsync("você lembra de mim?", null, Token)).Message, StringComparison.Ordinal);
        Assert.Contains(name, (await assistant.AskAsync("tchau", null, Token)).Message, StringComparison.Ordinal);

        await assistant.AskAsync("esqueça meu nome", null, Token);
        Assert.Equal("", store.Saved.Manner.Name);
        Assert.DoesNotContain(name, (await assistant.AskAsync("tchau", null, Token)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Quem_volta_depois_de_dias_e_recebido_de_volta()
    {
        var talk = SmallTalk.Read("bom dia")!;
        var (_, manner) = SmallTalk.Reply(talk, Tone.Neutral, Manner.Unknown, Morning);
        Assert.DoesNotContain("volta", SmallTalk.Reply(talk, Tone.Neutral, manner, Morning.AddDays(1)).Text, StringComparison.Ordinal);
        Assert.Contains("Que bom ter você de volta.", SmallTalk.Reply(talk, Tone.Neutral, manner, Morning.AddDays(9)).Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Bom dia", SmallTalk.Reply(talk, Tone.Neutral, manner, Morning.AddHours(1)).Text, StringComparison.Ordinal);
    }

    /// <summary>Uma ofensa não é devolvida, repetida, aprendida nem lembrada, e a conversa seguinte continua gentil.</summary>
    [Theory]
    [InlineData("vai se foder")]
    [InlineData("que merda")]
    [InlineData("sua burra!")]
    [InlineData("vc é uma idiota")]
    [InlineData("PORRAAA")]
    [InlineData("cala a boca, Lia")]
    [InlineData("bom dia, sua imbecil")]
    [InlineData("não gostei dessa merda")]
    public async Task Ofensas_recebem_um_limite_educado(string said)
    {
        var store = new ImportBaseFixture.MemoryLessons();
        var assistant = data.Create(store);
        HashSet<string> replies = [];
        for (var turn = 0; turn < 3; turn++)
        {
            var reply = await assistant.AskAsync(said, null, Token);
            Assert.Equal((null, "", true), (reply.Answer, reply.Unknown, reply.Crossed));
            Assert.False(Courtesy.Crosses(reply.Message), reply.Message);
            replies.Add(reply.Message);
        }

        Assert.Equal(3, replies.Count);
        Assert.Empty(store.Saved.Manner.Traits());
        Assert.StartsWith("Bom dia!", (await assistant.AskAsync("bom dia", null, Token)).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("porra, quanto importamos de acetona em 2025?")]
    [InlineData("quanto importamos de acetona em 2025, caralho?")]
    [InlineData("quanto importamos de acetona em 2025? sua burra")]
    public async Task Uma_pergunta_com_palavrao_ainda_recebe_o_numero_certo(string said)
    {
        var assistant = data.Create(new ImportBaseFixture.MemoryLessons());
        var plain = await assistant.AskAsync("quanto importamos de acetona em 2025?", null, Token);
        var reply = await assistant.AskAsync(said, null, Token);
        Assert.Equal(plain.Answer!.Headline, reply.Answer!.Headline);
        Assert.True(reply.Crossed);
        Assert.NotEqual("", reply.Message);
    }

    [Fact]
    public async Task Palavroes_nao_sao_ensinados_nem_viram_nome()
    {
        var store = new ImportBaseFixture.MemoryLessons();
        var assistant = data.Create(store);
        var refused = await assistant.AskAsync("quanto importamos dessa bosta de tíner?", null, Token);
        Assert.Equal((null, "", "Vamos manter a conversa respeitosa. Pode fazer a pergunta de outro jeito?"), (refused.Answer, refused.Unknown, refused.Message));
        Assert.Equal("Prefiro não guardar essas palavras.", await assistant.TeachAsync(new Lesson("bosta", "acetona"), null, Token));
        await assistant.AskAsync("me chamo Babaca", null, Token);
        Assert.Equal((0, ""), (store.Saved.Corrections.Count, store.Saved.Manner.Name));
        Assert.True((await assistant.AskAsync("merda, mude para o modo escuro", null, Token)) is { Command: AssistantCommand.UseDarkTheme });
    }

    /// <summary>Nenhum nome da base pode ser tomado por um palavrão: "Piranhas" é um município e "Cu", o cobre.</summary>
    [Fact]
    public async Task Nenhum_nome_da_base_e_tomado_por_ofensa()
    {
        var general = await data.Reader.GetOptionsAsync(data.Coverage, Imports.Domain.ImportBase.General, Token);
        var municipal = await data.Reader.GetOptionsAsync(data.Coverage, Imports.Domain.ImportBase.Municipal, Token);
        using var file = new StreamReader(typeof(ConversationTests).Assembly.GetManifestResourceStream("paises.txt")!);
        string[] names = [.. general.Countries, .. general.States, .. general.Places, .. municipal.Countries, .. municipal.States, .. municipal.Places, .. (await file.ReadToEndAsync(Token)).Split('\n'), "Piranhas", "Cu", "Rolândia", "Pau-brasil"];
        Assert.DoesNotContain(names, name => Courtesy.Crosses(name) || SmallTalk.Read(name) is not null);
    }

    [Fact]
    public void Lembrancas_estranhas_no_arquivo_sao_descartadas()
    {
        var strange = new Manner { Name = "<b>1</b>", Casual = -4, Formal = 9000, Turn = -1 }.Checked();
        Assert.Equal(("", 0, 20, 0), (strange.Name, strange.Casual, strange.Formal, strange.Turn));
        Assert.Equal("", new Manner { Name = null! }.Checked().Name);
        Assert.Equal("Ana d'Ávila", new Manner { Name = "Ana d'Ávila" }.Checked().Name);
    }

    private static IEnumerable<(string Said, string Expected)> Lines(string file)
    {
        using var text = new StreamReader(typeof(ConversationTests).Assembly.GetManifestResourceStream(file)!);
        return [.. text.ReadToEnd().ReplaceLineEndings("\n").Split('\n').Where(line => line.Length > 0 && line[0] != '#' && line.Contains(" =>", StringComparison.Ordinal))
            .Select(line => (line[..line.LastIndexOf(" =>", StringComparison.Ordinal)], line[(line.LastIndexOf(" =>", StringComparison.Ordinal) + 3)..].Trim()))];
    }

    [GeneratedRegex("“([^”]+)”")]
    private static partial Regex Example();

    [GeneratedRegex(@"\d")]
    private static partial Regex Digit();
}
