using System.Globalization;
using System.Numerics;
using LIARTE.Design.Controls;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>Cartão com duas linhas: o período da consulta e os mesmos meses antes dele.</summary>
/// <param name="Title">Medida e unidade do eixo.</param>
/// <param name="Change">Variação do total.</param>
/// <param name="Totals">Os dois totais.</param>
/// <param name="Current">Período da consulta.</param>
/// <param name="Previous">Nome do período anterior.</param>
/// <param name="PreviousPeriod">Meses do período anterior.</param>
/// <param name="PreviousEnd">Último mês do período anterior.</param>
/// <param name="Name">Descrição para o leitor de tela.</param>
/// <param name="Points">Um ponto por mês.</param>
public sealed record ComparisonSeries(
    string Title, string Change, string Totals, string Current, string Previous, string PreviousPeriod, string PreviousEnd, string Name, IReadOnlyList<ChartPoint> Points);

/// <summary>Trecho da barra de concentração. O texto só aparece quando cabe no trecho.</summary>
public sealed record ShareSegment(string Name, string Text, string Tip, bool IsVisible);

/// <summary>Barra de um período, sempre com os mesmos países na mesma ordem e cor.</summary>
/// <param name="Period">Meses da barra.</param>
/// <param name="Widths">Proporções no formato de ColumnsPanel, só dos trechos visíveis.</param>
/// <param name="First">Maior origem do período da consulta.</param>
/// <param name="Second">Segunda maior.</param>
/// <param name="Third">Terceira maior.</param>
/// <param name="Others">Soma das demais.</param>
public sealed record ShareBar(string Period, string Widths, ShareSegment First, ShareSegment Second, ShareSegment Third, ShareSegment Others);

/// <summary>Linha da tabela de concentração; as dicas dizem quais são os países.</summary>
public sealed record ConcentrationRow(string Title, string Current, string Previous, string? CurrentTip, string? PreviousTip);

/// <summary>Preço por kg de uma origem, a variação e a direção mês a mês.</summary>
public sealed record OriginPrice(string Country, string Price, string Previous, string Change, bool IsUp, bool IsDown, IReadOnlyList<double?> Trend, string TrendText);

/// <summary>Comparação com os mesmos meses do ano anterior, concentração e preço por origem do Resumo.</summary>
public sealed class ComparisonPresentation
{
    /// <summary>Abaixo disso o percentual não cabe no trecho da barra; ele continua na dica.</summary>
    private const int MinimumLabelPercent = 14;
    private const int ShortPriceList = 6;

    private readonly MarketAnalysis _current;
    private readonly MarketAnalysis? _previous;

    public ComparisonPresentation(MarketAnalysis current, MarketAnalysis? previous)
    {
        _current = current;
        _previous = previous;
        var isYear = current.Months.Count <= 12;
        PreviousName = isYear ? "Ano anterior" : "Período anterior";
        Suffix = isYear ? "sobre o ano anterior" : "sobre o período anterior";
        CurrentPeriod = PeriodOf(current);
        PreviousPeriod = previous is null ? "" : PeriodOf(previous);
        MissingTip = previous is null ? "A base não tem os mesmos meses do ano anterior." : null;

        ValueChange = Versus(ExactRatio.Change((ExactRatio)current.Total.ValueCents, Ratio(previous?.Total.ValueCents)));
        WeightChange = Versus(ExactRatio.Change((ExactRatio)current.Total.Kg, Ratio(previous?.Total.Kg)));
        PriceChange = Versus(ExactRatio.Change(current.Total.UnitPrice, previous?.Total.UnitPrice));
        if (previous is not null && current.Months.Count > 1)
        {
            var name = current.Base == ImportBase.General ? "Valor CIF" : "Valor FOB";
            Value = Series(name, previous, total => total.ValueCents, ExactNumbers.CompactMoney, 100, "US$ bilhões", "US$ milhões", "US$ mil", "US$");
            Weight = Series("Peso", previous, total => total.Kg, ExactNumbers.CompactWeight, 1, "milhões de toneladas", "mil toneladas", "toneladas", "kg");
        }

        var concentration = Concentration.Of(current);
        HasConcentration = concentration is not null && current.Origins.Count > 1;
        if (HasConcentration)
        {
            var before = previous is null ? null : Concentration.Of(previous);
            Bars = before is null ? [Bar(current, concentration!.Leaders)] : [Bar(current, concentration!.Leaders), Bar(previous!, concentration.Leaders)];
            Concentrations =
            [
                new("Maior origem", Percent(concentration.Largest), Percent(before?.Largest), concentration.Leaders[0], before?.Leaders[0]),
                new(before is null ? "Três maiores origens" : isYear ? "Três maiores de cada ano" : "Três maiores de cada período", Percent(concentration.TopThree), Percent(before?.TopThree), string.Join(", ", concentration.Leaders), before is null ? null : string.Join(", ", before.Leaders)),
                new("Origens que somam 80 %", ExactNumbers.Format(concentration.ForMost), before is null ? "—" : ExactNumbers.Format(before.ForMost), null, null),
            ];
        }

        AllPrices = BuildPrices();

        // Uma amostra de poucos quilos tem preço, mas não de mercado: fica só na lista completa.
        var relevant = current.OriginsByValue.Zip(AllPrices).Where(pair => pair.First.Total.Kg >= ResultPresentation.RelevantKg).Select(pair => pair.Second).ToArray();
        MainPrices = [.. (relevant.Length > 0 ? relevant : AllPrices).Take(ShortPriceList)];
    }

    public string CurrentPeriod { get; }
    public string PreviousPeriod { get; }
    public string PreviousName { get; }

    /// <summary>Por que a coluna do ano anterior está vazia; nulo quando há comparação.</summary>
    public string? MissingTip { get; }

    /// <summary>Variações para os cartões do topo; vazias quando não há base de comparação.</summary>
    public string ValueChange { get; }
    public string WeightChange { get; }
    public string PriceChange { get; }

    /// <summary>Nulos sem cobertura do período anterior ou com um só mês, caso em que o topo já compara os dois.</summary>
    public ComparisonSeries? Value { get; }
    public ComparisonSeries? Weight { get; }
    public bool HasSeries => Value is not null;

    public bool HasConcentration { get; }
    public IReadOnlyList<ShareBar> Bars { get; } = [];
    public IReadOnlyList<ConcentrationRow> Concentrations { get; } = [];

    public string PriceTitle => "Preço por origem, em US$/kg";

    /// <summary>Com mais de um produto, a mistura também move o preço.</summary>
    public string? PriceTip => _current.Codes.Count > 1 ? ResultPresentation.MixedProducts : null;
    public string PriceName => _current.Base == ImportBase.General ? "CIF/kg" : "FOB/kg";
    public string TrendName => _current.Months.Count == 1 ? "1 mês" : $"{_current.Months.Count} meses";
    public IReadOnlyList<OriginPrice> AllPrices { get; }

    /// <summary>As de maior valor com volume que permite comparar; todas, quando nenhuma tem.</summary>
    public IReadOnlyList<OriginPrice> MainPrices { get; }
    public bool HasOtherPrices => AllPrices.Count > MainPrices.Count;

    private string Suffix { get; }

    private static string PeriodOf(MarketAnalysis analysis) => new MonthRange(analysis.Months[0].Month, analysis.Months[^1].Month).ShortLabel;

    private static ExactRatio? Ratio(BigInteger? value) => value is { } number ? (ExactRatio)number : null;

    private static string Percent(ExactRatio? value) => ResultPresentation.Number(value, 1, " %");

    private string Versus(ExactRatio? change) => change is null ? "" : $"{ResultPresentation.Percent(change)} {Suffix}";

    private ComparisonSeries Series(
        string name, MarketAnalysis previous, Func<Aggregate, BigInteger> measure, Func<BigInteger, string> text, int scale, params string[] units)
    {
        var now = _current.Months.Select(month => measure(month.Total)).ToArray();
        var before = previous.Months.Select(month => measure(month.Total)).ToArray();

        // Os dois períodos usam a mesma unidade, escolhida pelo maior mês.
        var maximum = now.Concat(before).Max();
        var divisor = new BigInteger(1_000_000_000) * scale;
        var unit = 0;
        while (unit < units.Length - 1 && maximum < divisor)
        {
            divisor /= 1000;
            unit++;
        }

        var points = now.Select((value, index) =>
        {
            var change = ExactRatio.Change((ExactRatio)value, (ExactRatio)before[index]);
            return new ChartPoint(
                _current.Months[index].Month.ShortLabel, ExactRatio.Create(value, divisor)?.ToPlotValue(), text(value), index == now.Length - 1,
                ExactRatio.Create(before[index], divisor)?.ToPlotValue(),
                $"{previous.Months[index].Month.ShortLabel}, {text(before[index])}{(change is null ? "" : $" · {ResultPresentation.Percent(change)}")}");
        });
        return new ComparisonSeries(
            $"{name}, em {units[unit]}",
            ResultPresentation.Percent(ExactRatio.Change((ExactRatio)measure(_current.Total), (ExactRatio)measure(previous.Total))),
            $"{text(measure(_current.Total))}, contra {text(measure(previous.Total))}",
            CurrentPeriod, PreviousName, PreviousPeriod, previous.Months[^1].Month.ShortLabel,
            $"{name} por mês, {CurrentPeriod} comparado a {PreviousPeriod}", [.. points]);
    }

    private static ShareBar Bar(MarketAnalysis analysis, IReadOnlyList<string> leaders)
    {
        var total = analysis.Total.ValueCents;
        var byCountry = analysis.Origins.ToDictionary(origin => origin.Country, origin => origin.Total.ValueCents, StringComparer.Ordinal);
        var values = Enumerable.Range(0, 3).Select(index => index < leaders.Count ? byCountry.GetValueOrDefault(leaders[index]) : BigInteger.Zero).ToList();
        values.Add(total - values.Aggregate(BigInteger.Zero, (sum, value) => sum + value));
        ShareSegment Segment(int index)
        {
            var name = index < 3 ? leaders.ElementAtOrDefault(index) ?? "" : "Demais";
            var share = ResultPresentation.ShareText(values[index], total);
            return new ShareSegment(name, values[index] * 100 >= total * MinimumLabelPercent ? share : "", $"{name}: {share} · {ExactNumbers.CompactMoney(values[index])}", !values[index].IsZero);
        }

        return new ShareBar(
            PeriodOf(analysis), string.Join(',', values.Where(value => !value.IsZero).Select(value => value.ToString(CultureInfo.InvariantCulture) + "*")),
            Segment(0), Segment(1), Segment(2), Segment(3));
    }

    private OriginPrice[] BuildPrices()
    {
        var before = _previous?.Origins.ToDictionary(origin => origin.Country, StringComparer.Ordinal) ?? [];
        return [.. _current.OriginsByValue.Select(origin =>
        {
            var last = before.GetValueOrDefault(origin.Country)?.Total.UnitPrice;
            var change = ExactRatio.Change(origin.Total.UnitPrice, last);
            var direction = change?.RoundScaled(1).Sign ?? 0;
            var priced = origin.Months.Select((month, index) => (_current.Months[index].Month, Price: month.UnitPrice)).Where(item => item.Price is not null).ToArray();
            var trend = priced.Length == 0 ? $"{PriceName}: sem peso publicado" : string.Join(" · ", new[] { priced[0], priced[^1] }.Distinct().Select(item => $"{item.Month.ShortLabel}: {ResultPresentation.Number(item.Price, 3)}"));
            return new OriginPrice(
                origin.Country, ResultPresentation.Number(origin.Total.UnitPrice, 3), ResultPresentation.Number(last, 3), ResultPresentation.Percent(change),
                direction > 0, direction < 0, [.. origin.Months.Select(month => month.UnitPrice?.ToPlotValue())], trend);
        })];
    }
}
