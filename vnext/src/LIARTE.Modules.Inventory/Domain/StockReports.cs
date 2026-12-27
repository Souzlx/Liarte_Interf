using System.Numerics;

namespace LIARTE.Modules.Inventory.Domain;

/// <summary>O que pode ser comparado entre dois meses.</summary>
public enum MeasureKind
{
    Cost,
    Quantity,
    Sales,
}

/// <summary>O que comparar. Quantidade e vendas são sempre de uma única unidade.</summary>
public sealed record Measure(MeasureKind Kind, string Unit = "");

/// <summary>O que falta para dois períodos serem comparáveis.</summary>
public enum HistoryGap
{
    /// <summary>Sem fechamento ou sem vendas observadas.</summary>
    Missing,

    /// <summary>O mês ainda não terminou, ou começou antes da primeira venda da base.</summary>
    Partial,

    /// <summary>As vendas não têm armazém.</summary>
    Warehouse,
}

/// <summary>Motivo pelo qual dois períodos não podem ser comparados.</summary>
public sealed record HistoryIssue(HistoryGap Gap, IReadOnlyList<Month> Months);

/// <summary>Parte da variação e quantos registros a formam.</summary>
public readonly record struct ComparisonPart(BigInteger Change, int Count)
{
    public ComparisonPart Plus(BigInteger change) => new(Change + change, Count + 1);
}

/// <summary>Valor nulo significa sem registro no mês, não zero.</summary>
public sealed record ComparisonRow(string Key, string Name, BigInteger? Before, BigInteger? After, BigInteger Change);

/// <param name="Start">Mês de partida.</param>
/// <param name="End">Mês comparado.</param>
/// <param name="Measure">Medida, em centavos ou milionésimos.</param>
/// <param name="Before">Total do primeiro mês.</param>
/// <param name="After">Total do segundo mês.</param>
/// <param name="Issue">Preenchido quando a comparação não é possível.</param>
/// <param name="Matched">Registros presentes nos dois meses.</param>
/// <param name="Added">Registros só do segundo mês.</param>
/// <param name="Missing">Registros só do primeiro mês; variação com sinal trocado.</param>
/// <param name="Products">Variação por produto.</param>
/// <param name="Branches">Variação por filial.</param>
public sealed record Comparison(
    Month Start, Month End, Measure Measure, BigInteger? Before, BigInteger? After, HistoryIssue? Issue,
    ComparisonPart Matched, ComparisonPart Added, ComparisonPart Missing, IReadOnlyList<ComparisonRow> Products, IReadOnlyList<ComparisonRow> Branches)
{
    public BigInteger? Change => Issue is null ? After - Before : null;

    public ExactRatio? Percentage => Change is { } change && Before is { Sign: > 0 } before ? ExactRatio.Create(change * 100, before) : null;
}

/// <summary>Direção das vendas entre a janela atual e a anterior.</summary>
public enum SalesTrend
{
    Unknown,
    Up,
    Down,
    Stable,

    /// <summary>Vendeu agora e não na janela anterior.</summary>
    Resumed,
    NoSales,

    /// <summary>Devoluções maiores que as vendas em uma das janelas.</summary>
    Negative,
}

/// <summary>Posições do produto nos fechamentos finais das duas janelas.</summary>
public sealed record StockPairs(BigInteger Change, int Matched, int Added, int Missing);

/// <param name="Product">Cadastro.</param>
/// <param name="Unit">Unidade; um produto com duas unidades tem duas linhas.</param>
/// <param name="Previous">Venda líquida da janela anterior.</param>
/// <param name="Sold">Venda líquida da janela recente.</param>
/// <param name="Percentage">Variação; exige venda anterior positiva.</param>
/// <param name="Trend">Leitura da variação.</param>
/// <param name="Stock">Saldo no fechamento final da janela recente.</param>
/// <param name="Cost">Custo desse saldo, em centavos.</param>
/// <param name="Turnover">Mediana do giro informado pela fonte.</param>
/// <param name="TurnoverPositions">Posições que entraram na mediana.</param>
/// <param name="Coverage">Dias de saldo no ritmo da janela recente.</param>
/// <param name="PositiveMonths">Meses da janela recente com venda líquida positiva.</param>
/// <param name="Pairs">Mudança do saldo nas posições comparáveis.</param>
public sealed record ProductPerformance(
    Product Product, string Unit, BigInteger? Previous, BigInteger? Sold, ExactRatio? Percentage, SalesTrend Trend, BigInteger? Stock, BigInteger? Cost,
    ExactRatio? Turnover, int TurnoverPositions, ExactRatio? Coverage, int? PositiveMonths, StockPairs? Pairs)
{
    public BigInteger? Change => Sold - Previous;

    /// <summary>Não vendeu em nenhuma das janelas e não tem saldo conhecido.</summary>
    public bool IsIdle => Previous is null or { IsZero: true } && Sold is null or { IsZero: true } && Stock is null or { IsZero: true };
}

/// <summary>Desempenho de vendas dos produtos em uma janela, comparada à imediatamente anterior.</summary>
public sealed record PerformanceReport(int Window, MonthRange Previous, MonthRange Target, HistoryIssue? Issue, IReadOnlyList<ProductPerformance> Rows)
{
    public static readonly IReadOnlyList<int> Windows = [1, 3, 6];
}

/// <summary>Um mês de um produto; nulo quando não há registro ou observação.</summary>
public sealed record ProductMonth(Month Month, BigInteger? Sales, BigInteger? Quantity, BigInteger? Cost, bool SalesPartial, bool StockPartial);
