using System.Globalization;
using LIARTE.Design.Controls;
using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.UI.ViewModels;

/// <summary>Coluna que ordena as posições.</summary>
public enum PositionColumn
{
    Product,
    Code,
    Branch,
    Warehouse,
    Quantity,
    Cost,
    Class,
    LastSale,
    Coverage,
    Turnover,
    Variation,
}

/// <summary>Linha de Posições: saldo de um produto em um armazém, com cobertura, giro e variação da venda mensal.</summary>
public sealed record PositionRow(
    string Product, string Code, string Branch, string Warehouse, string Quantity, string Cost, string Class, string LastSale, string Coverage, string Turnover, string Variation, bool IsNegative);

/// <summary>Linha de Alertas.</summary>
public sealed record AlertRow(string Product, string Code, string Branch, string Quantity, string Cost, string LastSale, string Days, string Coverage);

/// <summary>Barra de participação do Resumo de Estoque.</summary>
public sealed record ShareRow(string Name, string Value, string Share, double Fraction, string? Tip = null);

/// <param name="Label">Nome na lista.</param>
/// <param name="Unit">Unidade vendida, ou nulo para o custo dos fechamentos.</param>
public sealed record SeriesOption(string Label, string? Unit);

/// <summary>Textos e séries de uma análise. Tudo na tela nasce do mesmo resultado.</summary>
public sealed class InventoryPresentation
{
    private const int LargestProducts = 6;
    private const int LargestReadable = 999;
    private static readonly CultureInfo Brazil = CultureInfo.GetCultureInfo("pt-BR");
    private readonly Dictionary<string, string> _branches;
    private readonly Dictionary<string, string> _warehouses;

    public InventoryPresentation(InventoryData data, StockAnalysis analysis)
    {
        (Data, Analysis) = (data, analysis);
        _branches = data.Branches.ToDictionary(place => place.Code, place => place.Name, StringComparer.Ordinal);
        _warehouses = data.Warehouses.ToDictionary(place => place.Code, place => place.Name, StringComparer.Ordinal);
        Hero = new Indicator("Estoque a custo", ExactNumbers.CompactReal(analysis.TotalCost), "", ExactNumbers.Real(analysis.TotalCost));
        var quantities = analysis.Quantities.OrderByDescending(item => item.Quantity).Select(item => Quantity(item.Quantity, item.Unit, 0)).ToArray();
        var positive = analysis.Recency.Aggregate(System.Numerics.BigInteger.Zero, (sum, item) => sum + item.Cost);
        Indicators =
        [
            new Indicator("Produtos com saldo", ExactNumbers.Format(analysis.ProductsInStock)),
            new Indicator("Quantidade", quantities.FirstOrDefault("—"), string.Join(" · ", quantities.Skip(1).Take(2)) + (quantities.Length > 3 ? $" · mais {quantities.Length - 3}" : ""),
                string.Join(Environment.NewLine, analysis.Quantities.Select(item => Quantity(item.Quantity, item.Unit, 3)))),
            new Indicator("Giro mensal", analysis.MedianTurnover is null ? "—" : ExactNumbers.Format(analysis.MedianTurnover, 2) + "×", "",
                analysis.MedianTurnover is null ? null : $"Mediana de {ExactNumbers.Format(analysis.TurnoverPositions)} posições em {analysis.TurnoverMonth?.InlineLabel}"),
            new Indicator("Sem venda há 90 dias", ExactNumbers.CompactReal(analysis.StaleCost), positive.IsZero ? "" : Percent(ExactRatio.Create(analysis.StaleCost * 100, positive)) + " do estoque", ExactNumbers.Real(analysis.StaleCost)),
        ];
        Largest = [.. analysis.Ranking.Take(LargestProducts).Select(item => new ShareRow(
            item.Product.Name, ExactNumbers.CompactReal(item.Cost), Percent(item.Share), item.Share.ToPlotValue(), $"{item.Product.Code} · {ExactNumbers.Real(item.Cost)}"))];
        Recency = [.. analysis.Recency.Select(item =>
        {
            var share = ExactRatio.Create(item.Cost * 100, positive);
            return new ShareRow(StockText.Of(item.Recency), ExactNumbers.CompactReal(item.Cost), share is null ? "—" : Percent(share), share?.ToPlotValue() ?? 0, ExactNumbers.Real(item.Cost));
        })];
        Series = [new SeriesOption("Estoque a custo", null), .. analysis.Quantities.Select(item => new SeriesOption($"Vendas ({StockText.Unit(item.Unit)})", item.Unit))];
    }

    public InventoryData Data { get; }
    public StockAnalysis Analysis { get; }
    public Indicator Hero { get; }
    public IReadOnlyList<Indicator> Indicators { get; }
    public IReadOnlyList<ShareRow> Largest { get; }
    public IReadOnlyList<ShareRow> Recency { get; }
    public IReadOnlyList<SeriesOption> Series { get; }
    public bool IsEmpty => Analysis.Rows.Count == 0;
    public string Provenance => $"{Data.SourceName}{Environment.NewLine}{string.Join(Environment.NewLine, Data.Notes)}".Trim();

    /// <summary>Quando os fechamentos cobrem menos locais que o saldo, comparar as duas séries induz a erro.</summary>
    public string HistoryWarning
    {
        get
        {
            if (!Analysis.HasNarrowerHistory)
            {
                return "";
            }

            var places = Analysis.Rows.Select(row => new Place(row.Balance.Branch, row.Balance.Warehouse)).Distinct().ToArray();
            return $"Histórico de {places.Count(Analysis.ClosingScope.Contains)} dos {places.Length} armazéns com posição";
        }
    }

    public string HistoryPlaces => string.Join(Environment.NewLine, Analysis.ClosingScope.Select(place => $"{Branch(place.Code)} · {Warehouse(place.Name)}"));

    public IReadOnlyList<ChartPoint> Points(SeriesOption series)
    {
        if (series.Unit is not { } unit)
        {
            var latest = Analysis.LatestClosing?.Month.Month;
            return [.. Analysis.Closings.Select(month =>
            {
                var value = month.Cost is { } cost ? ExactRatio.Create(cost, 100) : null;
                var average = month.Average is { } mean ? ExactRatio.Create(mean.Numerator, mean.Denominator * 100) : null;
                return new ChartPoint(
                    month.Month.ShortLabel, value?.ToPlotValue(), (month.Cost is { } text ? ExactNumbers.Real(text) : "Sem fechamento") + (month.IsPartial ? " · em andamento" : ""),
                    month.Month == latest, average?.ToPlotValue(), average is null ? "" : "R$ " + ExactNumbers.Format(average, 2));
            })];
        }

        var months = Analysis.Sales.Where(month => month.Unit == unit).ToArray();
        var last = Array.FindLastIndex(months, month => month.Quantity is not null);
        return [.. months.Select((month, index) => new ChartPoint(
            month.Month.ShortLabel, month.Quantity is { } quantity ? ExactRatio.Create(quantity, InventoryData.Scale)!.Value.ToPlotValue() : null,
            (month.Quantity is { } text ? Quantity(text, unit, 0) : "Sem dados") + (month.Quantity is not null && month.IsPartial ? " · incompleto" : ""), index == last))];
    }

    public string Latest(SeriesOption series)
    {
        if (series.Unit is null)
        {
            return Analysis.LatestClosing is not { } latest ? "Sem fechamentos"
                : $"{latest.Month.Month.Label}: {ExactNumbers.Real(latest.Month.Cost!.Value)}{(latest.Change is null ? "" : $" · {ExactNumbers.Signed(latest.Change, 1)}% no mês")}{(latest.Month.IsPartial ? " · em andamento" : "")}";
        }

        return Analysis.Sales.LastOrDefault(month => month.Unit == series.Unit && month.Quantity is not null) is not { } sale ? "Sem vendas"
            : $"{sale.Month.Label}: {Quantity(sale.Quantity!.Value, sale.Unit, 0)}{(sale.IsPartial ? " · incompleto" : "")}";
    }

    /// <summary>Posições ordenadas. Valores ausentes ficam sempre no fim, em qualquer sentido.</summary>
    public IReadOnlyList<PositionRow> Positions(string search, PositionColumn column, bool descending)
    {
        var terms = SearchText.Terms(search);
        var rows = Analysis.Rows.Where(row =>
        {
            var text = SearchText.Key($"{row.Product.Code} {row.Product.Name} {row.Product.Group}");
            return terms.All(term => text.Contains(term, StringComparison.Ordinal));
        });
        var names = Comparer<string>.Create((left, right) => Brazil.CompareInfo.Compare(left, right, CompareOptions.IgnoreCase));
        var ordered = column switch
        {
            PositionColumn.Product => Text(row => row.Product.Name),
            PositionColumn.Code => Text(row => row.Product.Code),
            PositionColumn.Branch => Text(row => Branch(row.Balance.Branch)),
            PositionColumn.Warehouse => Text(row => Warehouse(row.Balance.Warehouse)),
            PositionColumn.Quantity => Value<long>(row => row.Balance.Quantity),
            PositionColumn.Class => Value<int>(row => row.Class == AbcClass.None ? null : (int)row.Class),
            PositionColumn.LastSale => Value(row => row.LastSale),
            PositionColumn.Coverage => Value(row => row.Coverage),
            PositionColumn.Turnover => Value(row => row.Turnover),
            PositionColumn.Variation => Value(row => row.Variation),
            _ => Value<long>(row => row.Balance.Cost),
        };
        return [.. ordered.ThenBy(row => row.Product.Name, names).ThenBy(row => row.Product.Code, StringComparer.Ordinal).ThenBy(row => row.Balance.Branch, StringComparer.Ordinal)
            .ThenBy(row => row.Balance.Warehouse, StringComparer.Ordinal).Select(Row)];

        IOrderedEnumerable<StockRow> Text(Func<StockRow, string> key) => descending ? rows.OrderByDescending(key, names) : rows.OrderBy(key, names);

        IOrderedEnumerable<StockRow> Value<T>(Func<StockRow, T?> key)
            where T : struct
        {
            var known = rows.OrderBy(row => key(row) is null);
            return descending ? known.ThenByDescending(key) : known.ThenBy(key);
        }
    }

    public IReadOnlyList<AlertRow> Alerts(IReadOnlyList<StockAlert> alerts) => [.. alerts.Select(item => new AlertRow(
        item.Product.Name, item.Product.Code, Branch(item.Branch), Quantity(item.Quantity, item.Unit, 0), ExactNumbers.Real(item.Cost), Day(item.LastSale),
        item.DaysSinceSale is { } days ? ExactNumbers.Format(days) : "—", Days(item.Coverage)))];

    private PositionRow Row(StockRow row) => new(
        row.Product.Name, row.Product.Code, Branch(row.Balance.Branch), Warehouse(row.Balance.Warehouse), Quantity(row.Balance.Quantity, row.Balance.Unit, 0), ExactNumbers.Real(row.Balance.Cost),
        row.Class == AbcClass.None ? "—" : row.Class.ToString(), Day(row.LastSale), Days(row.Coverage), row.Turnover is null ? "—" : ExactNumbers.Format(row.Turnover, 2) + "×",
        row.Variation is { } variation ? ExactNumbers.Format(ExactRatio.Create(variation.Numerator * 100, variation.Denominator), 0) + " %" : "—", row.Balance.Quantity < 0);

    public string Branch(string code) => _branches.GetValueOrDefault(code, code);

    public string Warehouse(string code) => _warehouses.GetValueOrDefault(code, code);

    /// <summary>Uma quantidade menor que uma unidade não pode aparecer como zero.</summary>
    internal static string Quantity(System.Numerics.BigInteger millionths, string unit, int decimals)
    {
        var value = ExactRatio.Create(millionths, InventoryData.Scale)!.Value;
        return $"{ExactNumbers.Format(value, !millionths.IsZero && value.RoundScaled(decimals).IsZero ? 3 : decimals)} {StockText.Unit(unit)}";
    }

    private static string Percent(ExactRatio? value) => ExactNumbers.Format(value, 1) + " %";

    /// <summary>Uma variação sobre quase nada vira um número enorme que não informa; a diferença ao lado informa.</summary>
    internal static string Change(ExactRatio percentage) =>
        percentage.RoundScaled(0) > LargestReadable ? $"> {LargestReadable} %" : ExactNumbers.Signed(percentage, 1) + " %";

    /// <summary>Acima de alguns anos o número exato não ajuda a decidir; ele continua no Excel.</summary>
    internal static string Days(ExactRatio? value) => value is not { } days ? "—"
        : days.RoundScaled(0) > LargestReadable ? $"> {LargestReadable} dias" : ExactNumbers.Format(value, 0) + " dias";

    private static string Day(DateOnly? value) => value?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "—";
}
