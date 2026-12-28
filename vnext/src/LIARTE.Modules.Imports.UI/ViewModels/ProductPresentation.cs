using System.Numerics;
using LIARTE.Design.Controls;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>Origem na página de um produto.</summary>
public sealed record ProductOriginRow(string Country, string Value, string Price, string Change, string Tip);

/// <summary>Porto, aeroporto ou município na página de um produto.</summary>
public sealed record PlaceRow(string Name, string Value, string Share, double Fraction, string Tip);

/// <summary>Página de um produto: preço, comparação com o ano anterior, origens e locais de entrada, todos da mesma consulta.</summary>
public sealed class ProductPresentation
{
    private const int ShortPlaceList = 12;

    public ProductPresentation(ImportQueryResult result)
    {
        Result = result;
        var (now, before) = (result.Analysis, result.Previous);
        var general = now.Base == ImportBase.General;
        var comparison = new ComparisonPresentation(now, before);
        (ValueName, PriceName) = general ? ("CIF", "CIF/kg") : ("FOB", "FOB/kg");
        Code = result.Selection.Codes[0];
        Name = now.Products.Count > 0 ? now.Products[0].Name : ImportCatalog.ProductName(Code, Code);
        Period = result.Selection.Period.ShortLabel;
        PreviousName = comparison.PreviousName;
        PreviousPeriod = comparison.PreviousPeriod;

        var latest = now.Months[^1];
        var monthly = ExactRatio.Change(latest.Total.UnitPrice, now.Months.Count > 1 ? now.Months[^2].Total.UnitPrice : null);
        var cheapest = Cheapest(now);
        var count = now.Months.Count;
        Band =
        [
            new Indicator($"{PriceName} em {latest.Month.Name.ToLowerInvariant()}", ResultPresentation.Price(latest.Total.UnitPrice), monthly is null ? "" : ResultPresentation.Percent(monthly) + " no mês", latest.Month.Label),
            new Indicator($"{PriceName} em {count} {(count == 1 ? "mês" : "meses")}", ResultPresentation.Price(now.Total.UnitPrice), comparison.PriceChange, comparison.PreviousTip),
            new Indicator($"Valor {ValueName}", ExactNumbers.CompactMoney(now.Total.ValueCents), comparison.ValueChange, ExactNumbers.Money(now.Total.ValueCents)),
            new Indicator("Peso", $"{ExactNumbers.Format(now.Total.Kg)} kg", comparison.WeightChange, comparison.PreviousTip),
            new Indicator("Origem mais barata", cheapest?.Country ?? "—", cheapest is null ? "" : ResultPresentation.Price(cheapest.Total.UnitPrice), "Entre as origens com pelo menos 1 % do peso"),
        ];

        Points = [.. now.Months.Select((month, index) =>
        {
            var last = before?.Months[index];
            return new ChartPoint(
                month.Month.ShortLabel, month.Total.UnitPrice?.ToPlotValue(), ResultPresentation.Price(month.Total.UnitPrice), index == count - 1,
                last?.Total.UnitPrice?.ToPlotValue(), last is null ? "" : $"{last.Month.ShortLabel}, {ResultPresentation.Price(last.Total.UnitPrice)}");
        })];
        EndText = ResultPresentation.Number(latest.Total.UnitPrice, 3);

        var old = before?.Origins.ToDictionary(origin => origin.Country, StringComparer.Ordinal) ?? [];
        Origins = [.. now.OriginsByValue.Select(origin => new ProductOriginRow(
            origin.Country, ExactNumbers.CompactMoney(origin.Total.ValueCents), ResultPresentation.Number(origin.Total.UnitPrice, 3),
            ResultPresentation.Percent(ExactRatio.Change(origin.Total.UnitPrice, old.GetValueOrDefault(origin.Country)?.Total.UnitPrice)),
            $"{ExactNumbers.Money(origin.Total.ValueCents)} · {ExactNumbers.Format(origin.Total.Kg)} kg"))];
        PlacesTitle = general ? "Portos e aeroportos" : "Municípios";
        Places = BuildPlaces(now);
    }

    public ImportQueryResult Result { get; }
    public string Code { get; }
    public string Name { get; }
    public string ValueName { get; }
    public string PriceName { get; }
    public string Period { get; }
    public string PreviousName { get; }
    public string PreviousPeriod { get; }
    public IReadOnlyList<Indicator> Band { get; }
    public string ChartTitle => $"{PriceName}, em US$";
    public IReadOnlyList<ChartPoint> Points { get; }

    /// <summary>Preço do último mês, escrito ao lado do ponto.</summary>
    public string EndText { get; }
    public bool HasPrevious => Result.Previous is not null;
    public bool HasRecords => Result.Analysis.Total.Records > 0;
    public IReadOnlyList<ProductOriginRow> Origins { get; }
    public string PlacesTitle { get; }
    public IReadOnlyList<PlaceRow> Places { get; }

    /// <summary>Uma amostra pode ter um preço que não é de mercado: só conta quem trouxe parte relevante do peso, com peso publicado.</summary>
    private static OriginAnalysis? Cheapest(MarketAnalysis analysis) => analysis.Origins
        .Where(origin => origin.Total.UnitPrice is not null && origin.Total.Kg >= ResultPresentation.RelevantKg && origin.Total.Kg * 100 >= analysis.Total.Kg
            && origin.Total.UnweighedCents * 100 <= origin.Total.ValueCents)
        .OrderBy(origin => origin.Total.UnitPrice!.Value).FirstOrDefault();

    private static IReadOnlyList<PlaceRow> BuildPlaces(MarketAnalysis analysis)
    {
        var names = PlaceName.Of(analysis.Places.Select(place => place.Place));
        var total = analysis.Total.ValueCents;
        var largest = analysis.Places.Select(place => place.Total.ValueCents).DefaultIfEmpty().Max();
        PlaceRow Row(string name, BigInteger value, string tip) => new(
            name, ExactNumbers.CompactMoney(value), ResultPresentation.ShareText(value, total), ExactRatio.Create(value * 100, BigInteger.Max(largest, value))?.ToPlotValue() ?? 0, tip);
        var listed = analysis.Places.Count > ShortPlaceList + 1 ? analysis.Places.Take(ShortPlaceList - 1) : analysis.Places;
        var rows = listed.Select(place => Row(names[place.Place], place.Total.ValueCents, $"{place.Place} · {ExactNumbers.Money(place.Total.ValueCents)}")).ToList();
        if (rows.Count < analysis.Places.Count)
        {
            var others = analysis.Places.Skip(rows.Count).Aggregate(BigInteger.Zero, (sum, place) => sum + place.Total.ValueCents);
            rows.Add(Row($"Outros {analysis.Places.Count - rows.Count}", others, ExactNumbers.Money(others)));
        }

        return rows;
    }
}
