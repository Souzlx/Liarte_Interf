namespace LIARTE.Modules.Imports.Domain;

/// <summary>Coluna que ordena os registros.</summary>
public enum SortColumn
{
    Period,
    Product,
    Code,
    State,
    Country,
    Place,
    Fob,
    Freight,
    Insurance,
    Cif,
    Weight,
    UnitPrice,
}

/// <summary>Recorte de consulta. Listas vazias não restringem; dimensões diferentes se combinam por "e".</summary>
public sealed record Selection
{
    public const int MaximumValues = 200;
    public static readonly IReadOnlyList<int> PageSizes = [25, 50, 100, 200];

    public required MonthRange Period { get; init; }

    /// <summary>Meses do gráfico quando só um deles foi escolhido em <see cref="Period"/>; nulo quando são os mesmos.</summary>
    public MonthRange? Timeline { get; init; }
    public ImportBase Base { get; init; }
    public IReadOnlyList<string> Codes { get; init; } = [];
    public IReadOnlyList<string> Countries { get; init; } = [];
    public IReadOnlyList<string> States { get; init; } = [];

    /// <summary>URFs na base geral; municípios na municipal.</summary>
    public IReadOnlyList<string> Places { get; init; } = [];

    /// <summary>Restringe apenas a tabela de registros; não altera os indicadores.</summary>
    public string Search { get; init; } = "";
    public SortColumn Sort { get; init; }
    public bool Descending { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 50;

    /// <summary>Período escolhido, com ou sem um mês em destaque.</summary>
    public MonthRange Span => Timeline ?? Period;

    /// <summary>O todo de uma participação: o mesmo recorte sem a restrição de que se fala.</summary>
    public Selection Whole => Countries.Count > 0 ? this with { Countries = [] }
        : States.Count > 0 ? this with { States = [] }
        : Places.Count > 0 ? this with { Places = [] }
        : this with { Codes = [] };

    public bool HasFilters => Codes.Count + Countries.Count + States.Count + Places.Count > 0;

    public Selection Validated()
    {
        var municipal = Base == ImportBase.Municipal;
        if (!Enum.IsDefined(Base) || !Enum.IsDefined(Sort))
        {
            throw new ArgumentException("Base ou coluna de ordenação inválida.");
        }

        if (municipal && Sort is SortColumn.Freight or SortColumn.Insurance or SortColumn.Cif)
        {
            throw new ArgumentException("A base municipal não publica frete, seguro nem CIF.");
        }

        if (Page is < 1 or > 1_000_000 || !PageSizes.Contains(PageSize) || Search.Length > 250)
        {
            throw new ArgumentException("Página, quantidade de linhas ou busca inválida.");
        }

        var length = municipal ? 4 : 8;
        if (Codes.Any(code => code.Length != length || !code.All(char.IsAsciiDigit)))
        {
            throw new ArgumentException("Código inválido para a base selecionada.");
        }

        if (States.Any(state => !SourceLabels.IsStateCode(state)))
        {
            throw new ArgumentException("UF inválida na seleção.");
        }

        if (Timeline is { } timeline && !timeline.Contains(Period))
        {
            throw new ArgumentException("O mês escolhido está fora do período.");
        }

        return this with { Timeline = Timeline == Period ? null : Timeline, Codes = Values(Codes), Countries = Values(Countries), States = Values(States), Places = Values(Places) };
    }

    private static IReadOnlyList<string> Values(IReadOnlyList<string> values)
    {
        if (values.Count > MaximumValues || values.Any(value => string.IsNullOrWhiteSpace(value) || value.Length > 250))
        {
            throw new ArgumentException("Seleção múltipla inválida ou excessiva.");
        }

        return [.. values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }
}
