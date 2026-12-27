using System.Numerics;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Design.Controls;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>Participação de um país no valor, no painel Origens do Resumo.</summary>
public sealed record OriginShare(string Country, string Value, string Share, double Fraction);

/// <summary>Linha da tabela que acompanha o gráfico mensal.</summary>
public sealed record MonthRow(string Month, string Value, string Weight, string Price, string Records);

/// <summary>Linha de Compras: preços de um país, a distância da média do recorte ("Versus"), a variação no último mês e em quantos meses há preço.</summary>
public sealed record OriginRow(string Country, string Fob, string Price, string Freight, string Weight, string Versus, string Change, string Months);

/// <summary>Linha de Registros, com todos os campos publicados já formatados.</summary>
public sealed record RecordRow(
    string Month, string Product, string Code, string State, string Country, string Place,
    string Fob, string Freight, string Insurance, string Cif, string Weight, string Price, string Description, bool HasCosts);

/// <summary>Cabeçalho clicável de uma coluna de Registros.</summary>
public sealed record SortHeader(SortColumn Column, string Title, bool IsNumeric, string Name, IRelayCommand<SortColumn> Command);

/// <summary>O que o gráfico mensal pode mostrar.</summary>
public enum ChartMetric
{
    Value,
    Weight,
    Price,
    FobPrice,
    FreightPrice,
    Change,
}

/// <summary>Item da lista de métricas do gráfico.</summary>
public sealed record MetricOption(ChartMetric Metric, string Label);

/// <param name="Latest">Valor do último mês e sua variação.</param>
/// <param name="Context">Cobertura da série e o que o número representa.</param>
/// <param name="Reference">Nome da linha de três meses; vazio quando não há linha.</param>
public sealed record ChartSummary(string Latest, string Context, string Reference);

/// <summary>Ordem da lista de países em Compras.</summary>
public enum OriginOrder
{
    Weight,
    PriceAscending,
    Value,
}

/// <summary>Textos e séries de um resultado aceito. Toda a apresentação nasce do mesmo objeto de análise.</summary>
public sealed partial class ResultPresentation
{
    private const int ShortOriginList = 4;

    /// <summary>Abaixo disso o preço por quilo de uma origem não serve de comparação.</summary>
    internal const int RelevantKg = 1000;
    internal const string MixedProducts = "Média do conjunto: mudanças na composição também movem o preço. Escolha um produto para comparar origens.";
    private readonly MarketAnalysis _analysis;

    public ResultPresentation(ImportQueryResult result)
    {
        Result = result;
        _analysis = result.Analysis;
        var total = _analysis.Total;
        var general = _analysis.Base == ImportBase.General;
        ValueName = general ? "CIF" : "FOB";
        Comparison = new ComparisonPresentation(_analysis, result.Previous);
        Hero = new Indicator(
            $"Valor {ValueName}", ExactNumbers.CompactMoney(total.ValueCents), Comparison.ValueChange, ExactNumbers.Money(total.ValueCents));
        Indicators =
        [
            new Indicator("Peso (kg)", ExactNumbers.Format(total.Kg), Comparison.WeightChange),
            new Indicator(PricePerKg, Price(total.UnitPrice), string.Join('\n', new[]
            {
                Comparison.PriceChange, total.UnweighedCents.IsZero ? "" : $"{ExactNumbers.CompactMoney(total.UnweighedCents)} sem peso",
            }.Where(text => text.Length > 0))),
            new Indicator(general ? "NCMs" : "SH4", ExactNumbers.Format(_analysis.Codes.Count)),
            new Indicator("Origens", ExactNumbers.Format(_analysis.Origins.Count)),
        ];
        var origins = _analysis.OriginsByValue;
        AllOrigins = [.. origins.Select(origin => Share(origin.Country, origin.Total.ValueCents))];
        OtherOrigins = BuildOtherOrigins(origins);
        MainOrigins = OtherOrigins is null ? AllOrigins : [.. AllOrigins.Take(ShortOriginList)];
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
    public ComparisonPresentation Comparison { get; }
    public IReadOnlyList<Indicator> Indicators { get; }

    /// <summary>Todas as origens, do maior para o menor valor.</summary>
    public IReadOnlyList<OriginShare> AllOrigins { get; }

    /// <summary>Lista curta do Resumo.</summary>
    public IReadOnlyList<OriginShare> MainOrigins { get; }

    /// <summary>Soma das origens fora da lista curta; nulo quando todas já aparecem.</summary>
    public OriginShare? OtherOrigins { get; }
    public IReadOnlyList<MonthRow> Months { get; }
    public IReadOnlyList<Indicator> Purchases { get; }
    public IReadOnlyList<RecordRow> Records { get; }
    public string PageSummary { get; }
    public bool IsEmpty => _analysis.Total.Records == 0;
    public bool HasNoRecords => Records.Count == 0;
    public bool HasCosts => _analysis.Base == ImportBase.General;
    public string Provenance =>
        $"{(Result.Revision.IsSimulated ? "Dados sintéticos" : "Comex Stat")} · publicação de {Result.Revision.Publication.CommonLatest.InlineLabel} · revisão {Result.Revision.Id} · conferida em {Result.Revision.CheckedAt.ToLocalTime():dd/MM/yyyy HH:mm}";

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
            latest += change is null ? "" : $" · {Percent(change)} no mês";
        }

        var context = metric switch
        {
            ChartMetric.Weight => "Peso líquido publicado, sem conversão entre produtos.",
            ChartMetric.Value => $"Valores nominais em US$, {(HasCosts ? "CIF com frete e seguro" : "FOB")}.",
            ChartMetric.Change => $"Variação do valor {ValueName} nominal sobre o mês imediatamente anterior.",
            _ when _analysis.Codes.Count > 1 => MixedProducts,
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
        metric is ChartMetric.Value or ChartMetric.Weight ? "Média mensal de 3 meses" : "Média de 3 meses";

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
        var origins = _analysis.Origins.Where(origin => !relevantOnly || origin.Total.Kg >= RelevantKg);
        origins = order switch
        {
            // Sem peso não há preço comparável: essas origens ficam ao final.
            OriginOrder.PriceAscending => origins.OrderBy(origin => origin.Total.UnitPrice is null).ThenBy(origin => origin.Total.UnitPrice ?? default),
            OriginOrder.Value => _analysis.OriginsByValue.Where(origin => !relevantOnly || origin.Total.Kg >= RelevantKg),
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
        var latestPrice = new Indicator($"{PricePerKg} em {latest.Month.InlineLabel}", Price(latest.Total.UnitPrice), change is null ? "" : $"{Percent(change)} no mês");
        var rolling = new Indicator($"{PricePerKg} em 3 meses", Price(reference));
        var share = new Indicator("Três maiores origens", Number(_analysis.TopThreeShare, 1, " %"));
        return HasCosts
            ? [latestPrice, rolling, new Indicator("Frete no CIF", Number(_analysis.Total.FreightShare, 1, " %"), $"{Price(_analysis.Total.FreightPerKg)}/kg"), share]
            : [latestPrice, rolling, share];
    }

    /// <summary>Soma das origens que não cabem na lista curta. Uma única restante aparece com o próprio nome.</summary>
    private OriginShare? BuildOtherOrigins(IReadOnlyList<OriginAnalysis> ordered)
    {
        if (ordered.Count <= ShortOriginList + 1)
        {
            return null;
        }

        var others = ordered.Skip(ShortOriginList).Aggregate(BigInteger.Zero, (sum, origin) => sum + origin.Total.ValueCents);
        return Share($"Outras {ordered.Count - ShortOriginList}", others);
    }

    private OriginShare Share(string name, BigInteger value) => new(
        name, ExactNumbers.CompactMoney(value), ShareText(value, _analysis.Total.ValueCents), ExactRatio.Create(value * 100, _analysis.Total.ValueCents)?.ToPlotValue() ?? 0);

    /// <summary>"0,0 %" ao lado de um valor pareceria erro; abaixo de meio décimo, o limite informa mais.</summary>
    internal static string ShareText(BigInteger value, BigInteger total) =>
        value > 0 && value * 2000 < total ? "< 0,1 %" : Number(ExactRatio.Create(value * 100, total), 1, " %");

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

    private static string Amount(long? cents) => cents is { } value ? Number(ExactRatio.Create(value, 100), 2) : "—";

    private static string Price(ExactRatio? value) => value is null ? "—" : "US$ " + ExactNumbers.Format(value, 3);

    internal static string Number(ExactRatio? value, int decimals, string suffix = "") => value is null ? "—" : ExactNumbers.Format(value, decimals) + suffix;

    internal static string Percent(ExactRatio? value) => value is null ? "—" : ExactNumbers.Signed(value, 1) + " %";
}
