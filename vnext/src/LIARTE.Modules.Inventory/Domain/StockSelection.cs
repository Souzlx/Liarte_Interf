namespace LIARTE.Modules.Inventory.Domain;

/// <summary>Classe do produto na curva ABC, pelo capital em estoque.</summary>
public enum AbcClass
{
    /// <summary>Produto sem capital positivo.</summary>
    None,
    A,
    B,
    C,
}

/// <summary>Faixa de dias desde a última venda.</summary>
public enum SaleRecency
{
    Within30Days,
    Within90Days,
    Over90Days,
    NoSale,
}

/// <summary>Sinal do saldo. Saldo negativo é mostrado como está na base, sem correção.</summary>
public enum BalanceSign
{
    Positive,
    Zero,
    Negative,
}

/// <summary>Recorte da consulta. Lista vazia significa todos; valores da mesma lista são alternativas.</summary>
public sealed record StockSelection(MonthRange Period)
{
    public IReadOnlyList<string> Products { get; init; } = [];
    public IReadOnlyList<string> Groups { get; init; } = [];
    public IReadOnlyList<string> Kinds { get; init; } = [];
    public IReadOnlyList<string> Branches { get; init; } = [];
    public IReadOnlyList<string> Warehouses { get; init; } = [];
    public IReadOnlyList<string> Units { get; init; } = [];
    public IReadOnlyList<AbcClass> Classes { get; init; } = [];
    public IReadOnlyList<SaleRecency> Recencies { get; init; } = [];
    public IReadOnlyList<BalanceSign> Signs { get; init; } = [];

    public bool HasFilters => HasSituation || Products.Count + Groups.Count + Kinds.Count + Branches.Count + Warehouses.Count + Units.Count > 0;

    /// <summary>Filtros calculados a partir do saldo atual, que também restringem o histórico às posições escolhidas.</summary>
    public bool HasSituation => Classes.Count + Recencies.Count + Signs.Count > 0;

    /// <summary>Doze meses terminando no mês da base.</summary>
    public static StockSelection Default(InventoryData data)
    {
        var coverage = data.Coverage;
        return new(new MonthRange(coverage.Count <= 12 ? coverage.Start : coverage.End.Add(-11), coverage.End));
    }
}

/// <summary>Limites dos alertas, em dias. As comparações são estritas.</summary>
public sealed record AlertPolicy
{
    public const int Minimum = 1;
    public const int Maximum = 3650;
    public static readonly AlertPolicy Default = new(90, 30);

    public AlertPolicy(int staleDays, int coverageDays)
    {
        if (staleDays is < Minimum or > Maximum || coverageDays is < Minimum or > Maximum)
        {
            throw new ArgumentOutOfRangeException(nameof(staleDays), "Use dias inteiros entre 1 e 3650.");
        }

        (StaleDays, CoverageDays) = (staleDays, coverageDays);
    }

    public int StaleDays { get; }
    public int CoverageDays { get; }
}
