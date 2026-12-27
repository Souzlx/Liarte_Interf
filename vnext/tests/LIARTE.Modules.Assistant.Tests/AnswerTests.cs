using System.Numerics;
using LIARTE.Modules.Assistant.Application;
using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>Os números esperados são somados aqui, direto dos fatos da fonte simulada, sem usar a base nem as consultas do aplicativo.</summary>
public sealed class AnswerTests(ImportBaseFixture data)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Total_mostra_valor_peso_e_preco_exatos()
    {
        var answer = await AskAsync("Quanto importamos de acetona da China em 2025?");
        var facts = General("29141100", 2025).Where(fact => fact.Country == "China").ToArray();
        Assert.NotEmpty(facts);
        var (value, weight) = (Sum(facts, Cif), Sum(facts, fact => fact.Kg));
        Assert.Equal(ExactNumbers.Money(value), answer.Headline.Exact);
        Assert.Equal(ExactNumbers.CompactMoney(value), answer.Headline.Value);
        Assert.Equal([ExactNumbers.Format(weight) + " kg", "US$ " + ExactNumbers.Format(ExactRatio.Create(value, 100 * weight), 3)], answer.Figures.Select(figure => figure.Value));
        Assert.Equal("Acetona · China · jan/25 – dez/25", answer.Scope);
        Assert.Contains("Brasil", answer.Notice);
        Assert.True(answer.Revision.IsSimulated);
        Assert.Equal("", (await AskAsync("importação de acetona da China em 2025")).Notice);
        Assert.Equal("", (await AskAsync("qual a participação da China nos acetatos")).Notice);
        Assert.Contains("Brasil", (await AskAsync("quanto nós gastamos com acetatos")).Notice);
    }

    [Theory]
    [InlineData("quais países venderam mais acetona em 2025", "country")]
    [InlineData("top 5 produtos em 2025", "product")]
    [InlineData("quais estados importaram mais acetona em 2025", "state")]
    [InlineData("por onde entra a acetona em 2025", "place")]
    [InlineData("em quais meses entrou mais acetona em 2025", "month")]
    public async Task Listas_somam_cada_grupo_e_a_participacao(string question, string dimension)
    {
        var answer = await AskAsync(question);
        var facts = dimension == "product" ? [.. data.Facts.Where(fact => fact.Base == ImportBase.General && fact.Month.Year == 2025)] : General("29141100", 2025).ToArray();
        var total = Sum(facts, Cif);
        var expected = facts.GroupBy(fact => dimension switch
        {
            "country" => SourceLabels.Country(fact.Country),
            "product" => $"{ImportCatalog.ProductName(fact.Code, fact.Description)} · {fact.Code}",
            "state" => SourceLabels.State(fact.State),
            "place" => fact.Place[(fact.Place.IndexOf('-', StringComparison.Ordinal) + 2)..],
            _ => fact.Month.Label,
        }).Select(group => (group.Key, Value: Sum(group, Cif))).OrderByDescending(item => item.Value).ThenBy(item => item.Key, StringComparer.Ordinal).Take(5).ToArray();
        Assert.Equal(expected.Select(item => (item.Key, ExactNumbers.CompactMoney(item.Value), ExactNumbers.Format(ExactRatio.Create(item.Value * 100, total), 1) + " %")),
            answer.Rows.Select(row => (row.Label, row.Value, row.Detail)));
        Assert.Equal(expected[0].Key, answer.Headline.Value);
        Assert.Equal(ExactNumbers.Money(total), answer.Figures[0].Exact);
    }

    [Fact]
    public async Task Menor_preco_ignora_volumes_irrelevantes_e_avisa()
    {
        var answer = await AskAsync("qual origem tem o menor preço de acetona em setembro de 2026");
        var groups = data.Facts.Where(fact => fact.Base == ImportBase.General && fact.Code == "29141100" && fact.Month == new Month(2026, 9)).GroupBy(fact => SourceLabels.Country(fact.Country))
            .Select(group => (group.Key, Kg: Sum(group, fact => fact.Kg), Value: Sum(group, Cif))).Where(item => item.Kg > 0).ToArray();
        var relevant = groups.Where(item => item.Kg >= 1000).ToArray();
        var expected = (relevant.Length > 0 ? relevant : groups).OrderBy(item => ExactRatio.Create(item.Value, item.Kg)!.Value).ThenBy(item => item.Key, StringComparer.Ordinal).Take(5).Select(item => item.Key);
        Assert.Equal(expected, answer.Rows.Select(row => row.Label));
        Assert.Equal(relevant.Length > 0 && relevant.Length < groups.Length, answer.Notice.Contains("menos de 1.000 kg", StringComparison.Ordinal));
        Assert.All(answer.Rows, row => Assert.Null(row.Percentage));
    }

    [Fact]
    public async Task Comparacao_participacao_e_ultima_vez()
    {
        var comparison = await AskAsync("compare acetona em 2026 com 2025");
        var now = Sum(General("29141100", 2026), Cif);
        var before = Sum(General("29141100", 2025).Where(fact => fact.Month.Number <= 9), Cif);
        Assert.Equal(ExactNumbers.Signed(ExactRatio.Create((now - before) * 100, before), 1) + " %", comparison.Headline.Value);
        Assert.Equal([("jan/26 – set/26", ExactNumbers.Money(now)), ("jan/25 – set/25", ExactNumbers.Money(before))], comparison.Figures.Select(figure => (figure.Title, figure.Exact)));

        var share = await AskAsync("qual a participação da China na acetona em 2025");
        var all = General("29141100", 2025).ToArray();
        Assert.Equal(ExactNumbers.Format(ExactRatio.Create(Sum(all.Where(fact => fact.Country == "China"), Cif) * 100, Sum(all, Cif)), 1) + " %", share.Headline.Value);

        var latest = await AskAsync("quando foi a última importação de acetona da China");
        var last = data.Facts.Where(fact => fact.Base == ImportBase.General && fact.Code == "29141100" && fact.Country == "China").Max(fact => fact.Month.Index);
        Assert.Equal(Month.FromIndex(last).Label, latest.Headline.Value);
    }

    [Fact]
    public async Task Evolucao_tem_todos_os_meses_e_medias_exatas()
    {
        var answer = await AskAsync("evolução da acetona em 2025");
        var months = Enumerable.Range(1, 12).Select(number => Sum(General("29141100", 2025).Where(fact => fact.Month.Number == number), Cif)).ToArray();
        Assert.Equal(months.Select(ExactNumbers.CompactMoney), answer.Series.Select(point => point.Text));
        var total = months.Aggregate(BigInteger.Zero, (sum, value) => sum + value);
        Assert.Equal(ExactNumbers.CompactMoney(ExactRatio.Create(total, 12)!.Value.RoundScaled(0)), answer.Figures.Single(figure => figure.Title == "Média mensal").Value);
        var average = await AskAsync("média mensal de acetona em 2025");
        Assert.Equal(ExactNumbers.CompactMoney(ExactRatio.Create(total, 12)!.Value.RoundScaled(0)), average.Headline.Value);
        var years = await AskAsync("importações de acetona por ano");
        Assert.Equal(["jan/26 – set/26", "2025", "2024", "2023"], years.Rows.Select(row => row.Label));
        Assert.Equal(ExactNumbers.CompactMoney(total), years.Rows[1].Value);
        var missing = await AskAsync("o preço do estireno caiu em setembro de 2026?");
        Assert.Equal(("Sem comparação", "Sem CIF/kg em ago/26"), (missing.Headline.Value, missing.Headline.Detail));
        Assert.Equal(ExactNumbers.CompactMoney(months.Max()), answer.Figures.Single(figure => figure.Title.StartsWith("Maior", StringComparison.Ordinal)).Value);
    }

    [Fact]
    public async Task Registros_e_base_municipal()
    {
        var records = await AskAsync("quais as 3 maiores importações de acetona em 2025");
        Assert.Equal(General("29141100", 2025).Select(Cif).OrderDescending().Take(3).Select(ExactNumbers.CompactMoney), records.Rows.Select(row => row.Value));

        var cities = await AskAsync("qual cidade mais importou acetona em 2025");
        var expected = data.Facts.Where(fact => fact.Base == ImportBase.Municipal && fact.Code == "2914" && fact.Month.Year == 2025)
            .GroupBy(fact => fact.Place).Select(group => (group.Key, Value: Sum(group, fact => fact.FobCents))).OrderByDescending(item => item.Value).First();
        Assert.Equal(expected.Key, cities.Headline.Value);
        Assert.Contains("SH4 2914", cities.Scope);
        Assert.Contains("base municipal", cities.Scope);
        Assert.Contains("SH4", cities.Notice);
        Assert.Equal("Valor FOB", cities.Headline.Title);
    }

    /// <summary>Mesma pergunta, mesmos números da tela aberta com o recorte da resposta.</summary>
    [Theory]
    [InlineData("quanto importamos de estireno da Alemanha no último ano")]
    [InlineData("qual produto mais importado de SP em 2026")]
    [InlineData("evolução do peso de acetatos em 2024")]
    public async Task Resposta_coincide_com_a_tela_de_importacoes(string question)
    {
        var answer = await AskAsync(question);
        var screen = await data.Reader.QueryAsync(answer.Question.Selection, answer.Revision.Id, Token);
        var total = screen.Analysis.Total;
        var figures = answer.Figures.Append(answer.Headline).Select(figure => figure.Value);
        Assert.Contains(answer.Question.Measure == Measure.Weight ? ExactNumbers.Format(total.Kg) + " kg" : ExactNumbers.CompactMoney(total.ValueCents), figures);
    }

    [Fact]
    public async Task Periodo_coberto_sem_registros_nao_vira_zero()
    {
        var reader = data.Reader;
        var empty = Coverage().First(selection => data.Facts.All(fact => fact.Base != ImportBase.General || fact.Code != selection.Codes[0] || fact.Month != selection.Period.Start || SourceLabels.Country(fact.Country) != selection.Countries[0]));
        var revision = await reader.GetActiveRevisionAsync(Token);
        var operations = new ImportOperations(reader, reader);
        foreach (var question in new[]
        {
            new ImportQuestion { Kind = QuestionKind.Total, Selection = empty },
            new ImportQuestion { Kind = QuestionKind.Ranking, By = Dimension.State, Selection = empty },
            new ImportQuestion { Kind = QuestionKind.Evolution, Selection = empty },
            new ImportQuestion { Kind = QuestionKind.Latest, Selection = empty },
            new ImportQuestion { Kind = QuestionKind.Records, Selection = empty },
        })
        {
            var answer = await operations.ExecuteAsync(question, revision!, Token);
            Assert.Equal("Sem importações", answer.Headline.Value);
            Assert.Empty(answer.Rows);
        }

        IEnumerable<Selection> Coverage() =>
            from code in new[] { "28252020", "29051210", "29156019", "39022000", "29141100" }
            from month in data.Coverage.Months
            from country in new[] { "África do Sul", "Arábia Saudita", "Taiwan", "Bélgica" }
            select new Selection { Period = new MonthRange(month, month), Codes = [code], Countries = [country] };
    }

    [Fact]
    public async Task Cancelamento_e_base_ausente()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => data.Assistant.AskAsync("importações de 2025", null, cancelled.Token));
        await Assert.ThrowsAsync<ArgumentException>(() => new ImportOperations(data.Reader, data.Reader).ExecuteAsync(
            new ImportQuestion { Kind = QuestionKind.Ranking, Selection = new Selection { Period = data.Coverage } }, null!, Token));
    }

    private async Task<Answer> AskAsync(string question)
    {
        var reply = await data.Assistant.AskAsync(question, null, Token);
        Assert.Equal("", reply.Message);
        return reply.Answer!;
    }

    private IEnumerable<TradeFact> General(string code, int year) =>
        data.Facts.Where(fact => fact.Base == ImportBase.General && fact.Code == code && fact.Month.Year == year);

    private static BigInteger Cif(TradeFact fact) => (BigInteger)fact.FobCents + fact.FreightCents!.Value + fact.InsuranceCents!.Value;

    private static BigInteger Sum(IEnumerable<TradeFact> facts, Func<TradeFact, BigInteger> value) => facts.Aggregate(BigInteger.Zero, (sum, fact) => sum + value(fact));
}
