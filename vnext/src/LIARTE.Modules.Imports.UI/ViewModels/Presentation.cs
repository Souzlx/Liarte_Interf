using System.Numerics;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Design.Controls;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.UI.ViewModels;

public sealed record Indicator(string Title, string Value, string Detail, string? Exact = null);

public sealed record OriginShare(string Country, string Value, string Share, double Fraction);

public sealed record MonthRow(string Month, string Value, string Weight, string Price, string Records);

public sealed record OriginRow(string Country, string Fob, string Price, string Freight, string Weight, string Versus, string Change, string Months);

public sealed record RecordRow(
    string Month, string Product, string Code, string State, string Country, string Place,
    string Fob, string Freight, string Insurance, string Cif, string Weight, string Price, string Description, bool HasCosts);

public sealed record SortHeader(SortColumn Column, string Title, bool IsNumeric, string Name, IRelayCommand<SortColumn> Command);

public enum ChartMetric
{
    Value,
    Weight,
    Price,
}

public enum OriginOrder
{
    Weight,
    PriceAscending,
    Value,
}

/// <summary>Textos e séries de um resultado aceito. Toda a apresentação nasce do mesmo objeto de análise.</summary>
public sealed partial class ResultPresentation
{
    private readonly MarketAnalysis _analysis;

    public ResultPresentation(ImportQueryResult result)
    {
        Result = result;
        _analysis = result.Analysis;
        var total = _analysis.Total;
        var general = _analysis.Base == ImportBase.General;
        ValueName = general ? "CIF" : "FOB";
        Hero = new Indicator(
            $"VALOR {ValueName}", ExactNumbers.CompactMoney(total.ValueCents), general ? "FOB + frete + seguro" : "A base municipal não publica frete, seguro nem CIF",
            ExactNumbers.Money(total.ValueCents));
        var unweighed = total.UnweighedCents.IsZero ? "Média ponderada pelo peso" : $"Inclui {ExactNumbers.CompactMoney(total.UnweighedCents)} sem peso informado";
        Indicators =
        [
            new Indicator("Peso líquido", ExactNumbers.Format(total.Kg) + " kg", $"{ExactNumbers.Format(total.Records)} registros"),
            new Indicator($"Média {ValueName}/kg", Price(total.UnitPrice), unweighed),
            new Indicator(general ? "NCMs com registros" : "SH4 com registros", ExactNumbers.Format(_analysis.Codes.Count), OriginCount(_analysis.Origins.Count)),
        ];
        Shares = BuildShares(4);
        Months = [.. _analysis.Months.Reverse().Select(month => new MonthRow(
            month.Month.Label, ExactNumbers.Money(month.Total.ValueCents), ExactNumbers.Format(month.Total.Kg), Price(month.Total.UnitPrice), ExactNumbers.Format(month.Total.Records)))];
        Purchases = BuildPurchases();
        Records = [.. result.Records.Rows.Select(Row)];
        var first = result.Records.Total == 0 ? 0 : ((long)(result.Records.Page - 1) * result.Selection.PageSize) + 1;
        PageSummary = $"{ExactNumbers.Format(first)}–{ExactNumbers.Format(first == 0 ? 0 : first + result.Records.Rows.Count - 1)} de {ExactNumbers.Format(result.Records.Total)} registros";
    }

    public ImportQueryResult Result { get; }
    public string ValueName { get; }
    public string PricePerKg => ValueName + "/kg";
    public Indicator Hero { get; }
    public IReadOnlyList<Indicator> Indicators { get; }
    public IReadOnlyList<OriginShare> Shares { get; }
    public IReadOnlyList<MonthRow> Months { get; }
    public IReadOnlyList<Indicator> Purchases { get; }
    public IReadOnlyList<RecordRow> Records { get; }
    public string PageSummary { get; }
    public bool IsEmpty => _analysis.Total.Records == 0;
    public bool HasNoRecords => Records.Count == 0;
    public bool HasCosts => _analysis.Base == ImportBase.General;
    public string Provenance =>
        $"Publicação de {Result.Revision.Publication.CommonLatest.InlineLabel} · revisão {Result.Revision.Id} · conferida em {Result.Revision.CheckedAt.ToLocalTime():dd/MM/yyyy HH:mm}";
    public string Description => _analysis.ProductLabel.Length > 0 ? _analysis.ProductLabel : $"{_analysis.Codes.Count} classificações";

    public IReadOnlyList<ChartPoint> Series(ChartMetric metric)
    {
        var last = _analysis.Months.Count - 1;
        return [.. _analysis.Months.Select((month, index) =>
        {
            var (value, text) = metric switch
            {
                ChartMetric.Weight => ((double?)month.Total.Kg, ExactNumbers.Format(month.Total.Kg) + " kg"),
                ChartMetric.Price => (month.Total.UnitPrice?.ToPlotValue(), Price(month.Total.UnitPrice)),
                _ => (ExactRatio.Create(month.Total.ValueCents, 100)!.Value.ToPlotValue(), ExactNumbers.Money(month.Total.ValueCents)),
            };
            return new ChartPoint(month.Month.ShortLabel, value, text, index == last);
        })];
    }

    public IReadOnlyList<OriginRow> Origins(OriginOrder order, bool relevantOnly)
    {
        var average = _analysis.Total.UnitPrice;
        var origins = _analysis.Origins.Where(origin => !relevantOnly || origin.Total.Kg >= 1000);
        origins = order switch
        {
            // Sem peso não há preço comparável: essas origens ficam ao final.
            OriginOrder.PriceAscending => origins.OrderBy(origin => origin.Total.UnitPrice is null).ThenBy(origin => origin.Total.UnitPrice ?? default),
            OriginOrder.Value => origins.OrderByDescending(origin => origin.Total.ValueCents),
            _ => origins,
        };
        return [.. origins.Select(origin => new OriginRow(
            origin.Country, Number(origin.Total.FobPerKg, 3), Number(origin.Total.UnitPrice, 3), Number(origin.Total.FreightPerKg, 3),
            ExactNumbers.Format(origin.Total.Kg), Percent(ExactRatio.Change(origin.Total.UnitPrice, average)),
            Percent(ExactRatio.Change(origin.Latest.UnitPrice, origin.Previous?.UnitPrice)), $"{origin.PricedMonths} de {_analysis.Months.Count}"))];
    }

    private IReadOnlyList<Indicator> BuildPurchases()
    {
        var latest = _analysis.Months[^1];
        var previous = _analysis.Months.Count > 1 ? _analysis.Months[^2] : null;
        var change = ExactRatio.Change(latest.Total.UnitPrice, previous?.Total.UnitPrice);
        var reference = latest.RollingPriceValid ? latest.Rolling!.UnitPrice : null;
        return
        [
            new Indicator(
                $"{latest.Month.Label} · {PricePerKg}", Price(latest.Total.UnitPrice),
                latest.Total.UnitPrice is null ? "Sem peso informado no mês" : change is null ? "Sem mês anterior comparável" : $"{Percent(change)} em relação ao mês anterior"),
            new Indicator(
                $"Referência de 3 meses · {PricePerKg}", Price(reference),
                reference is null ? "Exige três meses seguidos com registros e peso" : $"Último mês {Percent(ExactRatio.Change(latest.Total.UnitPrice, reference))} em relação à referência"),
            new Indicator(
                "Frete no CIF", HasCosts ? Number(_analysis.Total.FreightShare, 1, " %") : "—",
                HasCosts ? $"{Price(_analysis.Total.FreightPerKg)} em frete por kg" : "A base municipal não publica frete"),
            new Indicator("Três principais origens", Number(_analysis.TopThreeShare, 1, " %"), $"Do valor {ValueName}, entre {OriginCount(_analysis.Origins.Count)}"),
        ];
    }

    private IReadOnlyList<OriginShare> BuildShares(int limit)
    {
        var ordered = _analysis.Origins.OrderByDescending(origin => origin.Total.ValueCents).ToArray();
        var items = ordered.Take(limit).Select(origin => (origin.Country, Value: origin.Total.ValueCents)).ToList();
        if (ordered.Length > limit)
        {
            var others = ordered.Skip(limit).Aggregate(BigInteger.Zero, (sum, origin) => sum + origin.Total.ValueCents);
            items.Add(($"Outras {ordered.Length - limit}", others));
        }

        return [.. items.Select(item =>
        {
            var share = ExactRatio.Create(item.Value * 100, _analysis.Total.ValueCents);
            return new OriginShare(item.Country, ExactNumbers.CompactMoney(item.Value), Number(share, 1, " %"), share?.ToPlotValue() ?? 0);
        })];
    }

    private static RecordRow Row(ImportRecord record)
    {
        var fact = record.Fact;
        return new RecordRow(
            fact.Month.ShortLabel, record.Product, fact.Code, record.StateCode, record.Country, CustomsCode().Replace(fact.Place, ""),
            Amount(fact.FobCents), Amount(fact.FreightCents), Amount(fact.InsuranceCents), Amount(record.ValueCents),
            ExactNumbers.Format(fact.Kg), Number(record.UnitPrice, 3), $"{fact.Code} · {fact.Description}\n{fact.Country} · {fact.State} · {fact.Place}", fact.FreightCents is not null);
    }

    /// <summary>O código da URF ocupa a coluna sem ajudar a leitura; o rótulo completo fica na dica e no filtro.</summary>
    [GeneratedRegex("^[0-9]{7} - ")]
    private static partial Regex CustomsCode();

    private static string OriginCount(int count) => count == 1 ? "1 origem" : $"{count} origens";

    private static string Amount(long? cents) => cents is { } value ? Number(ExactRatio.Create(value, 100), 2) : "—";

    private static string Price(ExactRatio? value) => value is null ? "—" : "US$ " + ExactNumbers.Format(value, 3);

    private static string Number(ExactRatio? value, int decimals, string suffix = "") => value is null ? "—" : ExactNumbers.Format(value, decimals) + suffix;

    private static string Percent(ExactRatio? value) => value is null ? "—" : ExactNumbers.Signed(value, 1) + " %";
}
