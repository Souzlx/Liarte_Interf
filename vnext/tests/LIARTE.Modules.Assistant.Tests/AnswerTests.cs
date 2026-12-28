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

    /// <summary>A mudança de uma participação é em pontos percentuais; dizer "%" daria outro número.</summary>
    [Fact]
    public async Task Participacao_que_mudou_sai_em_pontos_percentuais()
    {
        var answer = await AskAsync("a participação da China na acetona aumentou em 2025?");
        ExactRatio Portion(int year) => ExactRatio.Create(Sum(General("29141100", year).Where(fact => fact.Country == "China"), Cif) * 100, Sum(General("29141100", year), Cif))!.Value;
        var (now, before) = (Portion(2025), Portion(2024));
        var points = ExactRatio.Create((now.Numerator * before.Denominator) - (before.Numerator * now.Denominator), now.Denominator * before.Denominator);
        Assert.Equal((ExactNumbers.Format(now, 1) + " %", ExactNumbers.Signed(points, 1) + " p.p."), (answer.Headline.Value, answer.Headline.Detail));
        Assert.Equal([("jan/25 – dez/25", ExactNumbers.Format(now, 1) + " %"), ("jan/24 – dez/24", ExactNumbers.Format(before, 1) + " %")], answer.Figures.Select(figure => (figure.Title, figure.Value)));
    }

    [Theory]
    [InlineData("quais países começaram a vender acetona em 2025", 2025, 2024, "Origens que entraram")]
    [InlineData("quais países deixaram de vender acetona em 2025", 2024, 2025, "Origens que saíram")]
    public async Task Quem_entrou_e_quem_saiu(string question, int present, int absent, string title)
    {
        var answer = await AskAsync(question);
        var known = General("29141100", absent).Select(fact => SourceLabels.Country(fact.Country)).ToHashSet();
        var expected = General("29141100", present).GroupBy(fact => SourceLabels.Country(fact.Country)).Where(group => !known.Contains(group.Key))
            .Select(group => (group.Key, Value: Sum(group, Cif), Kg: Sum(group, fact => fact.Kg))).OrderByDescending(item => item.Value).ThenBy(item => item.Key, StringComparer.Ordinal).ToArray();
        Assert.Equal((title, ExactNumbers.Format(expected.Length)), (answer.Headline.Title, answer.Headline.Value));
        Assert.Equal(expected.Select(item => (item.Key, ExactNumbers.CompactMoney(item.Value), ExactNumbers.Format(item.Kg) + " kg")), answer.Rows.Select(row => (row.Label, row.Value, row.Detail)));
    }

    [Fact]
    public async Task Primeira_importacao_avisa_quando_a_base_comeca_nela()
    {
        foreach (var country in new[] { "China", "Bélgica", "Índia" })
        {
            var answer = await AskAsync($"quando foi a primeira importação de acetona da {country}");
            var facts = data.Facts.Where(fact => fact.Base == ImportBase.General && fact.Code == "29141100" && SourceLabels.Country(fact.Country) == country).ToArray();
            var first = Month.FromIndex(facts.Min(fact => fact.Month.Index));
            Assert.Equal(("Primeira importação", first.Label), (answer.Headline.Title, answer.Headline.Value));
            Assert.Equal(ExactNumbers.Money(Sum(facts.Where(fact => fact.Month == first), Cif)), answer.Figures[0].Exact);
            Assert.Equal(first == data.Coverage.Start, answer.Notice.Contains("A base começa em", StringComparison.Ordinal));
        }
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

    /// <summary>Um mês sem importações é zero; o que a base não cobre, ou não está completo, não vira número.</summary>
    [Fact]
    public async Task Variacao_compara_com_o_periodo_logo_antes_e_deixa_incompletos_de_fora()
    {
        var year = await AskAsync("variação anual da acetona");
        BigInteger[] totals = [.. new[] { 2023, 2024, 2025 }.Select(number => Sum(General("29141100", number), Cif))];
        Assert.Equal(["2025", "2024", "2023"], year.Rows.Select(row => row.Label));
        Assert.Equal(ExactNumbers.Signed(ExactRatio.Create((totals[2] - totals[1]) * 100, totals[1]), 1) + " %", year.Headline.Value);
        Assert.Equal(("—", "—"), (year.Rows[2].Value, year.Rows[2].Detail));
        Assert.Equal("jan/26 – set/26 ficou de fora: ano incompleto. A base não tem o período anterior a 2023.", year.Notice);

        // Janeiro de 2025 se compara com dezembro de 2024, que está fora do período pedido.
        var months = await AskAsync("variação mensal da acetona em 2025");
        var january = Sum(General("29141100", 2025).Where(fact => fact.Month.Number == 1), Cif);
        var december = Sum(General("29141100", 2024).Where(fact => fact.Month.Number == 12), Cif);
        Assert.Equal(12, months.Rows.Count);
        Assert.Equal(12, months.Series.Count);
        Assert.Equal(ExactNumbers.Signed(ExactRatio.Create((january - december) * 100, december), 1) + " %", months.Rows[^1].Detail);

        var falls = await AskAsync("em quais meses a importação de acetona caiu em 2025");
        Assert.Equal(months.Rows.Where(row => row.Value.StartsWith('-')), falls.Rows);
        Assert.Equal($"{falls.Rows.Count} de 12", falls.Headline.Value);
    }

    [Fact]
    public async Task Tabela_fecha_com_o_total_e_o_pior_mes_pode_ser_um_sem_importacoes()
    {
        var table = (await AskAsync("importações por país e por porto em 2025")).Table!;
        var total = await AskAsync("quanto importamos em 2025");
        Assert.Equal("US$", table.Corner);
        Assert.Equal(total.Headline.Exact, table.Rows[^1].Cells[^1].Exact);
        Assert.True(table.Rows[^1].IsTotal);
        Assert.All(table.Rows, row => Assert.Equal(table.Columns.Count, row.Cells.Count));

        // Em março de 2025 não veio acetona.
        Assert.DoesNotContain(General("29141100", 2025), fact => fact.Month.Number == 3);
        var worst = (await AskAsync("qual o pior mês de cada produto em 2025")).Table!;
        Assert.All(worst.Rows, row => Assert.True(row.Cells[1].Text == "0" || data.Facts.Where(fact => fact.Base == ImportBase.General && fact.Month.Year == 2025 && row.Label.EndsWith(fact.Code, StringComparison.Ordinal)).Select(fact => fact.Month).Distinct().Count() == 12));
        Assert.Contains(worst.Rows, row => row.Cells[1].Text == "0");
    }

    /// <summary>Cada coluna diz a sua unidade e fecha com a resposta de um número só.</summary>
    [Fact]
    public async Task Varios_numeros_cabem_na_mesma_tabela()
    {
        var answer = await AskAsync("valor, peso, preço e frete por país em 2025");
        var table = answer.Table!;
        Assert.Equal("Origem", table.Corner);
        Assert.Equal(["Valor CIF (US$)", "Peso (kg)", "CIF/kg (US$)", "Frete (US$)"], table.Columns);
        Assert.Equal(("Total", true), (table.Rows[^1].Label, table.Rows[^1].IsTotal));
        foreach (var (question, column) in new[] { ("valor", 0), ("peso", 1), ("preço", 2), ("frete", 3) }.Select(item => ($"{item.Item1} das importações em 2025", item.Item2)))
        {
            var single = (await AskAsync(question)).Headline.Value;
            Assert.Equal(single.Replace("US$ ", "", StringComparison.Ordinal).Replace(" kg", "", StringComparison.Ordinal), table.Rows[^1].Cells[column].Text);
        }

        var months = (await AskAsync("valor e peso mês a mês em 2025")).Table!;
        Assert.Equal(["Dezembro de 2025", "Janeiro de 2025"], new[] { months.Rows[0].Label, months.Rows[^2].Label });
        Assert.Equal(13, months.Rows.Count);

        // Na base municipal, o valor já é o FOB.
        Assert.Equal(["Valor FOB (US$)", "Peso (kg)"], (await AskAsync("valor, valor FOB e peso por cidade em 2025")).Table!.Columns);

        var figures = await AskAsync("frete e seguro da China em 2025");
        Assert.Equal(("Frete", "Seguro"), (figures.Headline.Title, figures.Figures[0].Title));
    }

    /// <summary>Total sem a combinação mais a combinação é o total de tudo, e a origem que sai por inteiro não é contada.</summary>
    [Fact]
    public async Task Combinacao_excluida_sai_uma_vez_so()
    {
        var rest = await AskAsync("quanto importamos em 2025 sem a acetona da China");
        var facts = data.Facts.Where(fact => fact.Base == ImportBase.General && fact.Month.Year == 2025).ToArray();
        var gone = facts.Where(fact => fact.Code == "29141100" && fact.Country == "China").ToArray();
        Assert.NotEmpty(gone);
        Assert.Equal(ExactNumbers.Money(Sum(facts, Cif) - Sum(gone, Cif)), rest.Headline.Exact);
        Assert.Contains("sem Acetona (China)", rest.Scope);
        Assert.False(rest.CanOpen);

        // As duas exclusões têm a acetona da China para São Paulo em comum.
        var both = await AskAsync("quanto importamos em 2025 sem a acetona da China e sem a acetona de São Paulo");
        Assert.Equal(ExactNumbers.Money(Sum(facts.Where(fact => fact.Code != "29141100" || (fact.Country != "China" && SourceLabels.State(fact.State) != "SP")), Cif)), both.Headline.Exact);

        var countries = await AskAsync("quantos países venderam acetona em 2025 sem a acetona da China");
        Assert.Equal($"{General("29141100", 2025).Select(fact => SourceLabels.Country(fact.Country)).Distinct().Count() - 1}", countries.Headline.Value);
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
