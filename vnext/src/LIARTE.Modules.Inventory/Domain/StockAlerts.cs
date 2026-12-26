using System.Numerics;

namespace LIARTE.Modules.Inventory.Domain;

/// <summary>Um produto em uma filial e unidade. Vários armazéns contam uma vez.</summary>
/// <param name="Product">Cadastro.</param>
/// <param name="Branch">Filial.</param>
/// <param name="Unit">Unidade.</param>
/// <param name="Quantity">Saldo das posições do recorte.</param>
/// <param name="Cost">Parte positiva do custo agrupado.</param>
/// <param name="LastSale">Última saída positiva.</param>
/// <param name="DaysSinceSale">Dias até a data da base.</param>
/// <param name="Coverage">Dias de cobertura; nula quando não pode ser calculada.</param>
public sealed record StockAlert(Product Product, string Branch, string Unit, BigInteger Quantity, BigInteger Cost, DateOnly? LastSale, int? DaysSinceSale, ExactRatio? Coverage);

/// <param name="Policy">Limites usados.</param>
/// <param name="Stale">Última venda há mais dias que o limite.</param>
/// <param name="LowCoverage">Cobertura conhecida abaixo do limite.</param>
/// <param name="NoSale">Saldo positivo sem venda registrada; o prazo é desconhecido.</param>
/// <param name="HasCoverage">Falso com filtro de armazém ou quando nenhum grupo tem cobertura calculável.</param>
public sealed record StockAlerts(AlertPolicy Policy, IReadOnlyList<StockAlert> Stale, IReadOnlyList<StockAlert> LowCoverage, IReadOnlyList<StockAlert> NoSale, bool HasCoverage)
{
    public static StockAlerts Evaluate(StockAnalysis analysis, AlertPolicy policy)
    {
        var groups = analysis.Rows.GroupBy(row => InventoryAnalyzer.DemandKey.Of(row.Balance)).Select(group =>
        {
            var row = group.First();
            var quantity = InventoryAnalyzer.Sum(group.Select(item => item.Balance.Quantity));
            return new StockAlert(
                row.Product, group.Key.Branch, group.Key.Unit, quantity, BigInteger.Max(0, InventoryAnalyzer.Sum(group.Select(item => item.Balance.Cost))),
                row.LastSale, row.DaysSinceSale, quantity.Sign < 0 ? null : row.Coverage);
        }).ToArray();
        ExactRatio limit = new BigInteger(policy.CoverageDays);
        return new StockAlerts(
            policy,
            [.. Order(groups.Where(item => item.Quantity.Sign > 0 && item.DaysSinceSale > policy.StaleDays).OrderByDescending(item => item.DaysSinceSale))],
            [.. Order(groups.Where(item => item.Coverage is { } coverage && coverage.CompareTo(limit) < 0).OrderBy(item => item.Coverage))],
            [.. Order(groups.Where(item => item.Quantity.Sign > 0 && item.LastSale is null).OrderBy(_ => 0))],
            groups.Any(item => item.Coverage is not null));
    }

    private static IEnumerable<StockAlert> Order(IOrderedEnumerable<StockAlert> items) => items.ThenByDescending(item => item.Cost)
        .ThenBy(item => item.Product.Code, StringComparer.Ordinal).ThenBy(item => item.Branch, StringComparer.Ordinal).ThenBy(item => item.Unit, StringComparer.Ordinal);
}
