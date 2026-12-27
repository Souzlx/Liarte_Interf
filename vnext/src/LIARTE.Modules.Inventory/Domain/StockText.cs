namespace LIARTE.Modules.Inventory.Domain;

/// <summary>Nomes das classificações, iguais na tela e nos arquivos.</summary>
public static class StockText
{
    public static string Of(AbcClass value) => value == AbcClass.None ? "Sem capital" : "Classe " + value;

    public static string Of(SaleRecency value) => value switch
    {
        SaleRecency.Within30Days => "Até 30 dias",
        SaleRecency.Within90Days => "31 a 90 dias",
        SaleRecency.Over90Days => "Mais de 90 dias",
        _ => "Sem venda registrada",
    };

    public static string Of(HistoryIssue issue) => issue.Gap switch
    {
        HistoryGap.Warehouse => "As vendas não têm armazém",
        HistoryGap.Partial => $"{Names(issue.Months)}: mês incompleto",
        _ => $"Sem dados em {Names(issue.Months)}",
    };

    public static string Unit(string unit) => unit switch { "L" => "L", "M2" => "m²", "M3" => "m³", _ => unit.ToLowerInvariant() };

    private static string Names(IReadOnlyList<Month> months) => string.Join(" e ", months.Select(month => month.ShortLabel));

    public static string Of(BalanceSign value) => value switch
    {
        BalanceSign.Positive => "Com saldo",
        BalanceSign.Zero => "Saldo zerado",
        _ => "Saldo negativo",
    };
}
