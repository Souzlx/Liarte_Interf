using System.Numerics;
using static LIARTE.Modules.Inventory.Domain.InventoryAnalyzer;

namespace LIARTE.Modules.Inventory.Domain;

/// <summary>Vendas por produto, filial e unidade. Antes da primeira venda da base não há observação, e isso não é venda zero.</summary>
internal sealed class Demand
{
    /// <summary>Casas usadas na raiz do desvio padrão, além dos milionésimos da quantidade.</summary>
    private static readonly BigInteger RootScale = BigInteger.Pow(10, 12);

    private readonly Dictionary<DemandKey, Dictionary<Month, BigInteger>> _months = [];
    private readonly Dictionary<DemandKey, Statistics> _statistics = [];
    private readonly HashSet<Month> _fullMonths;
    private readonly MonthRange _period;
    private readonly DateOnly? _firstSale;
    private readonly DateOnly _end;
    private readonly DateOnly _asOf;

    public Demand(InventoryData data, Scope scope, MonthRange period, DateOnly start, DateOnly end, CancellationToken cancellationToken)
    {
        (_period, _end, _asOf) = (period, end, data.AsOf);
        _firstSale = data.Sales.Count == 0 ? null : data.Sales.Min(sale => sale.Day);
        var observed = _firstSale is { } first ? (first > start ? first : start) : (DateOnly?)null;
        ObservedDays = observed is { } from ? Math.Max(0, end.DayNumber - from.DayNumber + 1) : 0;
        _fullMonths = [.. period.Months.Where(month => _firstSale is { } sale && First(month) >= sale && Last(month) <= end)];
        var count = 0;
        foreach (var sale in data.Sales)
        {
            if (count++ % 4096 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (!scope.Contains(sale.Product) || sale.Day > data.AsOf)
            {
                continue;
            }

            var key = new DemandKey(sale.Product, sale.Branch, sale.Unit);
            if (sale.IsPositive && (!LastSales.TryGetValue(key, out var last) || sale.Day > last))
            {
                LastSales[key] = sale.Day;
            }

            if (sale.Day >= observed && sale.Day <= end)
            {
                Sold[key] = Sold.GetValueOrDefault(key) + sale.Quantity;
                if (!_months.TryGetValue(key, out var months))
                {
                    _months[key] = months = [];
                }

                var month = new Month(sale.Day.Year, sale.Day.Month);
                months[month] = months.GetValueOrDefault(month) + sale.Quantity;
            }
        }
    }

    public Dictionary<DemandKey, BigInteger> Sold { get; } = [];
    public Dictionary<DemandKey, DateOnly> LastSales { get; } = [];
    public int ObservedDays { get; }

    /// <summary>Só meses completos. Um mês observado sem venda vale zero.</summary>
    public Statistics StatisticsOf(DemandKey key)
    {
        if (_statistics.TryGetValue(key, out var known))
        {
            return known;
        }

        var quantities = _months.TryGetValue(key, out var months) ? months.Where(item => _fullMonths.Contains(item.Key)).Select(item => item.Value).ToArray() : [];
        BigInteger count = _fullMonths.Count;
        var total = quantities.Aggregate(BigInteger.Zero, (sum, value) => sum + value);
        var mean = ExactRatio.Create(total, count);
        ExactRatio? deviation = null;
        ExactRatio? variation = null;
        if (count >= 3)
        {
            var squares = quantities.Aggregate(BigInteger.Zero, (sum, value) => sum + (value * value));
            var root = SquareRoot(((count * squares) - (total * total)) * RootScale * RootScale / (count * (count - 1)));
            deviation = ExactRatio.Create(root, RootScale);
            if (total.Sign > 0 && quantities.All(value => value.Sign >= 0))
            {
                variation = ExactRatio.Create(root * count, RootScale * total);
            }
        }

        return _statistics[key] = new Statistics(mean, deviation, variation);
    }

    public SalesMonth[] Monthly(IReadOnlyList<StockRow> rows, string[] units)
    {
        var totals = new Dictionary<(Month, string), BigInteger>();
        foreach (var key in rows.Select(row => DemandKey.Of(row.Balance)).Distinct())
        {
            if (_months.TryGetValue(key, out var months))
            {
                foreach (var (month, quantity) in months)
                {
                    totals[(month, key.Unit)] = totals.GetValueOrDefault((month, key.Unit)) + quantity;
                }
            }
        }

        return [.. _period.Months.SelectMany(month => units.Select(unit => new SalesMonth(
            month, unit,
            _firstSale is { } first && Last(month) >= first && First(month) <= _end ? totals.GetValueOrDefault((month, unit)) : null,
            _firstSale is { } start && (First(month) < start || Last(month) > _asOf))))];
    }

    /// <summary>Raiz inteira, arredondada para baixo.</summary>
    internal static BigInteger SquareRoot(BigInteger value)
    {
        if (value.Sign <= 0)
        {
            return BigInteger.Zero;
        }

        var root = BigInteger.One << (int)((value.GetBitLength() + 1) / 2);
        while (true)
        {
            var next = (root + (value / root)) >> 1;
            if (next >= root)
            {
                return root;
            }

            root = next;
        }
    }

    /// <summary>Média, desvio padrão e coeficiente de variação da venda mensal. Nulo quando os meses completos não bastam para a conta.</summary>
    internal readonly record struct Statistics(ExactRatio? Mean, ExactRatio? Deviation, ExactRatio? Variation);
}
