using System.Numerics;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>Produto cujo preço mudou no mês, com a forma dos últimos doze meses.</summary>
public sealed record PriceRow(string Code, string Name, string Price, string Change, IReadOnlyList<double?> Points, string Tip, bool OriginChanged)
{
    /// <summary>A variação lida em voz alta, com o aviso junto.</summary>
    public string Spoken => OriginChanged ? $"{Change}. Mudou a origem" : Change;
}

/// <summary>Origem no mês e no mês anterior, com o comprimento das duas barras.</summary>
public sealed record MonthOriginRow(string Country, string Value, string Change, double Fraction, double PreviousFraction, string Tip);

/// <summary>Um mês das importações comparado ao anterior: totais, preços que mudaram e maiores origens, todos da mesma consulta de doze meses.</summary>
public sealed class MonthPresentation
{
    private const int PriceRows = 3;
    private const int OriginRows = 5;

    public MonthPresentation(ImportQueryResult result)
    {
        Result = result;
        var months = result.Analysis.Months;
        var (now, before) = (months[^1], months.Count > 1 ? months[^2] : null);
        Month = now.Month;
        PreviousName = before?.Month.Name ?? "";
        Band =
        [
            new Indicator("Valor CIF", ExactNumbers.CompactMoney(now.Total.ValueCents), Change((ExactRatio)now.Total.ValueCents, before is null ? null : (ExactRatio)before.Total.ValueCents), ExactNumbers.Money(now.Total.ValueCents)),
            new Indicator("Peso", $"{ExactNumbers.Format(now.Total.Kg)} kg", Change((ExactRatio)now.Total.Kg, before is null ? null : (ExactRatio)before.Total.Kg)),
            new Indicator("CIF/kg", ResultPresentation.Price(now.Total.UnitPrice), Change(now.Total.UnitPrice, before?.Total.UnitPrice)),
        ];

        var movements = PriceMovements.Of(result.Analysis);
        var names = result.Analysis.Products.Zip(ResultPresentation.ProductNames(result.Analysis.Products)).ToDictionary(item => item.First.Code, item => item.Second, StringComparer.Ordinal);
        PriceRow Row(PriceMovement item) => new(
            item.Product.Code, names[item.Product.Code], ResultPresentation.Price(item.Price), ResultPresentation.Percent(item.Change), [.. item.Product.Months.Select(month => month.UnitPrice?.ToPlotValue())],
            $"{Label(before)}: {ResultPresentation.Price(item.Previous)}, {ExactNumbers.Format(item.Product.Months[^2].Kg)} kg{Environment.NewLine}{Label(now)}: {ResultPresentation.Price(item.Price)}, {ExactNumbers.Format(item.Product.Months[^1].Kg)} kg"
                + (item.Shift is { } shift ? $"{Environment.NewLine}{shift.Country}: de {ExactNumbers.Format(shift.PreviousShare, 0)} % para {ExactNumbers.Format(shift.Share, 0)} % do peso" : ""),
            item.Shift is not null);
        Rises = [.. movements.Rises.Take(PriceRows).Select(Row)];
        Falls = [.. movements.Falls.Take(PriceRows).Select(Row)];

        var origins = result.Analysis.Origins.Where(origin => origin.Latest.ValueCents > 0)
            .OrderByDescending(origin => origin.Latest.ValueCents).ThenBy(origin => origin.Country, StringComparer.Ordinal).Take(OriginRows).ToArray();
        var largest = origins.Select(origin => BigInteger.Max(origin.Latest.ValueCents, origin.Previous?.ValueCents ?? 0)).DefaultIfEmpty().Max();
        double Fraction(BigInteger value) => ExactRatio.Create(value * 100, largest)?.ToPlotValue() ?? 0;
        Origins = [.. origins.Select(origin => new MonthOriginRow(
            origin.Country, ExactNumbers.CompactMoney(origin.Latest.ValueCents),
            ResultPresentation.Percent(ExactRatio.Change((ExactRatio)origin.Latest.ValueCents, origin.Previous is { } last ? (ExactRatio)last.ValueCents : null)),
            Fraction(origin.Latest.ValueCents), Fraction(origin.Previous?.ValueCents ?? 0),
            $"{Label(now)}: {ExactNumbers.Money(origin.Latest.ValueCents)}{(before is null ? "" : $"{Environment.NewLine}{Label(before)}: {ExactNumbers.Money(origin.Previous!.ValueCents)}")}"))];
    }

    public ImportQueryResult Result { get; }
    public Month Month { get; }
    public string Title => Month.Label;
    public string MonthName => Month.Name;
    public string PreviousName { get; }
    public bool HasPrevious => PreviousName.Length > 0;

    /// <summary>Valor, peso e preço por kg do mês.</summary>
    public IReadOnlyList<Indicator> Band { get; }
    public IReadOnlyList<PriceRow> Rises { get; }
    public IReadOnlyList<PriceRow> Falls { get; }
    public bool HasRises => Rises.Count > 0;
    public bool HasFalls => Falls.Count > 0;
    public IReadOnlyList<MonthOriginRow> Origins { get; }

    /// <summary>O que entra nas listas de preços.</summary>
    public static string PriceTip =>
        $"CIF/kg comparado ao mês anterior. Entram produtos com pelo menos {PriceMovements.MinimumKg / 1000} toneladas em cada um dos dois meses e no máximo {PriceMovements.MaximumUnweighedPercent} % do valor sem peso publicado.";

    /// <summary>O recorte de Importações que mostra o mês dentro dos mesmos doze meses.</summary>
    public Selection Selection(string? country = null)
    {
        var span = Result.Selection.Period;
        return new Selection { Period = new MonthRange(Month, Month), Timeline = span.Count > 1 ? span : null, Countries = country is null ? [] : [country] };
    }

    private static string Change(ExactRatio? value, ExactRatio? previous) => ExactRatio.Change(value, previous) is { } change ? ResultPresentation.Percent(change) + " no mês" : "";

    private static string Label(MonthAnalysis? month) => month?.Month.ShortLabel ?? "";
}
