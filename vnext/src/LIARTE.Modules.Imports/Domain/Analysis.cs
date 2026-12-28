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

/// <param name="Country">Nome da origem.</param>
/// <param name="Total">Soma do período.</param>
/// <param name="Months">Uma soma por mês do período, na ordem do calendário.</param>
public sealed record OriginAnalysis(string Country, Aggregate Total, IReadOnlyList<Aggregate> Months)
{
    public Aggregate Latest => Months[^1];
    public Aggregate? Previous => Months.Count >= 2 ? Months[^2] : null;

    /// <summary>Meses do período com peso positivo para a origem.</summary>
    public int PricedMonths => Months.Count(month => month.Kg > 0);
}

/// <summary>Uma parcela agregada pelo armazenamento. O mesmo mês e país podem aparecer em mais de uma parcela.</summary>
public sealed record AnalysisCell(Month Month, string Country, Aggregate Total);

/// <summary>Parcela de um produto em um mês. O mesmo código pode aparecer em mais de uma parcela.</summary>
public sealed record ProductCell(Month Month, string Code, string Name, Aggregate Total);

/// <summary>Parcela de uma origem de um produto em um mês. Só os dois últimos meses do período são usados.</summary>
public sealed record ProductOriginCell(Month Month, string Code, string Country, Aggregate Total);

/// <summary>Parcela de um porto, aeroporto ou município no período inteiro.</summary>
public sealed record PlaceCell(string Place, Aggregate Total);

/// <param name="Code">NCM na base geral; SH4 na municipal.</param>
/// <param name="Name">Nome comercial.</param>
/// <param name="Total">Soma do período.</param>
/// <param name="Months">Uma soma por mês do período, na ordem do calendário.</param>
public sealed record ProductAnalysis(string Code, string Name, Aggregate Total, IReadOnlyList<Aggregate> Months)
{
    /// <summary>De onde veio nos dois últimos meses do período. Vazio quando a leitura não separou as origens ou há um só mês.</summary>
    public IReadOnlyList<OriginAnalysis> LatestOrigins { get; init; } = [];
}

/// <summary>Soma do período em um porto, aeroporto ou município, com o nome publicado.</summary>
public sealed record PlaceAnalysis(string Place, Aggregate Total);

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
    /// <summary>Do maior para o menor valor; empates mantêm a ordem por peso.</summary>
    public IReadOnlyList<OriginAnalysis> OriginsByValue { get; } = [.. Origins.OrderByDescending(origin => origin.Total.ValueCents)];

    /// <summary>Do maior para o menor valor. Vazio quando a leitura não separou os produtos.</summary>
    public IReadOnlyList<ProductAnalysis> Products { get; init; } = [];

    /// <summary>Do maior para o menor valor. Vazio quando a leitura não separou os locais.</summary>
    public IReadOnlyList<PlaceAnalysis> Places { get; init; } = [];

    public static MarketAnalysis Build(
        MonthRange period, ImportBase importBase, IEnumerable<AnalysisCell> cells, IEnumerable<CodeLabel> labels,
        IEnumerable<ProductCell>? productCells = null, IEnumerable<PlaceCell>? placeCells = null, IEnumerable<ProductOriginCell>? productOriginCells = null)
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
            .Select(pair => new OriginAnalysis(pair.Key, pair.Value.Aggregate(empty, (sum, item) => sum + item), pair.Value))
            .OrderByDescending(origin => origin.Total.Kg)
            .ThenByDescending(origin => origin.Total.ValueCents)
            .ThenBy(origin => origin.Country, StringComparer.Ordinal)
            .ToArray();
        var topThree = ordered.Select(origin => origin.Total.ValueCents).OrderDescending().Take(3)
            .Aggregate(BigInteger.Zero, (sum, value) => sum + value);
        return new MarketAnalysis(
            importBase, total, analyzed, ordered, [.. products.Keys], ExactRatio.Create(topThree * 100, total.ValueCents),
            products.Count == 1 ? products.Values.First() : "")
        {
            Products = BuildProducts(period, empty, productCells ?? [], productOriginCells ?? []),
            Places = [.. (placeCells ?? []).GroupBy(cell => cell.Place, StringComparer.Ordinal)
                .Select(group => new PlaceAnalysis(group.Key, group.Aggregate(empty, (sum, cell) => sum + cell.Total)))
                .OrderByDescending(place => place.Total.ValueCents).ThenBy(place => place.Place, StringComparer.Ordinal)],
        };
    }

    private static IReadOnlyList<ProductAnalysis> BuildProducts(MonthRange period, Aggregate empty, IEnumerable<ProductCell> cells, IEnumerable<ProductOriginCell> originCells)
    {
        var origins = originCells.Where(cell => period.Count > 1 && cell.Month.Index >= period.End.Index - 1).ToLookup(cell => cell.Code, StringComparer.Ordinal);
        return [.. cells.GroupBy(cell => cell.Code, StringComparer.Ordinal).Select(group =>
        {
            var months = new Aggregate[period.Count];
            Array.Fill(months, empty);
            foreach (var cell in group)
            {
                months[cell.Month.Index - period.Start.Index] += cell.Total;
            }

            // O nome mais recente identifica o código, como nos filtros.
            return new ProductAnalysis(group.Key, group.MaxBy(cell => cell.Month)!.Name, months.Aggregate(empty, (sum, item) => sum + item), months)
            {
                LatestOrigins = [.. origins[group.Key].GroupBy(cell => cell.Country, StringComparer.Ordinal).Select(LatestOrigin)],
            };
        }).OrderByDescending(product => product.Total.ValueCents).ThenBy(product => product.Code, StringComparer.Ordinal)];

        OriginAnalysis LatestOrigin(IGrouping<string, ProductOriginCell> cells)
        {
            Aggregate Sum(int month) => cells.Where(cell => cell.Month.Index == month).Aggregate(empty, (sum, cell) => sum + cell.Total);
            var (previous, latest) = (Sum(period.End.Index - 1), Sum(period.End.Index));
            return new OriginAnalysis(cells.Key, previous + latest, [previous, latest]);
        }
    }
}
