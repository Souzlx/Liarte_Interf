using System.Numerics;

namespace LIARTE.Modules.Imports.Domain;

/// <summary>Preço por kg de um produto no último mês de uma análise, comparado ao mês anterior.</summary>
/// <param name="Product">Produto e a sua série mensal.</param>
/// <param name="Price">Valor sobre peso do último mês, o mesmo número das outras telas.</param>
/// <param name="Previous">O mesmo no mês anterior.</param>
/// <param name="Change">Variação percentual exata.</param>
/// <param name="Shift">A troca de origem que ajuda a explicar a variação; nula quando não houve.</param>
public sealed record PriceMovement(ProductAnalysis Product, ExactRatio Price, ExactRatio Previous, ExactRatio Change, OriginShift? Shift);

/// <summary>Origem que ganhou ou perdeu boa parte do peso de um produto de um mês para o outro.</summary>
/// <param name="Country">Nome da origem.</param>
/// <param name="PreviousShare">Participação no peso do mês anterior, em porcentagem.</param>
/// <param name="Share">O mesmo no último mês.</param>
public sealed record OriginShift(string Country, ExactRatio PreviousShare, ExactRatio Share);

/// <summary>
/// Produtos cujo preço por kg subiu ou caiu no último mês. Um lote pequeno ou um valor publicado sem peso mudaria o
/// preço sem que o mercado tivesse mudado; esses produtos ficam fora, em vez de aparecerem com um número enganoso.
/// </summary>
public sealed record PriceMovements(IReadOnlyList<PriceMovement> Rises, IReadOnlyList<PriceMovement> Falls)
{
    /// <summary>Peso mínimo em cada um dos dois meses.</summary>
    public const int MinimumKg = 50_000;

    /// <summary>Maior parte do valor, em porcentagem, que pode ter sido publicada sem peso.</summary>
    public const int MaximumUnweighedPercent = 1;

    /// <summary>Parte do peso, em pontos percentuais, que uma origem precisa ganhar ou perder para a troca ser avisada.</summary>
    public const int ShiftPoints = 25;

    public static PriceMovements Of(MarketAnalysis analysis)
    {
        var movements = analysis.Products
            .Where(product => product.Months.Count > 1 && IsComparable(product.Months[^1]) && IsComparable(product.Months[^2]))
            .Select(product => (Product: product, Price: product.Months[^1].UnitPrice, Previous: product.Months[^2].UnitPrice))
            .Select(item => ExactRatio.Change(item.Price, item.Previous) is { } change ? new PriceMovement(item.Product, item.Price!.Value, item.Previous!.Value, change, ShiftOf(item.Product, item.Previous!.Value, change)) : null)
            .OfType<PriceMovement>().ToArray();

        // O que arredonda para 0,0 % não subiu nem caiu.
        return new PriceMovements(
            [.. movements.Where(item => item.Change.RoundScaled(1).Sign > 0).OrderByDescending(item => item.Change).ThenBy(item => item.Product.Code, StringComparer.Ordinal)],
            [.. movements.Where(item => item.Change.RoundScaled(1).Sign < 0).OrderBy(item => item.Change).ThenBy(item => item.Product.Code, StringComparer.Ordinal)]);
    }

    /// <summary>
    /// A maior mudança de peso entre as origens que empurraram o preço no mesmo sentido: uma origem mais cara que a média
    /// que ganhou peso, ou uma mais barata que perdeu, ajuda a explicar uma alta. Se a troca puxou para o outro lado, ela
    /// não explica a variação e não é avisada.
    /// </summary>
    private static OriginShift? ShiftOf(ProductAnalysis product, ExactRatio average, ExactRatio change)
    {
        var (before, now) = (product.Months[^2].Kg, product.Months[^1].Kg);

        // As duas participações sobre o mesmo denominador: o ganho é a diferença entre elas, sem arredondar.
        return product.LatestOrigins
            .Select(origin => (Origin: origin, Gain: (origin.Latest.Kg * before) - (origin.Previous!.Kg * now)))
            .Where(item => BigInteger.Abs(item.Gain) * 100 >= before * now * ShiftPoints)
            .Where(item => (item.Gain.Sign > 0 ? item.Origin.Latest : item.Origin.Previous!).UnitPrice is { } price
                && price.CompareTo(average) * item.Gain.Sign * change.Numerator.Sign > 0)
            .OrderByDescending(item => BigInteger.Abs(item.Gain)).ThenBy(item => item.Origin.Country, StringComparer.Ordinal)
            .Select(item => new OriginShift(item.Origin.Country, ExactRatio.Create(item.Origin.Previous!.Kg * 100, before)!.Value, ExactRatio.Create(item.Origin.Latest.Kg * 100, now)!.Value))
            .FirstOrDefault();
    }

    private static bool IsComparable(Aggregate month) => month.Kg >= MinimumKg && month.UnweighedCents * 100 <= month.ValueCents * MaximumUnweighedPercent;
}
