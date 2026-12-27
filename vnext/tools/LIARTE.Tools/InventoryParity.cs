using System.Globalization;
using System.Numerics;
using System.Text.Json;
using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Tools;

/// <summary>Compara a análise do VNext com a do LIARTE Python, valor por valor.</summary>
public static class InventoryParity
{
    /// <summary>O Python calcula razões em ponto flutuante; aqui elas são exatas. Só esse resíduo é tolerado.</summary>
    private const double Tolerance = 1e-9;

    /// <returns>Quantidade de valores comparados e as diferenças encontradas.</returns>
    public static (long Compared, IReadOnlyList<string> Differences) Compare(InventoryData data, JsonElement expected)
    {
        var check = new Check();
        var index = 0;
        foreach (var scenario in expected.EnumerateArray())
        {
            check.Scenario = $"recorte {++index}";
            Compare(check, data, scenario);
        }

        return (check.Compared, check.Differences);
    }

    private static StockSelection Selection(JsonElement source)
    {
        string[] List(string name) => source.GetProperty(name).GetString() is { Length: > 0 } value ? [value] : [];
        T[] Values<T>(string name)
            where T : struct, Enum => [.. List(name).Select(value => Enum.Parse<T>(value, ignoreCase: true))];
        return new StockSelection(new MonthRange(Month.Parse(source.GetProperty("start").GetString()!), Month.Parse(source.GetProperty("end").GetString()!)))
        {
            Products = List("product"),
            Groups = List("group"),
            Branches = List("branch"),
            Warehouses = List("warehouse"),
            Units = List("unit"),
            Kinds = List("kind"),
            Classes = Values<AbcClass>("abc"),
            Recencies = Values<SaleRecency>("activity"),
            Signs = Values<BalanceSign>("balance"),
        };
    }

    private static void Compare(Check check, InventoryData data, JsonElement scenario)
    {
        var analysis = InventoryAnalyzer.Analyze(data, Selection(scenario.GetProperty("selection")), CancellationToken.None);
        check.Rows("posições", scenario.GetProperty("rows"), analysis.Rows, row =>
        [
            row.Balance.Product, row.Balance.Branch, row.Balance.Warehouse, row.Balance.Unit, row.Class.ToString(), row.Recency.ToString(), Date(row.LastSale), row.DaysSinceSale, row.Sold,
            row.Coverage, row.Turnover, row.SourceDays, Units(row.MonthlyMean), Units(row.MonthlyDeviation), row.Variation,
        ]);
        check.Value("custo", scenario.GetProperty("totalCost"), analysis.TotalCost);
        check.Value("produtos", scenario.GetProperty("products"), ExactNumbers.Format(analysis.ProductsInStock));
        check.Value("quantidades", scenario.GetProperty("quantity"), string.Join("; ", analysis.Quantities.Select(item => $"{item.Unit}: {ExactNumbers.Format(ExactRatio.Create(item.Quantity, InventoryData.Scale), 3)}")));
        check.Value("giro mediano", scenario.GetProperty("medianTurnover"), analysis.MedianTurnover);
        check.Value("posições com giro", scenario.GetProperty("turnoverPositions"), analysis.TurnoverPositions);
        check.Value("sem venda há mais de 90 dias", scenario.GetProperty("staleFull"), ExactNumbers.Real(analysis.StaleCost));
        check.Rows("fechamentos", scenario.GetProperty("trend"), analysis.Closings, month =>
            [month.Month.ToString(), month.Cost, month.IsPartial, month.Average is { } average ? ExactRatio.Create(average.Numerator, average.Denominator * 100_000_000) : null]);
        check.Value("variação", scenario.GetProperty("change"), analysis.LatestClosing?.Change);
        check.Value("locais do histórico", scenario.GetProperty("scope"), analysis.ClosingScope.Count == 0
            ? "Sem fechamentos no recorte" : string.Join("; ", analysis.ClosingScope.Select(place => $"Filial {place.Code} · arm. {place.Name}")));
        check.Rows("vendas", scenario.GetProperty("sales"), analysis.Sales, month => [month.Month.ToString(), month.Unit, month.Quantity, month.IsPartial]);
        check.Rows("maiores", scenario.GetProperty("ranking"), analysis.Ranking, item => [item.Product.Code, item.Cost, item.Share, item.Cumulative, item.Class.ToString()]);
        check.Rows("última venda", scenario.GetProperty("activity"), analysis.Recency, item => [item.Cost]);
        foreach (var expected in scenario.GetProperty("alerts").EnumerateArray())
        {
            var alerts = StockAlerts.Evaluate(analysis, new AlertPolicy(expected.GetProperty("staleDays").GetInt32(), expected.GetProperty("coverageDays").GetInt32()));
            foreach (var (name, items) in new[] { ("stale", alerts.Stale), ("low", alerts.LowCoverage), ("noSale", alerts.NoSale) })
            {
                check.Rows("alertas " + name, expected.GetProperty(name), items, item =>
                    [item.Product.Code, item.Branch, item.Unit, item.Quantity, item.Cost, Date(item.LastSale), item.DaysSinceSale, item.Coverage]);
            }
        }

        History(check, new StockHistory(data, analysis, analysis.Selection.Period, CancellationToken.None), analysis.Selection.Period.End, scenario.GetProperty("history"));
    }

    private static void History(Check check, StockHistory history, Month end, JsonElement expected)
    {
        check.Rows("unidades do histórico", expected.GetProperty("units"), history.Units, unit => [unit]);
        foreach (var pair in expected.GetProperty("comparisons").EnumerateArray())
        {
            var (start, target) = (Month.Parse(pair.GetProperty("base").GetString()!), Month.Parse(pair.GetProperty("target").GetString()!));
            foreach (var view in pair.GetProperty("views").EnumerateArray())
            {
                var measure = new Measure(Enum.Parse<MeasureKind>(view.GetProperty("measure").GetString()!), view.GetProperty("unit").GetString()!);
                var actual = history.Compare(start, target, measure);
                var name = $"comparação {measure.Kind}";
                check.Rows(name, view.GetProperty("values"), new object?[] { actual.Before, actual.After, actual.Change, actual.Percentage }, value => [value]);
                check.Rows(name + " partes", view.GetProperty("parts"), actual.Issue is not null ? [] : new object?[]
                    { actual.Matched.Change, actual.Matched.Count, actual.Added.Change, actual.Added.Count, actual.Missing.Change, actual.Missing.Count }, value => [value]);
                check.Rows(name + " produtos", view.GetProperty("products"), actual.Products, row => [row.Key, row.Before, row.After, row.Change]);
                check.Rows(name + " filiais", view.GetProperty("branches"), actual.Branches, row => [row.Key, row.Before, row.After, row.Change]);
            }
        }

        foreach (var item in expected.GetProperty("performance").EnumerateArray())
        {
            var report = history.Performance(end, item.GetProperty("window").GetInt32(), CancellationToken.None);
            check.Rows("janelas", item.GetProperty("periods"), new[] { report.Previous.Start, report.Target.Start, report.Target.End }, month => [month.ToString()]);
            check.Value("janelas comparáveis", item.GetProperty("available"), report.Issue is null);
            check.Rows("desempenho", item.GetProperty("rows"), report.Rows, row =>
            [
                row.Product.Code, row.Unit, row.Previous, row.Sold, row.Change, row.Percentage, row.Trend.ToString(), row.Stock, row.Cost, row.Turnover, row.TurnoverPositions, row.Coverage,
                row.PositiveMonths, row.Pairs?.Change, row.Pairs?.Matched ?? 0, row.Pairs?.Added, row.Pairs?.Missing,
            ]);
            foreach (var series in item.GetProperty("series").EnumerateArray())
            {
                check.Rows("série do produto", series[2], history.Product(series[0].GetString()!, series[1].GetString()!), month =>
                    [month.Month.ToString(), month.Sales, month.Quantity, month.Cost, month.SalesPartial, month.StockPartial]);
            }
        }
    }

    private static string? Date(DateOnly? value) => value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static ExactRatio? Units(ExactRatio? millionths) => millionths is { } value ? ExactRatio.Create(value.Numerator, value.Denominator * InventoryData.Scale) : null;

    private sealed class Check
    {
        private readonly List<string> _differences = [];

        public string Scenario { get; set; } = "";
        public long Compared { get; private set; }
        public IReadOnlyList<string> Differences => _differences;

        public void Rows<T>(string name, JsonElement expected, IReadOnlyList<T> actual, Func<T, object?[]> read)
        {
            Value(name + ", linhas", expected.GetArrayLength(), actual.Count);
            foreach (var (row, item) in expected.EnumerateArray().Zip(actual))
            {
                var values = read(item);
                JsonElement[] cells = row.ValueKind == JsonValueKind.Array ? [.. row.EnumerateArray()] : [row];
                Value(name + ", colunas", cells.Length, values.Length);
                for (var index = 0; index < Math.Min(cells.Length, values.Length); index++)
                {
                    Value($"{name}, {values[0]}, coluna {index + 1}", cells[index], values[index]);
                }
            }
        }

        public void Value(string name, JsonElement expected, object? actual)
        {
            var equal = actual switch
            {
                null => expected.ValueKind == JsonValueKind.Null,
                _ when expected.ValueKind == JsonValueKind.Null => false,
                ExactRatio ratio => Close(expected.GetDouble(), Approximate(ratio)),
                BigInteger number => expected.GetString() == number.ToString(CultureInfo.InvariantCulture),
                int number => expected.GetInt32() == number,
                bool flag => expected.GetBoolean() == flag,
                _ => expected.GetString() == actual.ToString(),
            };
            Report(name, equal, expected.ToString(), actual);
        }

        private void Value(string name, int expected, int actual) => Report(name, expected == actual, expected.ToString(CultureInfo.InvariantCulture), actual);

        private void Report(string name, bool equal, string expected, object? actual)
        {
            Compared++;
            if (!equal)
            {
                _differences.Add($"{Scenario}, {name}: Python {expected}, VNext {(actual is ExactRatio ratio ? Approximate(ratio).ToString("R", CultureInfo.InvariantCulture) : actual ?? "nulo")}");
            }
        }

        private static bool Close(double expected, double actual) => Math.Abs(expected - actual) <= Tolerance * Math.Max(1, Math.Abs(expected));

        private static double Approximate(ExactRatio value) => (double)value.RoundScaled(18) / 1e18;
    }
}
