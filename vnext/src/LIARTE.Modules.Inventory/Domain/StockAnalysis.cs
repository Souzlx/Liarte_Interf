using System.Numerics;

namespace LIARTE.Modules.Inventory.Domain;

/// <summary>Uma posição atual e seus indicadores. Vendas, média e cobertura pertencem ao produto na filial, não ao armazém.</summary>
/// <param name="Balance">Saldo atual.</param>
/// <param name="Product">Cadastro.</param>
/// <param name="Class">Classe do capital no recorte.</param>
/// <param name="Recency">Tempo desde a última venda.</param>
/// <param name="LastSale">Última saída positiva até a data da base.</param>
/// <param name="DaysSinceSale">Dias até a data da base.</param>
/// <param name="Sold">Quantidade líquida vendida no período observado.</param>
/// <param name="Coverage">Saldo da filial dividido pela venda média diária, em dias.</param>
/// <param name="Turnover">Giro mensal informado pela fonte no último fechamento.</param>
/// <param name="SourceDays">Dias de estoque informados pela fonte no último fechamento.</param>
/// <param name="MonthlyMean">Venda média dos meses completos, em milionésimos.</param>
/// <param name="MonthlyDeviation">Desvio padrão amostral, em milionésimos; exige três meses completos.</param>
/// <param name="Variation">Desvio dividido pela média.</param>
public sealed record StockRow(
    Balance Balance, Product Product, AbcClass Class, SaleRecency Recency, DateOnly? LastSale, int? DaysSinceSale, BigInteger Sold,
    ExactRatio? Coverage, ExactRatio? Turnover, ExactRatio? SourceDays, ExactRatio? MonthlyMean, ExactRatio? MonthlyDeviation, ExactRatio? Variation);

/// <param name="Month">Mês.</param>
/// <param name="Cost">Custo dos fechamentos, em centavos; nulo sem fechamento.</param>
/// <param name="IsPartial">O mês ainda não tinha terminado na data da base.</param>
/// <param name="Average">Média de três meses seguidos com fechamento.</param>
public sealed record ClosingMonth(Month Month, BigInteger? Cost, bool IsPartial, ExactRatio? Average);

/// <summary>Vendas de um mês em uma unidade; quantidade nula fora do período observado.</summary>
public sealed record SalesMonth(Month Month, string Unit, BigInteger? Quantity, bool IsPartial);

/// <summary>Capital parado em um produto, com a participação acumulada que define a classe ABC.</summary>
public sealed record ProductCapital(Product Product, BigInteger Cost, ExactRatio Share, ExactRatio Cumulative, AbcClass Class);

/// <param name="Month">Último mês com fechamento.</param>
/// <param name="Change">Variação percentual sobre o mês imediatamente anterior; nula com lacuna, mês parcial ou base não positiva.</param>
public sealed record ClosingSummary(ClosingMonth Month, ExactRatio? Change);

/// <summary>Resultado completo de um recorte. A tela, os alertas e o Excel usam este mesmo objeto.</summary>
public sealed record StockAnalysis(
    StockSelection Selection, IReadOnlyList<StockRow> Rows, BigInteger TotalCost, int ProductsInStock,
    IReadOnlyList<(string Unit, BigInteger Quantity)> Quantities, ExactRatio? MedianTurnover, int TurnoverPositions, Month? TurnoverMonth, BigInteger StaleCost,
    IReadOnlyList<ClosingMonth> Closings, ClosingSummary? LatestClosing, IReadOnlyList<Place> ClosingScope,
    IReadOnlyList<SalesMonth> Sales, IReadOnlyList<ProductCapital> Ranking, IReadOnlyList<(SaleRecency Recency, BigInteger Cost)> Recency)
{
    /// <summary>Os fechamentos do recorte não cobrem todos os locais que têm saldo hoje; as duas séries não são comparáveis.</summary>
    public bool HasNarrowerHistory => ClosingScope.Count > 0
        && Rows.Select(row => (row.Balance.Branch, row.Balance.Warehouse)).Distinct().Any(place => !ClosingScope.Contains(new Place(place.Branch, place.Warehouse)));
}
