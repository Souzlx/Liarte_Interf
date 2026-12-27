using System.Numerics;
using static LIARTE.Modules.Inventory.Domain.InventoryAnalyzer;

namespace LIARTE.Modules.Inventory.Domain;

/// <summary>
/// Fechamentos e vendas mês a mês, no recorte escolhido. Um mês ou uma posição sem registro é desconhecido, não zero.
/// Os filtros de situação escolhem posições pela situação atual, não pela que elas tinham em cada mês.
/// </summary>
public sealed class StockHistory
{
    private readonly Dictionary<Month, MonthFacts> _months = [];
    private readonly Dictionary<string, Product> _products;
    private readonly bool _byWarehouse;

    public StockHistory(InventoryData data, StockAnalysis analysis, MonthRange period, CancellationToken cancellationToken)
    {
        var selection = analysis.Selection;
        var scope = new Scope(selection, data.Products);
        _products = data.Products.ToDictionary(product => product.Code, StringComparer.Ordinal);
        _byWarehouse = selection.Warehouses.Count > 0;
        Period = period;
        var positions = selection.HasSituation ? analysis.Rows.Select(row => Position.Of(row.Balance)).ToHashSet() : null;
        var sellers = selection.HasSituation ? analysis.Rows.Select(row => DemandKey.Of(row.Balance)).ToHashSet() : null;
        var units = data.Balances.Where(balance => scope.Contains(balance.Product, balance.Branch, balance.Warehouse, balance.Unit) && positions?.Contains(Position.Of(balance)) != false)
            .Select(balance => balance.Unit).Concat(selection.Units).ToHashSet(StringComparer.Ordinal);
        var first = data.Sales.Count == 0 ? (DateOnly?)null : data.Sales.Min(sale => sale.Day);
        foreach (var month in period.Months)
        {
            var observed = !_byWarehouse && first is { } begin && First(month) <= data.AsOf && Last(month) >= begin;
            _months[month] = new MonthFacts(observed, observed && (First(month) < first || Last(month) > data.AsOf), Last(month) > data.AsOf);
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var closing in data.Closings)
        {
            var position = new Position(closing.Product, closing.Branch, closing.Warehouse, closing.Unit);
            if (!scope.Contains(closing.Product, closing.Branch, closing.Warehouse, closing.Unit) || positions?.Contains(position) == false)
            {
                continue;
            }

            units.Add(closing.Unit);
            if (_months.TryGetValue(closing.Month, out var month))
            {
                month.Closings.Add(position, closing);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var sale in _byWarehouse ? [] : data.Sales)
        {
            var key = new DemandKey(sale.Product, sale.Branch, sale.Unit);
            if (!scope.ContainsSale(sale.Product, sale.Branch, sale.Unit) || sellers?.Contains(key) == false)
            {
                continue;
            }

            units.Add(sale.Unit);
            if (_months.TryGetValue(new Month(sale.Day.Year, sale.Day.Month), out var month) && month.SalesObserved)
            {
                month.Sales[key] = month.Sales.GetValueOrDefault(key) + sale.Quantity;
            }
        }

        Units = [.. units.Order(StringComparer.Ordinal)];
    }

    public MonthRange Period { get; }
    public IReadOnlyList<string> Units { get; }

    /// <summary>Último mês completo com fechamento, ou o último com vendas completas; nulo sem nenhum.</summary>
    public Month? LatestComplete => Period.Months.Reverse().Cast<Month?>().FirstOrDefault(month => _months[month!.Value].HasStock && !_months[month.Value].StockPartial)
        ?? Period.Months.Reverse().Cast<Month?>().FirstOrDefault(month => _months[month!.Value] is { SalesObserved: true, SalesPartial: false });

    /// <summary>Compara dois meses quaisquer. Registros presentes em só um deles não provam entrada nem saída física.</summary>
    public Comparison Compare(Month start, Month end, Measure measure)
    {
        var (before, after) = (Facts(start), Facts(end));
        var sales = measure.Kind == MeasureKind.Sales;
        var (first, second) = (Values(before, measure), Values(after, measure));
        var issue = Issue(start, before, end, after, sales);
        if (issue is null && (first is null || second is null))
        {
            issue = new HistoryIssue(HistoryGap.Missing, [.. new[] { (start, first), (end, second) }.Where(item => item.Item2 is null).Select(item => item.Item1).Distinct()]);
        }

        var result = new ComparisonBuilder(sales);
        if (issue is null)
        {
            foreach (var (key, value) in first!)
            {
                result.Add(key, value, second!.TryGetValue(key, out var other) ? other : null);
            }

            foreach (var (key, value) in second!)
            {
                if (!first.ContainsKey(key))
                {
                    result.Add(key, null, value);
                }
            }
        }

        var totals = (Before: Total(before, first), After: Total(after, second));
        return new Comparison(
            start, end, measure, totals.Before, totals.After, issue, result.Matched, result.Added, result.Missing,
            result.Rows(key => _products[key].Name, byProduct: true), result.Rows(key => key, byProduct: false));

        BigInteger? Total(MonthFacts facts, Dictionary<Position, BigInteger>? values) =>
            values is null || (sales ? !facts.SalesObserved : !facts.HasStock) ? null : values.Values.Aggregate(BigInteger.Zero, (sum, value) => sum + value);
    }

    /// <summary>
    /// Duas janelas seguidas com o mesmo número de meses. Um mês final incompleto fica fora; um mês ausente é uma lacuna
    /// e não autoriza procurar uma janela mais conveniente.
    /// </summary>
    public PerformanceReport Performance(Month end, int window, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(PerformanceReport.Windows.Contains(window), false);
        if (_months.TryGetValue(end, out var final) && (final.SalesPartial || (final.HasStock && final.StockPartial)))
        {
            end = end.Add(-1);
        }

        var target = new MonthRange(end.Add(1 - window), end);
        var previous = new MonthRange(end.Add(1 - (2 * window)), end.Add(-window));
        var (previousIssue, targetIssue) = (SalesIssue(previous), SalesIssue(target));
        var rows = new Dictionary<(string Product, string Unit), PerformanceBuilder>();
        PerformanceBuilder Row(string product, string unit) => rows.TryGetValue((product, unit), out var row) ? row : rows[(product, unit)] = new PerformanceBuilder();
        foreach (var (month, facts) in _months)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var position in facts.Closings.Keys)
            {
                Row(position.Product, position.Unit);
            }

            foreach (var group in facts.Sales.GroupBy(item => (item.Key.Product, item.Key.Unit)))
            {
                var row = Row(group.Key.Product, group.Key.Unit);
                var sold = group.Aggregate(BigInteger.Zero, (sum, item) => sum + item.Value);
                if (previous.Contains(month))
                {
                    row.Previous += sold;
                }
                else if (target.Contains(month))
                {
                    row.Sold += sold;
                    row.PositiveMonths += sold.Sign > 0 ? 1 : 0;
                    row.SaleBranches.UnionWith(group.Select(item => item.Key.Branch));
                }
            }
        }

        var (before, after) = (Known(previous.End), Known(target.End));
        foreach (var (position, closing) in after?.Closings ?? [])
        {
            var row = Row(position.Product, position.Unit);
            row.Stock = (row.Stock ?? 0) + closing.Quantity;
            row.Cost = (row.Cost ?? 0) + closing.Cost;
            row.HasNegative |= closing.Quantity < 0;
            row.StockBranches.Add(position.Branch);
            if (closing.Quantity > 0 && closing.Turnover is { Numerator.Sign: >= 0 } turnover)
            {
                row.Turnovers.Add(turnover);
            }

            if (before is not null)
            {
                row.Pair(closing, before.Closings.GetValueOrDefault(position));
            }
        }

        foreach (var (position, _) in before is not null && after is not null ? before.Closings.Where(item => !after.Closings.ContainsKey(item.Key)) : [])
        {
            Row(position.Product, position.Unit).AddMissing();
        }

        var days = Last(target.End).DayNumber - First(target.Start).DayNumber + 1;
        return new PerformanceReport(
            window, previous, target, targetIssue ?? previousIssue,
            [.. rows.OrderBy(item => item.Key.Product, StringComparer.Ordinal).ThenBy(item => item.Key.Unit, StringComparer.Ordinal)
                .Select(item => item.Value.Build(_products[item.Key.Product], item.Key.Unit, previousIssue is null, targetIssue is null, days))]);
    }

    /// <summary>Todos os meses de um produto em uma unidade.</summary>
    public IReadOnlyList<ProductMonth> Product(string code, string unit) => [.. _months.Select(item =>
    {
        var (month, facts) = (item.Key, item.Value);
        var closings = facts.Closings.Where(closing => closing.Key.Product == code && closing.Key.Unit == unit).Select(closing => closing.Value).ToArray();
        return new ProductMonth(
            month, facts.SalesObserved ? facts.Sales.Where(sale => sale.Key.Product == code && sale.Key.Unit == unit).Aggregate(BigInteger.Zero, (sum, sale) => sum + sale.Value) : null,
            closings.Length == 0 ? null : Sum(closings.Select(closing => closing.Quantity)), closings.Length == 0 ? null : Sum(closings.Select(closing => closing.Cost)),
            facts.SalesPartial, facts.HasStock && facts.StockPartial);
    })];

    private MonthFacts Facts(Month month) => _months.TryGetValue(month, out var facts) ? facts : throw new InventoryException("Escolha dois meses do período da base.");

    private MonthFacts? Known(Month month) => _months.TryGetValue(month, out var facts) && facts is { HasStock: true, StockPartial: false } ? facts : null;

    private HistoryIssue? SalesIssue(MonthRange months)
    {
        if (_byWarehouse)
        {
            return new HistoryIssue(HistoryGap.Warehouse, []);
        }

        foreach (var month in months.Months)
        {
            if (!_months.TryGetValue(month, out var facts) || !facts.SalesObserved)
            {
                return new HistoryIssue(HistoryGap.Missing, [month]);
            }

            if (facts.SalesPartial)
            {
                return new HistoryIssue(HistoryGap.Partial, [month]);
            }
        }

        return null;
    }

    private HistoryIssue? Issue(Month start, MonthFacts before, Month end, MonthFacts after, bool sales)
    {
        if (sales && _byWarehouse)
        {
            return new HistoryIssue(HistoryGap.Warehouse, []);
        }

        var ends = new[] { (Month: start, Facts: before), (Month: end, Facts: after) }.DistinctBy(item => item.Month).ToArray();
        Month[] missing = [.. ends.Where(item => sales ? !item.Facts.SalesObserved : !item.Facts.HasStock).Select(item => item.Month)];
        Month[] partial = [.. ends.Where(item => sales ? item.Facts.SalesPartial : item.Facts.StockPartial).Select(item => item.Month)];
        return missing.Length > 0 ? new HistoryIssue(HistoryGap.Missing, missing) : partial.Length > 0 ? new HistoryIssue(HistoryGap.Partial, partial) : null;
    }

    /// <summary>Nulo quando a unidade não tem fechamento no mês. As vendas não têm armazém; uma unidade sem venda em mês observado vale zero.</summary>
    private static Dictionary<Position, BigInteger>? Values(MonthFacts facts, Measure measure)
    {
        if (measure.Kind == MeasureKind.Sales)
        {
            return facts.SalesObserved ? facts.Sales.Where(item => item.Key.Unit == measure.Unit)
                .ToDictionary(item => new Position(item.Key.Product, item.Key.Branch, "", item.Key.Unit), item => item.Value) : null;
        }

        var values = facts.Closings.Where(item => measure.Kind == MeasureKind.Cost || item.Key.Unit == measure.Unit)
            .ToDictionary(item => item.Key, item => (BigInteger)(measure.Kind == MeasureKind.Cost ? item.Value.Cost : item.Value.Quantity));
        return values.Count == 0 ? null : values;
    }

    private sealed class MonthFacts(bool salesObserved, bool salesPartial, bool stockPartial)
    {
        public bool SalesObserved { get; } = salesObserved;
        public bool SalesPartial { get; } = salesPartial;
        public bool StockPartial { get; } = stockPartial;
        public Dictionary<Position, Closing> Closings { get; } = [];
        public Dictionary<DemandKey, BigInteger> Sales { get; } = [];
        public bool HasStock => Closings.Count > 0;
    }

    private sealed class ComparisonBuilder(bool absentIsZero)
    {
        private readonly Dictionary<string, Group> _products = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Group> _branches = new(StringComparer.Ordinal);

        public ComparisonPart Matched { get; private set; }
        public ComparisonPart Added { get; private set; }
        public ComparisonPart Missing { get; private set; }

        public void Add(Position key, BigInteger? before, BigInteger? after)
        {
            var change = (after ?? 0) - (before ?? 0);
            if (before is null)
            {
                Added = Added.Plus(change);
            }
            else if (after is null)
            {
                Missing = Missing.Plus(change);
            }
            else
            {
                Matched = Matched.Plus(change);
            }

            foreach (var (groups, name) in new[] { (_products, key.Product), (_branches, key.Branch) })
            {
                var group = groups.TryGetValue(name, out var known) ? known : groups[name] = new Group { Before = absentIsZero ? 0 : null, After = absentIsZero ? 0 : null };
                group.Before = before is { } first ? (group.Before ?? 0) + first : group.Before;
                group.After = after is { } second ? (group.After ?? 0) + second : group.After;
                group.Change += change;
            }
        }

        /// <summary>Maior variação primeiro, em qualquer sentido; empate pelo código.</summary>
        public ComparisonRow[] Rows(Func<string, string> name, bool byProduct) =>
            [.. (byProduct ? _products : _branches).OrderByDescending(item => BigInteger.Abs(item.Value.Change)).ThenBy(item => item.Key, StringComparer.Ordinal)
                .Select(item => new ComparisonRow(item.Key, name(item.Key), item.Value.Before, item.Value.After, item.Value.Change))];

        private sealed class Group
        {
            public BigInteger? Before { get; set; }
            public BigInteger? After { get; set; }
            public BigInteger Change { get; set; }
        }
    }

    private sealed class PerformanceBuilder
    {
        private BigInteger _matchedChange;
        private int _matched;
        private int _added;
        private int _missing;
        private bool _paired;

        public BigInteger Previous { get; set; }
        public BigInteger Sold { get; set; }
        public int PositiveMonths { get; set; }
        public BigInteger? Stock { get; set; }
        public BigInteger? Cost { get; set; }
        public bool HasNegative { get; set; }
        public List<ExactRatio> Turnovers { get; } = [];
        public HashSet<string> SaleBranches { get; } = new(StringComparer.Ordinal);
        public HashSet<string> StockBranches { get; } = new(StringComparer.Ordinal);

        public void Pair(Closing after, Closing? before)
        {
            _paired = true;
            if (before is null)
            {
                _added++;
                return;
            }

            _matched++;
            _matchedChange += (BigInteger)after.Quantity - before.Quantity;
        }

        public void AddMissing() => (_paired, _missing) = (true, _missing + 1);

        public ProductPerformance Build(Product product, string unit, bool hasPrevious, bool hasTarget, int days)
        {
            BigInteger? previous = hasPrevious ? Previous : null;
            BigInteger? sold = hasTarget ? Sold : null;

            // Saldo e venda precisam ser das mesmas filiais; um saldo negativo indica base a conferir.
            var coverage = Stock is { } stock && sold is { Sign: > 0 } && !HasNegative && StockBranches.SetEquals(SaleBranches) ? ExactRatio.Create(stock * days, Sold) : null;
            return new ProductPerformance(
                product, unit, previous, sold,
                previous is { Sign: > 0 } && sold is { Sign: >= 0 } ? ExactRatio.Create((Sold - Previous) * 100, Previous) : null,
                Trend(previous, sold), Stock, Cost, Median([.. Turnovers.Order()]), Turnovers.Count, coverage, hasTarget ? PositiveMonths : null,
                _paired ? new StockPairs(_matchedChange, _matched, _added, _missing) : null);
        }

        private static SalesTrend Trend(BigInteger? before, BigInteger? after) => (before, after) switch
        {
            (null, _) or (_, null) => SalesTrend.Unknown,
            ({ Sign: < 0 }, _) or (_, { Sign: < 0 }) => SalesTrend.Negative,
            (_, { IsZero: true }) => SalesTrend.NoSales,
            ({ IsZero: true }, _) => SalesTrend.Resumed,
            _ => after > before ? SalesTrend.Up : after < before ? SalesTrend.Down : SalesTrend.Stable,
        };
    }
}
