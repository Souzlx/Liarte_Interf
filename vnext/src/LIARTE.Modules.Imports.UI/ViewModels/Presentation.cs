using System.Numerics;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Design.Controls;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>País no painel Origens do Resumo; um clique filtra por ele.</summary>
/// <param name="Country">Nome do país.</param>
/// <param name="Value">Valor no período.</param>
/// <param name="Share">Parte do valor de todas as origens.</param>
/// <param name="Fraction">Comprimento da barra em relação à maior origem.</param>
/// <param name="IsSelected">Filtro em uso.</param>
/// <param name="IsMuted">Há outro país escolhido.</param>
/// <param name="Tip">Valor completo.</param>
public sealed record OriginShare(string Country, string Value, string Share, double Fraction, bool IsSelected, bool IsMuted, string Tip);

/// <summary>Produto do Resumo; um clique abre a página dele.</summary>
public sealed record ProductRow(string Code, string Name, string Value, string Weight, string Tip);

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
public sealed class ResultPresentation
{

    /// <summary>Abaixo disso o preço por quilo de uma origem não serve de comparação.</summary>
    internal const int RelevantKg = 1000;
    internal const string MixedProducts = "Média do conjunto: mudanças na composição também movem o preço. Escolha um produto para comparar origens.";
    private readonly MarketAnalysis _analysis;
    private readonly MarketAnalysis _timeline;

    public ResultPresentation(ImportQueryResult result)
    {
        Result = result;
        _analysis = result.Analysis;
        _timeline = result.Around.Timeline;
        var total = _analysis.Total;
        var general = _analysis.Base == ImportBase.General;
        ValueName = general ? "CIF" : "FOB";
        Comparison = new ComparisonPresentation(_analysis, result.Previous);
        Band = BuildBand(result, total, general);
        var origins = result.Around.Origins;
        var largest = origins.OriginsByValue.Select(origin => origin.Total.ValueCents).DefaultIfEmpty().Max();
        var chosen = result.Selection.Countries;
        Origins = [.. origins.OriginsByValue.Select(origin => new OriginShare(
            origin.Country, ExactNumbers.CompactMoney(origin.Total.ValueCents), ShareText(origin.Total.ValueCents, origins.Total.ValueCents),
            ExactRatio.Create(origin.Total.ValueCents * 100, largest)?.ToPlotValue() ?? 0, chosen.Contains(origin.Country, StringComparer.Ordinal),
            chosen.Count > 0 && !chosen.Contains(origin.Country, StringComparer.Ordinal), $"{ExactNumbers.Money(origin.Total.ValueCents)} · {ExactNumbers.Format(origin.Total.Kg)} kg"))];
        Products = [.. _analysis.Products.Zip(ProductNames(_analysis.Products), (product, name) => new ProductRow(
            product.Code, name, ExactNumbers.CompactMoney(product.Total.ValueCents), $"{ExactNumbers.Format(product.Total.Kg)} kg", $"{product.Code} · {ExactNumbers.Money(product.Total.ValueCents)}"))];
        Months = [.. _timeline.Months.Reverse().Select(month => new MonthRow(
            month.Month.Label, ExactNumbers.Money(month.Total.ValueCents), ExactNumbers.Format(month.Total.Kg), Price(month.Total.UnitPrice), ExactNumbers.Format(month.Total.Records)))];
        Purchases = BuildPurchases();
        Records = [.. result.Records.Rows.Select(Row)];
        var first = result.Records.Total == 0 ? 0 : ((long)(result.Records.Page - 1) * result.Selection.PageSize) + 1;
        PageSummary = $"{ExactNumbers.Format(first)}–{ExactNumbers.Format(first == 0 ? 0 : first + result.Records.Rows.Count - 1)} de {ExactNumbers.Format(result.Records.Total)} registros";
    }

    public ImportQueryResult Result { get; }
    public string ValueName { get; }
    public string PricePerKg => ValueName + "/kg";

    /// <summary>Os cinco números do alto da tela.</summary>
    public IReadOnlyList<Indicator> Band { get; }
    public ComparisonPresentation Comparison { get; }

    /// <summary>Todas as origens, do maior para o menor valor, também quando há um país escolhido.</summary>
    public IReadOnlyList<OriginShare> Origins { get; }

    /// <summary>Do maior para o menor valor.</summary>
    public IReadOnlyList<ProductRow> Products { get; }
    public IReadOnlyList<MonthRow> Months { get; }
    public IReadOnlyList<Indicator> Purchases { get; }
    public IReadOnlyList<RecordRow> Records { get; }
    public string PageSummary { get; }
    public bool IsEmpty => _analysis.Total.Records == 0;
    public bool HasNoRecords => Records.Count == 0;
    public bool HasCosts => _analysis.Base == ImportBase.General;
    public string Provenance =>
        $"{(Result.Revision.IsSimulated ? "Dados sintéticos" : "Comex Stat")} · publicação de {Result.Revision.Publication.CommonLatest.InlineLabel} · revisão {Result.Revision.Id} · conferida em {Result.Revision.CheckedAt.ToLocalTime():dd/MM/yyyy HH:mm}";

    private Indicator[] BuildBand(ImportQueryResult result, Aggregate total, bool general)
    {
        // Um mês escolhido se compara ao mês anterior; um período, aos mesmos meses do ano anterior.
        var before = result.Around.Before?.Total;
        var isMonth = result.Selection.Period.Count == 1;
        string Detail(ExactRatio? change, string yearly) => !isMonth ? yearly : change is null ? "" : Percent(change) + " no mês";
        string Exact(string exact, string yearly) => string.Join(Environment.NewLine, new[] { exact, isMonth ? yearly : Comparison.PreviousTip }.Where(text => text.Length > 0));
        var share = ExactRatio.Create(total.ValueCents * 100, result.Around.Whole.Total.ValueCents);
        var unweighed = total.UnweighedCents.IsZero ? "" : $"{ExactNumbers.Money(total.UnweighedCents)} sem peso publicado";
        return
        [
            new Indicator($"Valor {ValueName}", ExactNumbers.CompactMoney(total.ValueCents),
                Detail(ExactRatio.Change((ExactRatio)total.ValueCents, before is null ? null : (ExactRatio)before.ValueCents), Comparison.ValueChange), Exact(ExactNumbers.Money(total.ValueCents), Comparison.ValueChange)),
            new Indicator("Peso", $"{ExactNumbers.Format(total.Kg)} kg",
                Detail(ExactRatio.Change((ExactRatio)total.Kg, before is null ? null : (ExactRatio)before.Kg), Comparison.WeightChange), Exact("", Comparison.WeightChange)),
            new Indicator(PricePerKg, Price(total.UnitPrice), Detail(ExactRatio.Change(total.UnitPrice, before?.UnitPrice), Comparison.PriceChange), Exact(unweighed, Comparison.PriceChange)),
            new Indicator("Participação", share is null ? "—" : ShareText(total.ValueCents, result.Around.Whole.Total.ValueCents), "", ShareTip(result.Selection)),
            new Indicator(general ? "Produtos" : "Posições SH4", ExactNumbers.Format(_analysis.Codes.Count)),
        ];
    }

    /// <summary>De que todo a participação faz parte.</summary>
    private static string ShareTip(Selection selection) =>
        selection.Countries.Count > 0 ? "No valor de todas as origens"
        : selection.States.Count > 0 ? "No valor de todos os estados"
        : selection.Places.Count > 0 ? "No valor de todos os locais"
        : "No valor de todos os produtos";

    /// <summary>Dois códigos podem ter o mesmo nome comercial; nesse caso o código os separa.</summary>
    internal static IEnumerable<string> ProductNames(IReadOnlyList<ProductAnalysis> products)
    {
        var repeated = products.GroupBy(product => product.Name, StringComparer.Ordinal).Where(group => group.Skip(1).Any()).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        return products.Select(product => repeated.Contains(product.Name) ? $"{product.Name} ({product.Code})" : product.Name);
    }

    private static readonly IReadOnlyList<MetricOption> GeneralMetrics =
    [
        new(ChartMetric.Value, "Valor CIF"), new(ChartMetric.Price, "CIF/kg"), new(ChartMetric.FobPrice, "FOB/kg"), new(ChartMetric.FreightPrice, "Frete/kg"),
        new(ChartMetric.Weight, "Peso"), new(ChartMetric.Change, "Variação mensal (%)"),
    ];

    private static readonly IReadOnlyList<MetricOption> MunicipalMetrics =
        [new(ChartMetric.Value, "Valor FOB"), new(ChartMetric.Price, "FOB/kg"), new(ChartMetric.Weight, "Peso"), new(ChartMetric.Change, "Variação mensal (%)")];

    public IReadOnlyList<MetricOption> Metrics => HasCosts ? GeneralMetrics : MunicipalMetrics;

    /// <summary>Mês em destaque; nulo quando os números são do período inteiro.</summary>
    public Month? ChosenMonth => Result.Selection is { Timeline: not null, Period.Start: var month } ? month : null;

    public IReadOnlyList<ChartPoint> Series(ChartMetric metric, bool withAverage = false)
    {
        var scale = ScaleOf(metric);
        var decimals = metric switch { ChartMetric.Value or ChartMetric.Weight => scale!.Divisor <= 100 ? 0 : 1, ChartMetric.Change => 1, _ => 3 };
        string Short(ExactRatio? value) => value is not { } known ? ""
            : metric == ChartMetric.Change ? ExactNumbers.Signed(known, 1)
            : scale is null ? ExactNumbers.Format(known, decimals)
            : Scaled(ExactRatio.Create(known.Numerator * (metric == ChartMetric.Value ? 100 : 1), known.Denominator * scale.Divisor)!.Value);

        // Um valor pequeno ao lado de meses grandes não pode aparecer como zero.
        string Scaled(ExactRatio value) => decimals > 0 && value.Numerator.Sign > 0 && value.RoundScaled(decimals).IsZero ? "< 0,1" : ExactNumbers.Format(value, decimals);
        return [.. Values(metric).Select(item => new ChartPoint(
            item.Month.ShortLabel, item.Value?.ToPlotValue(), Text(metric, item.Value), item.Month == ChosenMonth,
            withAverage ? item.Reference?.ToPlotValue() : null, !withAverage || item.Reference is null ? "" : Text(metric, item.Reference), Short(item.Value)))];
    }

    /// <summary>Unidade dos números escritos sobre as colunas.</summary>
    public string UnitOf(ChartMetric metric) => metric switch { ChartMetric.Change => "% sobre o mês anterior", _ => ScaleOf(metric)?.Unit ?? "US$ por kg" };

    private PlotScale? ScaleOf(ChartMetric metric) => metric switch
    {
        ChartMetric.Value => PlotScale.OfMoney(_timeline.Months.Select(month => month.Total.ValueCents)),
        ChartMetric.Weight => PlotScale.OfWeight(_timeline.Months.Select(month => month.Total.Kg)),
        _ => null,
    };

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
        var months = _timeline.Months;
        return [.. months.Select((month, index) => metric == ChartMetric.Change
            ? (month.Month, index == 0 ? null : ExactRatio.Change((ExactRatio)month.Total.ValueCents, (ExactRatio)months[index - 1].Total.ValueCents), (ExactRatio?)null)
            : (month.Month, Select(month.Total, 1),
                month.Rolling is { } rolling && (month.RollingPriceValid || metric is ChartMetric.Value or ChartMetric.Weight) ? Select(rolling, 3) : null))];
    }

    public IReadOnlyList<OriginRow> PurchaseOrigins(OriginOrder order, bool relevantOnly)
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

    /// <summary>"0,0 %" ao lado de um valor pareceria erro; abaixo de meio décimo, o limite informa mais.</summary>
    internal static string ShareText(BigInteger value, BigInteger total) =>
        value > 0 && value * 2000 < total ? "< 0,1 %" : Number(ExactRatio.Create(value * 100, total), 1, " %");

    private static RecordRow Row(ImportRecord record)
    {
        var fact = record.Fact;
        return new RecordRow(
            fact.Month.ShortLabel, record.Product, fact.Code, record.StateCode, record.Country, PlaceName.Of(fact.Place),
            Amount(fact.FobCents), Amount(fact.FreightCents), Amount(fact.InsuranceCents), Amount(record.ValueCents),
            ExactNumbers.Format(fact.Kg), Number(record.UnitPrice, 3), $"{fact.Code} · {fact.Description}\n{fact.Country} · {fact.State} · {fact.Place}", fact.FreightCents is not null);
    }

    private static string Amount(long? cents) => cents is { } value ? Number(ExactRatio.Create(value, 100), 2) : "—";

    internal static string Price(ExactRatio? value) => value is null ? "—" : "US$ " + ExactNumbers.Format(value, 3);

    internal static string Number(ExactRatio? value, int decimals, string suffix = "") => value is null ? "—" : ExactNumbers.Format(value, decimals) + suffix;

    internal static string Percent(ExactRatio? value) => value is null ? "—" : ExactNumbers.Signed(value, 1) + " %";
}
