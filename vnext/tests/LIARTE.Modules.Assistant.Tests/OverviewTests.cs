using System.Numerics;
using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>O painel ao lado da conversa. Os números esperados são somados aqui, direto dos fatos da fonte simulada.</summary>
public sealed class OverviewTests(ImportBaseFixture data)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Meses_preco_e_origens_sao_os_da_base()
    {
        var overview = (await AskAsync("quanto importamos de acetona em 2025?")).Overview!;
        var facts = data.Facts.Where(fact => fact.Base == ImportBase.General && fact.Code == "29141100" && fact.Month.Year == 2025).ToArray();
        var months = Enumerable.Range(1, 12).Select(month => facts.Where(fact => fact.Month.Number == month).ToArray()).ToArray();
        Assert.Equal(("Acetona", "jan/25 – dez/25", null), (overview.Title, overview.Period, overview.Focus));
        Assert.Equal("Valor CIF", overview.Amounts!.Title);
        Assert.Equal(months.Select(month => ExactNumbers.CompactMoney(Sum(month, Cif))), overview.Amounts.Points.Select(point => point.Text));
        Assert.Equal("CIF/kg", overview.Prices!.Title);
        Assert.Equal(months.Select(month => Sum(month, fact => fact.Kg) is { IsZero: false } kg ? "US$ " + ExactNumbers.Format(ExactRatio.Create(Sum(month, Cif), 100 * kg), 3) : "—"),
            overview.Prices.Points.Select(point => point.Text));

        var origins = facts.GroupBy(fact => SourceLabels.Country(fact.Country)).Select(group => (group.Key, Value: Sum(group, Cif)))
            .OrderByDescending(item => item.Value).ThenBy(item => item.Key, StringComparer.Ordinal).ToArray();
        Assert.Equal("Origens", overview.ListTitle);
        Assert.Equal(origins.Length, overview.Count);
        Assert.Equal(origins.Select(item => (item.Key, ExactNumbers.CompactMoney(item.Value), ExactNumbers.Format(ExactRatio.Create(item.Value * 100, Sum(facts, Cif)), 1) + " %")),
            overview.Rows.Select(row => (row.Label, row.Value, row.Detail)));
    }

    /// <summary>Um mês não faz um gráfico: ele aparece destacado no fim de um ano, e a lista continua sendo só dele.</summary>
    [Theory]
    [InlineData("acetona em setembro de 2026", "2025-10", "2026-09")]
    [InlineData("última importação de acetona", "2025-10", "2026-09")]
    [InlineData("acetona em março de 2023", "2023-01", "2023-03")]
    public async Task Um_mes_so_aparece_no_fim_de_um_ano(string question, string first, string last)
    {
        var answer = await AskAsync(question);
        var overview = answer.Overview!;
        Assert.Equal((first, last), (Iso(overview.Amounts!.Points[0].Month), Iso(overview.Amounts.Points[^1].Month)));
        Assert.Equal(answer.Question.Selection.Period, overview.Focus);
        Assert.Equal(last, Iso(overview.Focus!.End));
        Assert.True(overview.ListTitle.Length == 0 || overview.ListTitle.EndsWith(overview.Focus.ShortLabel, StringComparison.Ordinal), overview.ListTitle);
    }

    /// <summary>O painel completa a resposta: não repete o gráfico nem a lista que já estão nela.</summary>
    [Theory]
    [InlineData("acetona em 2025", true, true, "Origens")]
    [InlineData("acetona por país em 2025", true, true, "UFs")]
    [InlineData("acetona da China em 2025", true, true, "UFs")]
    [InlineData("importações da China em 2025", true, true, "Produtos")]
    [InlineData("acetona mês a mês em 2025", false, true, "Origens")]
    [InlineData("preço da acetona mês a mês em 2025", true, false, "Origens")]
    [InlineData("peso da acetona em 2025", true, true, "Origens, peso")]
    [InlineData("frete da acetona em 2025", true, true, "Origens, frete")]
    [InlineData("compare a acetona em 2026 com 2025", true, true, "Origens, ")]
    public async Task Mostra_o_que_a_resposta_nao_traz(string question, bool amounts, bool prices, string list)
    {
        var overview = (await AskAsync(question)).Overview!;
        Assert.Equal((amounts, prices), (overview.Amounts is not null, overview.Prices is not null));
        Assert.StartsWith(list, overview.ListTitle, StringComparison.Ordinal);
        Assert.True(list.EndsWith(' ') || overview.ListTitle == list, overview.ListTitle);
    }

    /// <summary>A soma dos meses e da lista é sempre o total do recorte, também com exclusões, regiões e base municipal.</summary>
    [Theory]
    [InlineData("quanto importamos em 2025")]
    [InlineData("importações sem a acetona da China em 2025")]
    [InlineData("acetona da Europa em 2025")]
    [InlineData("acetona no sudeste em 2025")]
    [InlineData("peso de MEK em 2024")]
    [InlineData("acetona e MEK em agosto de 2026")]
    [InlineData("importações sem China em 2025")]
    [InlineData("quanto santos importou em 2025")]
    [InlineData("importações por município em 2025")]
    public async Task Meses_e_lista_fecham_com_o_total(string question)
    {
        var answer = await AskAsync(question);
        var overview = answer.Overview!;
        var period = answer.Question.Selection.Period;
        var months = overview.Amounts!.Points.Where(point => period.Contains(point.Month)).Aggregate(BigInteger.Zero, (sum, point) => sum + point.Value!.Value.Numerator);
        var headline = answer.Rows.Count > 0 ? answer.Figures[0] : answer.Headline;
        Assert.Equal(answer.Question.Measure == Measure.Weight ? headline.Value : headline.Exact, answer.Question.Measure == Measure.Weight ? ExactNumbers.Format(months) + " kg" : ExactNumbers.Money(months));
        if (overview.Count is > 0 and <= Overview.MaximumRows)
        {
            var shares = overview.Rows.Aggregate((ExactRatio)BigInteger.Zero, (sum, row) =>
                ExactRatio.Create((sum.Numerator * row.Percentage!.Value.Denominator) + (row.Percentage.Value.Numerator * sum.Denominator), sum.Denominator * row.Percentage.Value.Denominator)!.Value);
            Assert.Equal(100, shares.Numerator / shares.Denominator);
            Assert.True((shares.Numerator % shares.Denominator).IsZero);
        }

        Assert.True(overview.Rows.Count <= Overview.MaximumRows);
    }

    [Fact]
    public async Task Exclusao_vale_tambem_no_painel()
    {
        var overview = (await AskAsync("importações por estado sem a acetona da China em 2025")).Overview!;
        var kept = data.Facts.Where(fact => fact.Base == ImportBase.General && fact.Month.Year == 2025 && !(fact.Code == "29141100" && fact.Country == "China")).ToArray();
        Assert.Contains("sem", overview.Title, StringComparison.Ordinal);
        Assert.Equal(kept.GroupBy(fact => fact.Month).OrderBy(group => group.Key).Select(group => ExactNumbers.CompactMoney(Sum(group, Cif))), overview.Amounts!.Points.Select(point => point.Text));
        Assert.Equal(ExactNumbers.CompactMoney(Sum(kept.Where(fact => fact.Country == "China"), Cif)), overview.Rows.Single(row => row.Label == "China").Value);
    }

    [Fact]
    public async Task Conversa_nao_traz_painel() =>
        Assert.Null((await data.Assistant.AskAsync("obrigado", null, Token)).Answer);

    private async Task<Answer> AskAsync(string question)
    {
        var reply = await data.Assistant.AskAsync(question, null, Token);
        Assert.True(reply.Answer is not null, $"{question}: {reply.Message}");
        return reply.Answer!;
    }

    private static string Iso(Month month) => $"{month.Year}-{month.Number:00}";

    private static BigInteger Sum(IEnumerable<TradeFact> facts, Func<TradeFact, BigInteger> value) => facts.Aggregate(BigInteger.Zero, (sum, fact) => sum + value(fact));

    private static BigInteger Cif(TradeFact fact) => fact.FobCents + (fact.FreightCents ?? 0) + (fact.InsuranceCents ?? 0);
}
