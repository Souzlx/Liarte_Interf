using System.Numerics;
using CommunityToolkit.Mvvm.ComponentModel;
using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.UI.ViewModels;

/// <summary>Mês na lista da comparação.</summary>
public sealed record MonthOption(Month Month)
{
    public string Label => Month.ShortLabel;
}

/// <summary>Medida na lista da comparação: custo, ou quantidade e vendas de uma unidade.</summary>
public sealed record MeasureOption(Measure Measure)
{
    public string Label => Measure.Kind switch
    {
        MeasureKind.Cost => "Estoque a custo",
        MeasureKind.Quantity => $"Estoque ({StockText.Unit(Measure.Unit)})",
        _ => $"Vendas ({StockText.Unit(Measure.Unit)})",
    };
}

/// <summary>Diferença de um produto ou filial entre os dois meses.</summary>
public sealed record DifferenceRow(string Name, string Code, string Before, string After, string Change, string Percentage, bool IsDecrease);

/// <summary>Dois meses lado a lado, por produto ou por filial.</summary>
public sealed partial class ComparisonViewModel : ObservableObject
{
    private InventoryPresentation? _view;
    private StockHistory? _history;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Rows))]
    private int _grouping;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Rows), nameof(Indicators), nameof(Issue), nameof(BeforeTitle), nameof(AfterTitle))]
    private Comparison? _result;

    public ComparisonViewModel()
    {
        Measures = new Choice<MeasureOption>(Compare);
        Start = new Choice<MonthOption>(Compare);
        End = new Choice<MonthOption>(Compare);
    }

    public Choice<MeasureOption> Measures { get; }
    public Choice<MonthOption> Start { get; }
    public Choice<MonthOption> End { get; }

    public string BeforeTitle => Result?.Start.ShortLabel ?? "";
    public string AfterTitle => Result?.End.ShortLabel ?? "";
    public string Issue => Result?.Issue is { } issue ? StockText.Of(issue) : "";

    public IReadOnlyList<Indicator> Indicators
    {
        get
        {
            if (Result is not { } result)
            {
                return [];
            }

            List<Indicator> items =
            [
                new(result.Start.ShortLabel, Short(result.Before), "", Exact(result.Before)),
                new(result.End.ShortLabel, Short(result.After), "", Exact(result.After)),
            ];
            if (result.Issue is null)
            {
                items.Add(new("Variação", Short(result.Change, signed: true), result.Percentage is { } percentage ? InventoryPresentation.Change(percentage) : "", Exact(result.Change, signed: true)));

                // Só aparece quando parte da diferença vem de registros que existem em um mês e não no outro.
                if (result.Measure.Kind != MeasureKind.Sales && result.Added.Count + result.Missing.Count > 0)
                {
                    items.AddRange(new[] { ("Nos dois meses", result.Matched), ($"Só em {result.End.ShortLabel}", result.Added), ($"Só em {result.Start.ShortLabel}", result.Missing) }
                        .Where(item => item.Item2.Count > 0).Select(item => Part(item.Item1, item.Item2)));
                }
            }

            return items;

            Indicator Part(string title, ComparisonPart part) =>
                new(title, Short(part.Change, signed: true), $"{ExactNumbers.Format(part.Count)} {(part.Count == 1 ? "posição" : "posições")}", Exact(part.Change, signed: true));
        }
    }

    public IReadOnlyList<DifferenceRow> Rows => Result is not { } result || _view is not { } view ? []
        : [.. (Grouping == 0 ? result.Products : result.Branches).Select(row => new DifferenceRow(
            Grouping == 0 ? row.Name : view.Branch(row.Key), row.Key, Exact(row.Before), Exact(row.After), Exact(row.Change, signed: true),
            row.Before is { Sign: > 0 } before && row.After is not null ? InventoryPresentation.Change(ExactRatio.Create(row.Change * 100, before)!.Value) : "—", row.Change.Sign < 0))];

    /// <summary>A mesma escolha de meses em todas as medidas, para o Excel.</summary>
    public IReadOnlyList<Comparison> All() => _history is { } history && Start.Value is { } start && End.Value is { } end
        ? [.. Measures.Options.Select(option => history.Compare(start.Month, end.Month, option.Measure))] : [];

    public void Use(InventoryPresentation view, StockHistory history)
    {
        (_view, _history) = (view, history);
        MeasureOption[] measures =
        [
            new(new Measure(MeasureKind.Cost)), .. history.Units.Select(unit => new MeasureOption(new Measure(MeasureKind.Quantity, unit))),
            .. history.Units.Select(unit => new MeasureOption(new Measure(MeasureKind.Sales, unit))),
        ];
        Measures.Update(measures, measures[0]);
        MonthOption[] months = [.. history.Period.Months.Reverse().Select(month => new MonthOption(month))];
        var latest = history.LatestComplete ?? history.Period.End;
        Start.Update(months, new MonthOption(latest > history.Period.Start ? latest.Add(-1) : latest));
        End.Update(months, new MonthOption(latest));
        Compare();
    }

    private void Compare() => Result = _history is { } history && Start.Value is { } start && End.Value is { } end && Measures.Value is { } option
        ? history.Compare(start.Month, end.Month, option.Measure) : null;

    private string Short(BigInteger? value, bool signed = false) => Text(value, signed, ExactNumbers.CompactReal);

    private string Exact(BigInteger? value, bool signed = false) => Text(value, signed, ExactNumbers.Real);

    /// <summary>Em uma diferença, o sinal vem antes da moeda.</summary>
    private string Text(BigInteger? value, bool signed, Func<BigInteger, string> money) => value is not { } amount ? "—"
        : (signed && amount.Sign != 0 ? amount.Sign > 0 ? "+" : "-" : "")
            + (signed ? BigInteger.Abs(amount) : amount) switch { var number => Result!.Measure.Kind == MeasureKind.Cost ? money(number) : InventoryPresentation.Quantity(number, Result.Measure.Unit, 0) };
}
