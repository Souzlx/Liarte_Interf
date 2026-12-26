using System.Numerics;

namespace LIARTE.Modules.Imports.Domain;

/// <summary>Soma exata de um recorte. Frete e seguro nulos indicam que a base não os publica.</summary>
public sealed record Aggregate(
    BigInteger FobCents, BigInteger? FreightCents, BigInteger? InsuranceCents, BigInteger Kg, long Records, BigInteger UnweighedCents)
{
    /// <summary>CIF na base geral; FOB na municipal.</summary>
    public BigInteger ValueCents => FobCents + (FreightCents ?? 0) + (InsuranceCents ?? 0);
    public ExactRatio? UnitPrice => ExactRatio.Create(ValueCents, 100 * Kg);
    public ExactRatio? FobPerKg => ExactRatio.Create(FobCents, 100 * Kg);
    public ExactRatio? FreightPerKg => FreightCents is { } freight ? ExactRatio.Create(freight, 100 * Kg) : null;
    public ExactRatio? FreightShare => FreightCents is { } freight ? ExactRatio.Create(freight * 100, ValueCents) : null;

    public static Aggregate Empty(ImportBase importBase) =>
        importBase == ImportBase.Municipal ? new(0, null, null, 0, 0, 0) : new(0, 0, 0, 0, 0, 0);

    public static Aggregate operator +(Aggregate left, Aggregate right) => new(
        left.FobCents + right.FobCents, left.FreightCents + right.FreightCents, left.InsuranceCents + right.InsuranceCents,
        left.Kg + right.Kg, left.Records + right.Records, left.UnweighedCents + right.UnweighedCents);
}

/// <param name="Rolling">Soma dos três últimos meses do período; nula antes do terceiro mês.</param>
/// <param name="RollingPriceValid">Os três meses têm registros e peso, permitindo comparar o preço.</param>
public sealed record MonthAnalysis(Month Month, Aggregate Total, Aggregate? Rolling, bool RollingPriceValid);

/// <param name="PricedMonths">Meses do período com peso positivo para a origem.</param>
public sealed record OriginAnalysis(string Country, Aggregate Total, Aggregate Latest, Aggregate? Previous, int PricedMonths);

/// <summary>Uma parcela agregada pelo armazenamento. O mesmo mês e país podem aparecer em mais de uma parcela.</summary>
public sealed record AnalysisCell(Month Month, string Country, Aggregate Total);

/// <summary>Classificação presente no recorte e seu nome comercial.</summary>
public sealed record CodeLabel(string Code, string Product);

/// <summary>Indicadores calculados uma única vez para o recorte; não dependem de busca, ordem ou página.</summary>
public sealed record MarketAnalysis(
    ImportBase Base,
    Aggregate Total,
    IReadOnlyList<MonthAnalysis> Months,
    IReadOnlyList<OriginAnalysis> Origins,
    IReadOnlyList<string> Codes,
    ExactRatio? TopThreeShare,
    string ProductLabel)
{
    public static MarketAnalysis Build(MonthRange period, ImportBase importBase, IEnumerable<AnalysisCell> cells, IEnumerable<CodeLabel> labels)
    {
        var empty = Aggregate.Empty(importBase);
        var months = period.Months.ToArray();
        var monthly = new Aggregate[months.Length];
        Array.Fill(monthly, empty);
        var origins = new Dictionary<string, Aggregate[]>(StringComparer.Ordinal);
        var products = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var label in labels)
        {
            products.TryAdd(label.Code, label.Product);
        }

        foreach (var cell in cells)
        {
            var index = cell.Month.Index - period.Start.Index;
            monthly[index] += cell.Total;
            if (!origins.TryGetValue(cell.Country, out var series))
            {
                origins[cell.Country] = series = new Aggregate[months.Length];
                Array.Fill(series, empty);
            }

            series[index] += cell.Total;
        }

        var total = monthly.Aggregate(empty, (sum, item) => sum + item);
        var analyzed = months.Select((month, index) =>
        {
            var window = index >= 2 ? monthly[(index - 2)..(index + 1)] : null;
            return new MonthAnalysis(
                month, monthly[index], window?.Aggregate(empty, (sum, item) => sum + item),
                window is not null && window.All(item => item.Records > 0 && item.Kg > 0));
        }).ToArray();
        var ordered = origins
            .Select(pair => new OriginAnalysis(
                pair.Key, pair.Value.Aggregate(empty, (sum, item) => sum + item), pair.Value[^1],
                pair.Value.Length >= 2 ? pair.Value[^2] : null, pair.Value.Count(item => item.Kg > 0)))
            .OrderByDescending(origin => origin.Total.Kg)
            .ThenByDescending(origin => origin.Total.ValueCents)
            .ThenBy(origin => origin.Country, StringComparer.Ordinal)
            .ToArray();
        var topThree = ordered.Select(origin => origin.Total.ValueCents).OrderDescending().Take(3)
            .Aggregate(BigInteger.Zero, (sum, value) => sum + value);
        return new MarketAnalysis(
            importBase, total, analyzed, ordered, [.. products.Keys], ExactRatio.Create(topThree * 100, total.ValueCents),
            products.Count == 1 ? products.Values.First() : "");
    }
}
