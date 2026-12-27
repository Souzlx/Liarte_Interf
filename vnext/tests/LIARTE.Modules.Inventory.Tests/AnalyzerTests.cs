using System.Numerics;
using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.Tests;

public sealed class AnalyzerTests
{
    [Fact]
    public void Cobertura_usa_so_os_dias_observados()
    {
        // Primeira venda em 21/09: dez dias observados até 30/09, e não o mês inteiro.
        var data = Bases.With("""[["P1","01","10","KG",10000000,1000]]""", sales: """[["P1","01","KG","2026-09-21",5000000,500]]""");
        Assert.Equal(ExactRatio.Create(20, 1), Assert.Single(Bases.Analyze(data).Rows).Coverage);
    }

    [Fact]
    public void Cobertura_soma_os_armazens_da_filial_e_fica_indisponivel_ao_filtrar_um()
    {
        var data = Bases.With("""[["P1","01","10","KG",10000000,1000],["P1","01","20","KG",30000000,1000]]""", sales: """[["P1","01","KG","2026-09-21",10000000,500]]""");
        Assert.All(Bases.Analyze(data).Rows, row => Assert.Equal(ExactRatio.Create(40, 1), row.Coverage));
        var filtered = Bases.Analyze(data, change: selection => selection with { Warehouses = ["10"] });
        Assert.Null(Assert.Single(filtered.Rows).Coverage);
        Assert.False(StockAlerts.Evaluate(filtered, AlertPolicy.Default).HasCoverage);
    }

    [Fact]
    public void Sem_vendas_nao_vira_cobertura_zero()
    {
        var analysis = Bases.Analyze(Bases.With("""[["P1","01","10","KG",10000000,1000]]"""));
        var row = Assert.Single(analysis.Rows);
        Assert.Null(row.Coverage);
        Assert.Null(row.MonthlyMean);
        Assert.Equal(SaleRecency.NoSale, row.Recency);
        Assert.All(analysis.Sales, month => Assert.Null(month.Quantity));
        Assert.Null(analysis.LatestClosing);
        Assert.Null(analysis.MedianTurnover);
    }

    [Fact]
    public void Quantidades_de_unidades_diferentes_nunca_se_somam()
    {
        var analysis = Bases.Analyze(Bases.With("""[["P1","01","10","KG",1000000,100],["P2","01","10","UN",2000000,100]]"""));
        Assert.Equal([("KG", new BigInteger(1_000_000)), ("UN", new BigInteger(2_000_000))], analysis.Quantities);
    }

    [Fact]
    public void Classe_de_quem_cruza_o_limite_e_a_anterior()
    {
        var data = Bases.With("""[["P1","01","10","KG",1000000,90],["P2","01","10","KG",1000000,10]]""");
        Assert.Equal([AbcClass.A, AbcClass.B], Bases.Analyze(data).Rows.Select(row => row.Class));
    }

    [Theory]
    [InlineData("""[["P1","01","10","KG","2026-07",1,100,null,null],["P1","01","10","KG","2026-08",1,150,null,null]]""", 50)]
    [InlineData("""[["P1","01","10","KG","2026-06",1,100,null,null],["P1","01","10","KG","2026-08",1,150,null,null]]""", null)]
    [InlineData("""[["P1","01","10","KG","2026-07",1,-100,null,null],["P1","01","10","KG","2026-08",1,150,null,null]]""", null)]
    public void Variacao_exige_o_mes_imediatamente_anterior_e_base_positiva(string closings, int? change)
    {
        var analysis = Bases.Analyze(Bases.With("""[["P1","01","10","KG",1,1]]""", closings));
        Assert.Equal(change is { } value ? ExactRatio.Create(value, 1) : null, analysis.LatestClosing!.Change);
    }

    [Fact]
    public void Mes_em_andamento_nao_define_variacao()
    {
        var data = Bases.With(
            """[["P1","01","10","KG",1,1]]""", """[["P1","01","10","KG","2026-08",1,100,null,null],["P1","01","10","KG","2026-09",1,150,null,null]]""", asOf: "2026-09-10");
        var latest = Bases.Analyze(data).LatestClosing!;
        Assert.True(latest.Month.IsPartial);
        Assert.Null(latest.Change);
    }

    [Fact]
    public void Filtros_da_mesma_lista_sao_alternativas()
    {
        var data = Bases.With("""[["P1","01","10","KG",1000000,100],["P1","02","10","KG",0,0],["P2","03","10","KG",-1000000,0]]""");
        Assert.Equal(2, Bases.Analyze(data, change: selection => selection with { Branches = ["01", "02"] }).Rows.Count);
        Assert.Equal(2, Bases.Analyze(data, change: selection => selection with { Signs = [BalanceSign.Zero, BalanceSign.Negative] }).Rows.Count);
    }

    [Fact]
    public void Limites_de_alerta_sao_estritos()
    {
        // Última venda há exatamente 90 dias.
        var data = Bases.With("""[["P1","01","10","KG",1000000,100]]""", sales: """[["P1","01","KG","2026-07-02",1000000,1]]""");
        var analysis = Bases.Analyze(data);
        Assert.Equal(90, Assert.Single(analysis.Rows).DaysSinceSale);
        Assert.Empty(StockAlerts.Evaluate(analysis, new AlertPolicy(90, 30)).Stale);
        Assert.Single(StockAlerts.Evaluate(analysis, new AlertPolicy(89, 30)).Stale);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AlertPolicy(0, 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AlertPolicy(90, 3651));
    }

    [Fact]
    public void Historico_de_menos_locais_que_o_saldo_e_sinalizado()
    {
        var closing = """[["P1","01","10","KG","2026-08",1,100,null,null]]""";
        Assert.False(Bases.Analyze(Bases.With("""[["P1","01","10","KG",1,1]]""", closing)).HasNarrowerHistory);
        Assert.True(Bases.Analyze(Bases.With("""[["P1","01","10","KG",1,1],["P1","02","10","KG",1,1]]""", closing)).HasNarrowerHistory);
    }

    [Fact]
    public void Somas_nao_estouram_64_bits()
    {
        var data = Bases.With($"""[["P1","01","10","KG",1,{long.MaxValue}],["P2","01","10","KG",1,{long.MaxValue}]]""");
        Assert.Equal(new BigInteger(long.MaxValue) * 2, Bases.Analyze(data).TotalCost);
    }

    [Fact]
    public void Periodo_depois_da_base_e_recusado() =>
        Assert.Throws<InventoryException>(() => Bases.Analyze(Bases.With("""[["P1","01","10","KG",1,1]]"""), "2026-10", "2026-11"));

    [Theory]
    [InlineData("0", "0")]
    [InlineData("15", "3")]
    [InlineData("16", "4")]
    [InlineData("99999999999999999999999999999999999999999999999999", "9999999999999999999999999")]
    public void Raiz_inteira_arredonda_para_baixo(string value, string root) =>
        Assert.Equal(BigInteger.Parse(root, System.Globalization.CultureInfo.InvariantCulture), Demand.SquareRoot(BigInteger.Parse(value, System.Globalization.CultureInfo.InvariantCulture)));
}
