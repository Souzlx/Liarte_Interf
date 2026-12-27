namespace LIARTE.Modules.Inventory.Domain;

/// <summary>Produto do cadastro.</summary>
public sealed record Product(string Code, string Name, string Group, string Kind, string Unit);

/// <summary>Saldo atual. Quantidade em milionésimos da unidade e custo em centavos de real; ambos podem ser negativos.</summary>
public sealed record Balance(string Product, string Branch, string Warehouse, string Unit, long Quantity, long Cost);

/// <summary>Fechamento mensal. Giro e dias são indicadores da fonte e nunca são somados entre posições.</summary>
public sealed record Closing(string Product, string Branch, string Warehouse, string Unit, Month Month, long Quantity, long Cost, ExactRatio? Turnover, ExactRatio? Days);

/// <summary>Saídas de um dia, sem atribuição a armazém. Devoluções reduzem a quantidade.</summary>
/// <param name="Product">Código.</param>
/// <param name="Branch">Filial.</param>
/// <param name="Unit">Unidade.</param>
/// <param name="Day">Data de emissão.</param>
/// <param name="Quantity">Quantidade líquida, em milionésimos.</param>
/// <param name="Cost">Custo líquido, em centavos.</param>
/// <param name="HadPositive">Houve saída positiva no dia; nulo nas bases antigas, que não informam.</param>
public sealed record Sale(string Product, string Branch, string Unit, DateOnly Day, long Quantity, long Cost, bool? HadPositive)
{
    public bool IsPositive => HadPositive ?? Quantity > 0;
}

/// <summary>Filial ou armazém do cadastro.</summary>
public sealed record Place(string Code, string Name);

/// <summary>Uma base completa e validada. Nunca muda depois de lida.</summary>
public sealed record InventoryData(
    DateOnly AsOf, string SourceName, string SourceHash,
    IReadOnlyList<Product> Products, IReadOnlyList<Balance> Balances, IReadOnlyList<Closing> Closings, IReadOnlyList<Sale> Sales,
    IReadOnlyList<Place> Branches, IReadOnlyList<Place> Warehouses, IReadOnlyList<string> Notes)
{
    public const long Scale = 1_000_000;
    public const string SyntheticPrefix = "sintetica-";

    public bool IsSimulated => SourceName.StartsWith(SyntheticPrefix, StringComparison.Ordinal);

    /// <summary>Do primeiro mês observado até o mês da base.</summary>
    public MonthRange Coverage { get; } = new(
        Closings.Select(closing => closing.Month).Concat(Sales.Select(sale => new Month(sale.Day.Year, sale.Day.Month))).Append(new Month(AsOf.Year, AsOf.Month)).Min(),
        new Month(AsOf.Year, AsOf.Month));
}

/// <summary>A base escolhida não pode ser usada. A mensagem é para o usuário, e a base anterior continua valendo.</summary>
public sealed class InventoryException(string message, Exception? inner = null) : Exception(message, inner);
