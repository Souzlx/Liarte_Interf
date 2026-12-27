using System.Numerics;

namespace LIARTE.Modules.Inventory.Domain;

/// <summary>Regras do Estoque sobre uma base em memória. Os mesmos dados e o mesmo recorte sempre dão o mesmo resultado.</summary>
public static class InventoryAnalyzer
{
    private const int RankingSize = 12;

    public static StockAnalysis Analyze(InventoryData data, StockSelection selection, CancellationToken cancellationToken)
    {
        var period = selection.Period;
        var periodStart = First(period.Start);
        var periodEnd = Min(Last(period.End), data.AsOf);
        if (periodStart > periodEnd)
        {
            throw new InventoryException("O período começa depois da data da base.");
        }

        var products = data.Products.ToDictionary(product => product.Code, StringComparer.Ordinal);
        var scope = new Scope(selection, data.Products);
        var balances = data.Balances.Where(balance => scope.Contains(balance.Product, balance.Branch, balance.Warehouse, balance.Unit)).ToArray();
        cancellationToken.ThrowIfCancellationRequested();

        var demand = new Demand(data, scope, period, periodStart, periodEnd, cancellationToken);
        var classes = Classify(balances);
        var closingMonth = data.Closings.Count == 0 ? (Month?)null : data.Closings.Max(closing => closing.Month);
        var latest = data.Closings.Where(closing => closing.Month == closingMonth)
            .ToDictionary(closing => new Position(closing.Product, closing.Branch, closing.Warehouse, closing.Unit));
        var branchStock = balances.GroupBy(DemandKey.Of).ToDictionary(group => group.Key, group => Sum(group.Select(balance => balance.Quantity)));
        cancellationToken.ThrowIfCancellationRequested();

        var rows = new List<StockRow>();
        foreach (var balance in balances)
        {
            var key = DemandKey.Of(balance);
            DateOnly? lastSale = demand.LastSales.TryGetValue(key, out var day) ? day : null;
            int? elapsed = lastSale is { } last ? data.AsOf.DayNumber - last.DayNumber : null;
            var recency = elapsed switch { null => SaleRecency.NoSale, <= 30 => SaleRecency.Within30Days, <= 90 => SaleRecency.Within90Days, _ => SaleRecency.Over90Days };
            var abc = classes.GetValueOrDefault(balance.Product, AbcClass.None);
            var sign = balance.Quantity > 0 ? BalanceSign.Positive : balance.Quantity == 0 ? BalanceSign.Zero : BalanceSign.Negative;
            if (!Allows(selection.Classes, abc) || !Allows(selection.Recencies, recency) || !Allows(selection.Signs, sign))
            {
                continue;
            }

            var statistics = demand.StatisticsOf(key);
            var sold = demand.Sold.GetValueOrDefault(key);
            var stock = branchStock[key];

            // As vendas não têm armazém: com esse filtro, o saldo e a demanda seriam de universos diferentes.
            var coverage = selection.Warehouses.Count == 0 && stock.Sign >= 0 && sold.Sign > 0 && demand.ObservedDays > 0
                ? ExactRatio.Create(stock * demand.ObservedDays, sold) : null;
            var closing = latest.GetValueOrDefault(Position.Of(balance));
            rows.Add(new StockRow(
                balance, products[balance.Product], abc, recency, lastSale, elapsed, sold, coverage, closing?.Turnover, closing?.Days,
                statistics.Mean, statistics.Deviation, statistics.Variation));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var positions = selection.HasSituation ? rows.Select(row => Position.Of(row.Balance)).ToHashSet() : null;
        var history = data.Closings.Where(closing => period.Contains(closing.Month)
            && scope.Contains(closing.Product, closing.Branch, closing.Warehouse, closing.Unit)
            && positions?.Contains(new Position(closing.Product, closing.Branch, closing.Warehouse, closing.Unit)) != false).ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        var closings = MonthlyClosings(history, period, data.AsOf);
        var quantities = rows.GroupBy(row => row.Balance.Unit, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => (group.Key, Sum(group.Select(row => row.Balance.Quantity)))).ToArray();
        var turnovers = rows.Where(row => row.Turnover is { Numerator.Sign: >= 0 } && row.Balance.Quantity > 0).Select(row => row.Turnover!.Value).Order().ToArray();
        return new StockAnalysis(
            selection, rows, Sum(rows.Select(row => row.Balance.Cost)),
            rows.GroupBy(row => (row.Balance.Product, row.Balance.Unit)).Where(group => Sum(group.Select(row => row.Balance.Quantity)).Sign > 0).Select(group => group.Key.Product).Distinct(StringComparer.Ordinal).Count(),
            quantities, Median(turnovers), turnovers.Length, closingMonth,
            Sum(rows.Where(row => row.Recency is SaleRecency.Over90Days or SaleRecency.NoSale).Select(row => Math.Max(0, row.Balance.Cost))),
            closings, Summarize(closings),
            [.. history.Select(closing => new Place(closing.Branch, closing.Warehouse)).Distinct().OrderBy(place => place.Code, StringComparer.Ordinal).ThenBy(place => place.Name, StringComparer.Ordinal)],
            demand.Monthly(rows, [.. quantities.Select(item => item.Key)]), Rank(rows, classes),
            [.. Enum.GetValues<SaleRecency>().Select(recency => (recency, Sum(rows.Where(row => row.Recency == recency).Select(row => Math.Max(0, row.Balance.Cost)))))]);
    }

    /// <summary>Capital positivo por produto. Quem cruza o limite de 80% ou 95% fica na classe anterior.</summary>
    private static Dictionary<string, AbcClass> Classify(IEnumerable<Balance> balances)
    {
        var positive = Capital(balances);
        var total = Sum(positive.Select(item => item.Cost));
        var result = new Dictionary<string, AbcClass>(StringComparer.Ordinal);
        var cumulative = BigInteger.Zero;
        foreach (var (product, cost) in positive)
        {
            result[product] = cumulative * 100 < total * 80 ? AbcClass.A : cumulative * 100 < total * 95 ? AbcClass.B : AbcClass.C;
            cumulative += cost;
        }

        return result;
    }

    private static (string Product, BigInteger Cost)[] Capital(IEnumerable<Balance> balances) =>
        [.. balances.GroupBy(balance => balance.Product, StringComparer.Ordinal).Select(group => (Product: group.Key, Cost: Sum(group.Select(balance => balance.Cost))))
            .Where(item => item.Cost.Sign > 0).OrderByDescending(item => item.Cost).ThenBy(item => item.Product, StringComparer.Ordinal)];

    private static ProductCapital[] Rank(IReadOnlyList<StockRow> rows, Dictionary<string, AbcClass> classes)
    {
        var products = rows.Select(row => row.Product).DistinctBy(product => product.Code).ToDictionary(product => product.Code, StringComparer.Ordinal);
        var capital = Capital(rows.Select(row => row.Balance));
        var total = Sum(capital.Select(item => item.Cost));
        var cumulative = BigInteger.Zero;
        return [.. capital.Take(RankingSize).Select(item =>
        {
            cumulative += item.Cost;
            return new ProductCapital(products[item.Product], item.Cost, ExactRatio.Create(item.Cost * 100, total)!.Value, ExactRatio.Create(cumulative * 100, total)!.Value,
                classes.GetValueOrDefault(item.Product, AbcClass.None));
        })];
    }

    private static ClosingMonth[] MonthlyClosings(Closing[] history, MonthRange period, DateOnly asOf)
    {
        var costs = history.GroupBy(closing => closing.Month).ToDictionary(group => group.Key, group => Sum(group.Select(closing => closing.Cost)));
        BigInteger? Cost(Month month) => costs.TryGetValue(month, out var value) ? value : null;
        return [.. period.Months.Select(month =>
        {
            // Só meses do período participam da média, como na série desenhada.
            var average = month.Index - 2 >= period.Start.Index && Cost(month) is { } current && Cost(month.Add(-1)) is { } previous && Cost(month.Add(-2)) is { } earlier
                ? ExactRatio.Create(current + previous + earlier, 3) : null;
            return new ClosingMonth(month, Cost(month), Cost(month) is not null && Last(month) > asOf, average);
        })];
    }

    private static ClosingSummary? Summarize(ClosingMonth[] months)
    {
        var index = Array.FindLastIndex(months, month => month.Cost is not null);
        if (index < 0)
        {
            return null;
        }

        var previous = index > 0 ? months[index - 1] : null;
        var change = previous is { Cost: { Sign: > 0 } before, IsPartial: false } && !months[index].IsPartial
            ? ExactRatio.Create((months[index].Cost!.Value - before) * 100, before) : null;
        return new ClosingSummary(months[index], change);
    }

    internal static ExactRatio? Median(ExactRatio[] ordered)
    {
        if (ordered.Length == 0)
        {
            return null;
        }

        var middle = ordered.Length / 2;
        if (ordered.Length % 2 == 1)
        {
            return ordered[middle];
        }

        var (left, right) = (ordered[middle - 1], ordered[middle]);
        return ExactRatio.Create((left.Numerator * right.Denominator) + (right.Numerator * left.Denominator), 2 * left.Denominator * right.Denominator);
    }

    private static bool Allows<T>(IReadOnlyList<T> chosen, T value) => chosen.Count == 0 || chosen.Contains(value);

    internal static BigInteger Sum(IEnumerable<long> values) => values.Aggregate(BigInteger.Zero, (total, value) => total + value);

    private static BigInteger Sum(IEnumerable<BigInteger> values) => values.Aggregate(BigInteger.Zero, (total, value) => total + value);

    internal static DateOnly First(Month month) => new(month.Year, month.Number, 1);

    internal static DateOnly Last(Month month) => First(month).AddMonths(1).AddDays(-1);

    private static DateOnly Min(DateOnly left, DateOnly right) => left < right ? left : right;

    /// <summary>Identifica um saldo: produto, filial, armazém e unidade.</summary>
    internal readonly record struct Position(string Product, string Branch, string Warehouse, string Unit)
    {
        public static Position Of(Balance balance) => new(balance.Product, balance.Branch, balance.Warehouse, balance.Unit);
    }

    /// <summary>Identifica uma demanda: produto, filial e unidade. As vendas não informam o armazém.</summary>
    internal readonly record struct DemandKey(string Product, string Branch, string Unit)
    {
        public static DemandKey Of(Balance balance) => new(balance.Product, balance.Branch, balance.Unit);
    }

    /// <summary>Filtros de cadastro e local, preparados para testar cada linha da base.</summary>
    internal sealed class Scope
    {
        private readonly HashSet<string> _products;
        private readonly HashSet<string>? _branches;
        private readonly HashSet<string>? _warehouses;
        private readonly HashSet<string>? _units;

        public Scope(StockSelection selection, IReadOnlyList<Product> products)
        {
            var (codes, groups, kinds) = (Set(selection.Products), Set(selection.Groups), Set(selection.Kinds));
            _products = products.Where(product => codes?.Contains(product.Code) != false && groups?.Contains(product.Group) != false && kinds?.Contains(product.Kind) != false)
                .Select(product => product.Code).ToHashSet(StringComparer.Ordinal);
            (_branches, _warehouses, _units) = (Set(selection.Branches), Set(selection.Warehouses), Set(selection.Units));
        }

        public bool Contains(string product) => _products.Contains(product);

        public bool ContainsSale(string product, string branch, string unit) => _products.Contains(product) && _branches?.Contains(branch) != false && _units?.Contains(unit) != false;

        public bool Contains(string product, string branch, string warehouse, string unit) =>
            _products.Contains(product) && _branches?.Contains(branch) != false && _warehouses?.Contains(warehouse) != false && _units?.Contains(unit) != false;

        private static HashSet<string>? Set(IReadOnlyList<string> values) => values.Count == 0 ? null : values.ToHashSet(StringComparer.Ordinal);
    }
}
