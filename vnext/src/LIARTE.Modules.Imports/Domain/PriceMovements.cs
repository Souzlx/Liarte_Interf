namespace LIARTE.Modules.Imports.Domain;

/// <summary>Preço por kg de um produto no último mês de uma análise, comparado ao mês anterior.</summary>
/// <param name="Product">Produto e a sua série mensal.</param>
/// <param name="Price">Valor sobre peso do último mês, o mesmo número das outras telas.</param>
/// <param name="Previous">O mesmo no mês anterior.</param>
/// <param name="Change">Variação percentual exata.</param>
public sealed record PriceMovement(ProductAnalysis Product, ExactRatio Price, ExactRatio Previous, ExactRatio Change);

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

    public static PriceMovements Of(MarketAnalysis analysis)
    {
        var movements = analysis.Products
            .Where(product => product.Months.Count > 1 && IsComparable(product.Months[^1]) && IsComparable(product.Months[^2]))
            .Select(product => (Product: product, Price: product.Months[^1].UnitPrice, Previous: product.Months[^2].UnitPrice))
            .Select(item => ExactRatio.Change(item.Price, item.Previous) is { } change ? new PriceMovement(item.Product, item.Price!.Value, item.Previous!.Value, change) : null)
            .OfType<PriceMovement>().ToArray();

        // O que arredonda para 0,0 % não subiu nem caiu.
        return new PriceMovements(
            [.. movements.Where(item => item.Change.RoundScaled(1).Sign > 0).OrderByDescending(item => item.Change).ThenBy(item => item.Product.Code, StringComparer.Ordinal)],
            [.. movements.Where(item => item.Change.RoundScaled(1).Sign < 0).OrderBy(item => item.Change).ThenBy(item => item.Product.Code, StringComparer.Ordinal)]);
    }

    private static bool IsComparable(Aggregate month) => month.Kg >= MinimumKg && month.UnweighedCents * 100 <= month.ValueCents * MaximumUnweighedPercent;
}
