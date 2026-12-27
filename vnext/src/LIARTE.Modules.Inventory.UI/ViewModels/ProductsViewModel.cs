using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Design.Controls;
using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.UI.ViewModels;

/// <summary>Coluna que ordena os produtos.</summary>
public enum ProductColumn
{
    Product,
    Code,
    Sold,
    Previous,
    Change,
    Stock,
    Coverage,
    Turnover,
}

/// <summary>Janela de meses usada para medir as vendas.</summary>
public sealed record WindowOption(int Months)
{
    public string Label => Months == 1 ? "1 mês" : $"{Months} meses";
}

/// <summary>Unidade de medida. Unidades diferentes nunca aparecem somadas.</summary>
public sealed record UnitOption(string Unit)
{
    public string Label => StockText.Unit(Unit);
}

/// <param name="Label">Nome na lista.</param>
/// <param name="Kind">O que o gráfico do produto mostra.</param>
public sealed record ProductSeries(string Label, MeasureKind Kind);

/// <summary>Linha de Produtos: vendas na janela e na anterior, saldo, cobertura e giro.</summary>
public sealed record ProductRow(ProductPerformance Source, string Name, string Code, string Sold, string Previous, string Change, string Stock, string Coverage, string Turnover, bool IsDecrease);

/// <summary>Ritmo de venda de cada produto em duas janelas seguidas, e a história do produto escolhido.</summary>
public sealed partial class ProductsViewModel : ObservableObject
{
    private static readonly StringComparer Names = StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);
    private StockHistory? _history;
    private Month _end;
    private ProductColumn _sort = ProductColumn.Sold;
    private bool _descending = true;

    [ObservableProperty]
    private string _search = "";

    [ObservableProperty]
    private IReadOnlyList<ProductRow> _rows = [];

    [ObservableProperty]
    private IReadOnlyList<SortHeader> _headers = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Issue))]
    private PerformanceReport? _report;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetail), nameof(Indicators), nameof(ChartPoints))]
    private ProductRow? _detail;

    public ProductsViewModel()
    {
        Windows = new Choice<WindowOption>(ChangeWindow);
        Windows.Update([.. PerformanceReport.Windows.Select(months => new WindowOption(months))], new WindowOption(3));
        Units = new Choice<UnitOption>(() =>
        {
            Detail = null;
            Refresh();
        });
        Series = new Choice<ProductSeries>(() => OnPropertyChanged(nameof(ChartPoints)));
        Series.Update([new("Vendas", MeasureKind.Sales), new("Saldo", MeasureKind.Quantity), new("Estoque a custo", MeasureKind.Cost)], null);
    }

    public Choice<WindowOption> Windows { get; }
    public Choice<UnitOption> Units { get; }
    public Choice<ProductSeries> Series { get; }

    public int Window => Windows.Value!.Months;
    public string Issue => Report?.Issue is { } issue ? StockText.Of(issue) : "";
    public bool HasDetail => Detail is not null;

    public IReadOnlyList<Indicator> Indicators => Detail is not { } row || Report is not { } report ? [] :
    [
        new($"Vendas {report.Target.ShortLabel}", row.Sold, row.Source.PositiveMonths is { } months && months < report.Window ? $"Vendeu em {months} de {report.Window} {(report.Window == 1 ? "mês" : "meses")}" : ""),
        new($"Vendas {report.Previous.ShortLabel}", row.Previous),
        new("Variação", row.Change),
        new($"Saldo em {report.Target.End.ShortLabel}", row.Stock, row.Source.Cost is { } cost ? ExactNumbers.Real(cost) : ""),
        new("Cobertura", row.Coverage),
        new("Giro mensal", row.Turnover, "", row.Source.TurnoverPositions > 1 ? $"Mediana de {row.Source.TurnoverPositions} posições" : null),
    ];

    /// <summary>Os últimos doze meses do período; o mês em curso aparece marcado como incompleto.</summary>
    public IReadOnlyList<ChartPoint> ChartPoints
    {
        get
        {
            if (Detail is not { Source: var source } || _history is not { } history || Series.Value is not { } series)
            {
                return [];
            }

            ProductMonth[] months = [.. history.Product(source.Product.Code, source.Unit).Where(month => month.Month <= _end).TakeLast(12)];
            var values = Array.ConvertAll(months, month => series.Kind switch { MeasureKind.Sales => month.Sales, MeasureKind.Quantity => month.Quantity, _ => month.Cost });
            var last = Array.FindLastIndex(values, value => value is not null);
            return [.. months.Select((month, index) =>
            {
                var partial = series.Kind == MeasureKind.Sales ? month.SalesPartial : month.StockPartial;
                var text = values[index] is not { } value ? series.Kind == MeasureKind.Sales ? "Sem dados" : "Sem fechamento"
                    : series.Kind == MeasureKind.Cost ? ExactNumbers.Real(value) : InventoryPresentation.Quantity(value, source.Unit, 0);
                return new ChartPoint(
                    month.Month.ShortLabel, values[index] is { } plotted ? ExactRatio.Create(plotted, series.Kind == MeasureKind.Cost ? 100 : InventoryData.Scale)!.Value.ToPlotValue() : null,
                    text + (values[index] is not null && partial ? " · incompleto" : ""), index == last);
            })];
        }
    }

    public void Use(InventoryPresentation view, StockHistory history, PerformanceReport report)
    {
        (_history, _end) = (history, view.Analysis.Selection.Period.End);
        var opened = Detail?.Source;
        Report = report;

        // A unidade com mais produtos vem primeiro; quantidades de unidades diferentes nunca se misturam na tabela.
        UnitOption[] units = [.. report.Rows.GroupBy(row => row.Unit).OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.Ordinal).Select(group => new UnitOption(group.Key))];
        Units.Update(units, units.FirstOrDefault());
        Refresh();
        Reopen(opened);
    }

    [RelayCommand]
    private void Open(ProductRow? row) => Detail = row;

    [RelayCommand]
    private void Close() => Detail = null;

    [RelayCommand]
    private void Sort(ProductColumn column)
    {
        _descending = _sort == column ? !_descending : column is not (ProductColumn.Product or ProductColumn.Code);
        _sort = column;
        Refresh();
    }

    partial void OnSearchChanged(string value) => Refresh();

    private void ChangeWindow()
    {
        if (_history is { } history)
        {
            var opened = Detail?.Source;
            Report = history.Performance(_end, Window, CancellationToken.None);
            Refresh();
            Reopen(opened);
        }
    }

    private void Reopen(ProductPerformance? opened) =>
        Detail = opened is null || Report?.Rows.FirstOrDefault(row => row.Product.Code == opened.Product.Code && row.Unit == opened.Unit) is not { } row ? null : Row(row);

    private void Refresh()
    {
        var terms = SearchText.Terms(Search);
        var rows = (Report?.Rows ?? []).Where(row => row.Unit == Units.Value?.Unit && !row.IsIdle).Where(row =>
        {
            var text = SearchText.Key($"{row.Product.Code} {row.Product.Name} {row.Product.Group}");
            return terms.All(term => text.Contains(term, StringComparison.Ordinal));
        });
        var ordered = _sort switch
        {
            ProductColumn.Product => Text(row => row.Product.Name),
            ProductColumn.Code => Text(row => row.Product.Code),
            ProductColumn.Previous => Value(row => row.Previous),
            ProductColumn.Change => Value(row => row.Percentage),
            ProductColumn.Stock => Value(row => row.Stock),
            ProductColumn.Coverage => Value(row => row.Coverage),
            ProductColumn.Turnover => Value(row => row.Turnover),
            _ => Value(row => row.Sold),
        };
        Rows = [.. ordered.ThenBy(row => row.Product.Name, Names).ThenBy(row => row.Product.Code, StringComparer.Ordinal).Select(Row)];
        Headers = SortHeader.Create(_sort, _descending, SortCommand,
        [
            (ProductColumn.Product, "Produto", false), (ProductColumn.Code, "Código", false), (ProductColumn.Sold, $"Vendas {Report?.Target.ShortLabel}", true),
            (ProductColumn.Previous, $"Vendas {Report?.Previous.ShortLabel}", true), (ProductColumn.Change, "Variação", true), (ProductColumn.Stock, "Saldo", true),
            (ProductColumn.Coverage, "Cobertura", true), (ProductColumn.Turnover, "Giro", true),
        ]);

        IOrderedEnumerable<ProductPerformance> Text(Func<ProductPerformance, string> key) => _descending ? rows.OrderByDescending(key, Names) : rows.OrderBy(key, Names);

        IOrderedEnumerable<ProductPerformance> Value<T>(Func<ProductPerformance, T?> key)
            where T : struct
        {
            var known = rows.OrderBy(row => key(row) is null);
            return _descending ? known.ThenByDescending(key) : known.ThenBy(key);
        }
    }

    private static ProductRow Row(ProductPerformance row) => new(
        row, row.Product.Name, row.Product.Code, Quantity(row.Sold, row.Unit), Quantity(row.Previous, row.Unit), Change(row), Quantity(row.Stock, row.Unit),
        InventoryPresentation.Days(row.Coverage), row.Turnover is null ? "—" : ExactNumbers.Format(row.Turnover, 2) + "×", row.Percentage is { Numerator.Sign: < 0 });

    private static string Quantity(System.Numerics.BigInteger? value, string unit) => value is { } amount ? InventoryPresentation.Quantity(amount, unit, 0) : "—";

    private static string Change(ProductPerformance row) => row.Percentage is { } percentage ? InventoryPresentation.Change(percentage) : row.Trend switch
    {
        SalesTrend.Resumed => "Voltou",
        SalesTrend.Negative => "Devolução",
        _ => "—",
    };
}
