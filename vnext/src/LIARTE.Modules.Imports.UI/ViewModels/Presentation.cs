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
    FobPrice,
    FreightPrice,
    Change,
}

public sealed record MetricOption(ChartMetric Metric, string Label);

/// <param name="Latest">Valor do último mês e sua variação.</param>
/// <param name="Context">Cobertura da série e o que o número representa.</param>
/// <param name="Reference">Nome da linha de três meses; vazio quando não há linha.</param>
public sealed record ChartSummary(string Latest, string Context, string Reference);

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

    private static readonly IReadOnlyList<MetricOption> GeneralMetrics =
    [
        new(ChartMetric.Value, "Valor CIF"), new(ChartMetric.Price, "CIF/kg"), new(ChartMetric.FobPrice, "FOB/kg"), new(ChartMetric.FreightPrice, "Frete/kg"),
        new(ChartMetric.Weight, "Peso"), new(ChartMetric.Change, "Variação mensal (%)"),
    ];

    private static readonly IReadOnlyList<MetricOption> MunicipalMetrics =
        [new(ChartMetric.Value, "Valor FOB"), new(ChartMetric.Price, "FOB/kg"), new(ChartMetric.Weight, "Peso"), new(ChartMetric.Change, "Variação mensal (%)")];

    public IReadOnlyList<MetricOption> Metrics => HasCosts ? GeneralMetrics : MunicipalMetrics;

    public IReadOnlyList<ChartPoint> Series(ChartMetric metric)
    {
        var values = Values(metric);
        return [.. values.Select((item, index) => new ChartPoint(
            item.Month.ShortLabel, item.Value?.ToPlotValue(), Text(metric, item.Value), index == values.Count - 1,
            item.Reference?.ToPlotValue(), item.Reference is null ? "" : Text(metric, item.Reference)))];
    }

    public ChartSummary Summary(ChartMetric metric)
    {
        var values = Values(metric);
        var last = values[^1];
        var latest = $"{last.Month.Label}: {Text(metric, last.Value)}";
        if (metric != ChartMetric.Change)
        {
            var change = ExactRatio.Change(last.Value, values.Count > 1 ? values[^2].Value : null);
            latest += change is null ? " · sem mês anterior comparável" : $" · {Percent(change)} em relação ao mês anterior";
        }

        var context = metric switch
        {
            ChartMetric.Weight => "Peso líquido publicado, sem conversão entre produtos.",
            ChartMetric.Value => $"Valores nominais em US$, {(HasCosts ? "CIF com frete e seguro" : "FOB")}.",
            ChartMetric.Change => $"Variação do valor {ValueName} nominal sobre o mês imediatamente anterior.",
            _ when _analysis.Codes.Count > 1 => "Média do conjunto: mudanças na composição também movem o preço. Escolha um produto para comparar origens.",
            _ => "Referência histórica, não é cotação de fornecedor.",
        };
        var available = values.Count(item => item.Value is not null);
        return new ChartSummary(
            latest, $"{available} de {values.Count} meses {(metric == ChartMetric.Change ? "comparáveis" : "com valor")}. {context}",
            values.All(item => item.Reference is null) ? "" : ReferenceName(metric));
    }

    /// <summary>Mês e valores em colunas separadas por tabulação, para colar em uma planilha.</summary>
    public string Table(ChartMetric metric)
    {
        var (unit, decimals) = metric switch { ChartMetric.Value => ("US$", 2), ChartMetric.Weight => ("kg", 0), ChartMetric.Change => ("%", 1), _ => ("US$/kg", 3) };
        var name = Metrics.First(option => option.Metric == metric).Label.Replace(" (%)", "", StringComparison.Ordinal);
        var withReference = metric != ChartMetric.Change;
        var lines = Values(metric).Select(item =>
            $"{item.Month}\t{Number(item.Value, decimals)}{(withReference ? "\t" + Number(item.Reference, Math.Max(2, decimals)) : "")}");
        return string.Join('\n', lines.Prepend($"Mês\t{name} ({unit}){(withReference ? $"\t{ReferenceName(metric)} ({unit})" : "")}"));
    }

    private static string ReferenceName(ChartMetric metric) =>
        metric is ChartMetric.Value or ChartMetric.Weight ? "Média mensal de 3 meses" : "Média ponderada de 3 meses";

    private static string Text(ChartMetric metric, ExactRatio? value) => metric switch
    {
        ChartMetric.Value => value is null ? "—" : "US$ " + ExactNumbers.Format(value, 2),
        ChartMetric.Weight => Number(value, value is { Denominator.IsOne: true } ? 0 : 2, " kg"),
        ChartMetric.Change => value is null ? "sem base comparável" : Percent(value),
        _ => Price(value),
    };

    /// <summary>
    /// Valor e referência de três meses de cada mês. Preços usam a soma dos valores sobre a soma dos pesos e
    /// só existem com três meses de peso positivo; valor e peso usam a média simples dos três meses.
    /// </summary>
    private IReadOnlyList<(Month Month, ExactRatio? Value, ExactRatio? Reference)> Values(ChartMetric metric)
    {
        ExactRatio? Select(Aggregate total, int months) => metric switch
        {
            ChartMetric.Value => ExactRatio.Create(total.ValueCents, 100 * months),
            ChartMetric.Weight => ExactRatio.Create(total.Kg, months),
            ChartMetric.Price => total.UnitPrice,
            ChartMetric.FobPrice => total.FobPerKg,
            _ => total.FreightPerKg,
        };
        var months = _analysis.Months;
        return [.. months.Select((month, index) => metric == ChartMetric.Change
            ? (month.Month, index == 0 ? null : ExactRatio.Change((ExactRatio)month.Total.ValueCents, (ExactRatio)months[index - 1].Total.ValueCents), (ExactRatio?)null)
            : (month.Month, Select(month.Total, 1),
                month.Rolling is { } rolling && (month.RollingPriceValid || metric is ChartMetric.Value or ChartMetric.Weight) ? Select(rolling, 3) : null))];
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
