using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.Tests;

public sealed class HistoryTests
{
    private const string Balance = """[["P1","01","10","KG",10000000,1000]]""";
    private static readonly Measure Cost = new(MeasureKind.Cost);
    private static readonly Measure Sales = new(MeasureKind.Sales, "KG");

    [Fact]
    public void Comparacao_separa_o_que_mudou_do_que_so_existe_em_um_mes()
    {
        var history = Bases.History(Bases.With(Balance, """
            [["P1","01","10","KG","2026-07",1000000,100,null,null],["P2","01","10","KG","2026-07",1000000,40,null,null],
             ["P1","01","10","KG","2026-08",1000000,130,null,null],["P1","02","10","KG","2026-08",1000000,7,null,null]]
            """));
        var result = history.Compare(Month.Parse("2026-07"), Month.Parse("2026-08"), Cost);
        Assert.Equal((140, 137, -3), ((int)result.Before!, (int)result.After!, (int)result.Change!));
        Assert.Equal((new ComparisonPart(30, 1), new ComparisonPart(7, 1), new ComparisonPart(-40, 1)), (result.Matched, result.Added, result.Missing));
        Assert.Equal(result.Change, result.Matched.Change + result.Added.Change + result.Missing.Change);

        // Sem fechamento em agosto, o valor é desconhecido; ele não aparece como zero.
        var absent = result.Products.Single(row => row.Key == "P2");
        Assert.Equal((40, null), ((int?)absent.Before, absent.After));
        Assert.Equal(-result.Change, history.Compare(Month.Parse("2026-08"), Month.Parse("2026-07"), Cost).Change);
    }

    [Theory]
    [InlineData("2026-09-30", "2026-08", "2026-09", HistoryGap.Missing, "2026-09")]
    [InlineData("2026-08-15", "2026-07", "2026-08", HistoryGap.Partial, "2026-08")]
    public void Mes_sem_fechamento_ou_em_andamento_nao_se_compara(string asOf, string start, string end, HistoryGap gap, string month)
    {
        var history = Bases.History(Bases.With(Balance, """[["P1","01","10","KG","2026-07",1,1,null,null],["P1","01","10","KG","2026-08",1,1,null,null]]""", asOf: asOf));
        var result = history.Compare(Month.Parse(start), Month.Parse(end), Cost);
        Assert.Equal(gap, result.Issue!.Gap);
        Assert.Equal([Month.Parse(month)], result.Issue.Months);
        Assert.Null(result.Change);
        Assert.Empty(result.Products);
    }

    [Fact]
    public void Janela_ignora_o_mes_incompleto_e_nao_pula_lacunas()
    {
        var sales = """[["P1","01","KG","2026-05-01",2000000,1],["P1","01","KG","2026-06-10",3000000,1],["P1","01","KG","2026-07-10",6000000,1],["P1","01","KG","2026-08-02",9000000,1]]""";
        var report = Bases.History(Bases.With(Balance, """[["P1","01","10","KG","2026-07",31000000,500,1.5,null]]""", sales, "2026-08-15")).Performance(Month.Parse("2026-08"), 1, CancellationToken.None);
        Assert.Equal(("2026-07", "2026-06"), (report.Target.End.ToString(), report.Previous.End.ToString()));
        var row = report.Rows.Single(item => item.Product.Code == "P1");
        Assert.Equal((6_000_000, 3_000_000), ((int)row.Sold!, (int)row.Previous!));
        Assert.Equal((ExactRatio.Create(100, 1), SalesTrend.Up), (row.Percentage, row.Trend));
        Assert.Equal(ExactRatio.Create(31 * 31, 6), row.Coverage); // 31 kg em um mês de 31 dias com 6 kg vendidos

        // Três meses pediriam fevereiro, anterior à primeira venda da base.
        Assert.Equal(HistoryGap.Missing, Bases.History(Bases.With(Balance, "[]", sales, "2026-08-15")).Performance(Month.Parse("2026-08"), 3, CancellationToken.None).Issue!.Gap);
    }

    [Theory]
    [InlineData(0, 5, SalesTrend.Resumed)]
    [InlineData(5, 0, SalesTrend.NoSales)]
    [InlineData(5, 5, SalesTrend.Stable)]
    [InlineData(5, 4, SalesTrend.Down)]
    [InlineData(5, -1, SalesTrend.Negative)]
    public void Tendencia_distingue_retorno_parada_e_devolucao(int before, int after, SalesTrend expected)
    {
        var data = Bases.With(Balance, sales: $$"""[["P2","01","KG","2026-07-01",1,1],["P1","01","KG","2026-08-10",{{before}},1],["P1","01","KG","2026-09-10",{{after}},1]]""");
        var row = Bases.History(data).Performance(Month.Parse("2026-09"), 1, CancellationToken.None).Rows.Single(item => item.Product.Code == "P1");
        Assert.Equal(expected, row.Trend);
        Assert.Equal(before > 0 && after >= 0, row.Percentage is not null);
    }

    [Fact]
    public void Cobertura_exige_as_mesmas_filiais_e_nenhum_saldo_negativo()
    {
        const string SalesOfBoth = """[["P1","01","KG","2026-08-01",1,1],["P1","01","KG","2026-09-10",5000000,1]]""";
        Assert.NotNull(Coverage("""[["P1","01","10","KG","2026-09",1000000,1,null,null]]"""));
        Assert.Null(Coverage("""[["P1","01","10","KG","2026-09",1000000,1,null,null],["P1","02","10","KG","2026-09",1000000,1,null,null]]"""));
        Assert.Null(Coverage("""[["P1","01","10","KG","2026-09",9000000,1,null,null],["P1","01","20","KG","2026-09",-1,0,null,null]]"""));

        static ExactRatio? Coverage(string closings) =>
            Bases.History(Bases.With(Balance, closings, SalesOfBoth)).Performance(Month.Parse("2026-09"), 1, CancellationToken.None).Rows.Single(row => row.Product.Code == "P1").Coverage;
    }

    [Fact]
    public void Vendas_ficam_indisponiveis_com_filtro_de_armazem()
    {
        var history = Bases.History(Bases.With(Balance, sales: """[["P1","01","KG","2026-07-01",1,1],["P1","01","KG","2026-09-01",1,1]]"""), selection => selection with { Warehouses = ["10"] });
        Assert.Equal(HistoryGap.Warehouse, history.Compare(Month.Parse("2026-08"), Month.Parse("2026-09"), Sales).Issue!.Gap);
        Assert.Equal(HistoryGap.Warehouse, history.Performance(Month.Parse("2026-09"), 1, CancellationToken.None).Issue!.Gap);
        Assert.All(history.Product("P1", "KG"), month => Assert.Null(month.Sales));
    }
}
