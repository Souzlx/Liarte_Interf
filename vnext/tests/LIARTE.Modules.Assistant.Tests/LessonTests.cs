using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.Tests;

public sealed class LessonTests(ImportBaseFixture data)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Palavra_ensinada_passa_a_valer_e_da_o_mesmo_numero()
    {
        var store = new ImportBaseFixture.MemoryLessons();
        var assistant = data.Create(store);
        var before = await assistant.AskAsync("quanto importamos de solventes em 2025?", null, Token);
        Assert.Null(before.Answer);
        Assert.Equal("solventes", before.Unknown);

        Assert.Equal("", await assistant.TeachAsync(new Lesson(before.Unknown, " acetona e MEK "), null, Token));
        var after = await assistant.AskAsync("quanto importamos de solventes em 2025?", null, Token);
        var plain = await assistant.AskAsync("quanto importamos de acetona e MEK em 2025?", null, Token);
        Assert.Equal(plain.Answer!.Headline, after.Answer!.Headline);
        Assert.Equal("solventes", after.Used.Single().Said);
        Assert.Empty(plain.Used);

        // Vale no singular, em outra pergunta e depois de reabrir; e deixa de valer ao esquecer.
        var reopened = data.Create(store);
        Assert.NotNull((await reopened.AskAsync("qual país mais vendeu Solvente?", null, Token)).Answer);
        reopened.Forget(new Lesson("SOLVENTES", ""));
        Assert.Equal("Não reconheci “solventes”.", (await reopened.AskAsync("importações de solventes", null, Token)).Message);
        Assert.Empty(store.Saved.Corrections);
    }

    [Fact]
    public async Task Correcao_vale_so_para_a_pergunta_inteira()
    {
        var assistant = data.Create(new ImportBaseFixture.MemoryLessons());
        Assert.Equal("", await assistant.TeachAsync(new Lesson("como foi a acetona?", "evolução do preço da acetona em 2025", IsWholeQuestion: true), null, Token));
        Assert.Equal((QuestionKind.Evolution, Measure.Price), Read(await assistant.AskAsync("Como foi a acetona", null, Token)));
        Assert.Equal((QuestionKind.Total, Measure.Value), Read(await assistant.AskAsync("como foi a acetona em 2025?", null, Token)));

        static (QuestionKind, Measure) Read(Reply reply) => (reply.Answer!.Question.Kind, reply.Answer.Question.Measure);
    }

    /// <summary>Uma lição não ensina o que o assistente não sabe ler, nem se apoia em outra lição.</summary>
    [Theory]
    [InlineData("tíner", "Não reconheci “tíner”.")]
    [InlineData("tudo sem o frete", "Tirando só o frete, ainda sobra o seguro. O FOB é sem os dois: peça o valor ou o preço FOB.")]
    [InlineData("estoque de acetona", "Por enquanto, só respondo sobre Importações.")]
    [InlineData("  ", "Faça uma pergunta sobre Importações.")]
    public async Task Significado_incompreensivel_nao_e_guardado(string meaning, string reason)
    {
        var store = new ImportBaseFixture.MemoryLessons();
        var assistant = data.Create(store);
        await assistant.TeachAsync(new Lesson("cetonas", "acetona e MEK"), null, Token);
        Assert.Equal(reason, await assistant.TeachAsync(new Lesson("solventes", meaning), null, Token));
        Assert.Equal(meaning == "tíner" ? "Não reconheci “cetonas”." : reason, await assistant.TeachAsync(new Lesson("solventes", meaning == "tíner" ? "cetonas" : meaning), null, Token));
        Assert.Equal("cetonas", store.Saved.Corrections.Single().Said);
    }

    [Fact]
    public void Licoes_trocam_so_o_trecho_uma_vez_e_tem_limite()
    {
        var lessons = Lessons.None.With(new Lesson("sol", "acetona")).With(new Lesson("sol forte", "MEK")).With(new Lesson("vizinhos", "sol"));
        Assert.Equal("de MEK, acetona e solventes (sol)", lessons.Without(new Lesson("sol", "")).With(new Lesson("sol", "acetona")).Apply("de Sol Forte, SOL e solventes (vizinhos)").Text);
        Assert.Equal("estireno", lessons.With(new Lesson("Sol", "estireno")).Apply("sol").Text);

        var many = Enumerable.Range(0, 600).Aggregate(Lessons.None, (all, index) => all.With(new Lesson($"termo{index}", "acetona")).WithLiked($"pergunta {index}", true));
        Assert.Equal((Lessons.MaximumLessons, Lessons.MaximumLiked), (many.Corrections.Count, many.Liked.Count));
        Assert.Equal("pergunta 599", many.Liked[0]);
        Assert.True(many.Likes("Pergunta 599?"));
        Assert.False(many.WithLiked("pergunta 599", false).Likes("pergunta 599"));
    }
}
