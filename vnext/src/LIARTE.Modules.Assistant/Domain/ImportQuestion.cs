using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>O que medir. Cada medida corresponde a um campo publicado ou a uma conta exata sobre ele.</summary>
public enum Measure
{
    /// <summary>CIF na base geral; FOB na municipal.</summary>
    Value,
    Fob,
    Freight,
    Insurance,
    Weight,
    Price,
    FobPrice,
    FreightPrice,
    Records,
}

/// <summary>Por que campo separar ou filtrar os registros.</summary>
public enum Dimension
{
    Country,
    Product,
    State,

    /// <summary>URF na base geral; município na municipal.</summary>
    Place,
    Month,
    Year,
    Quarter,
    Semester,

    /// <summary>Divisão do mundo das tabelas oficiais.</summary>
    Continent,

    /// <summary>Região do Brasil.</summary>
    Region,
}

/// <summary>Como foi dito um filtro que não é uma lista simples: "Europa", "sem China".</summary>
/// <param name="Of">O que entra; vazio quando é tudo.</param>
/// <param name="Without">O que sai.</param>
public sealed record Cut(IReadOnlyList<string> Of, IReadOnlyList<string> Without);

/// <summary>Tipo de conta pedida. Lista fechada: uma pergunta fora dela é recusada.</summary>
public enum QuestionKind
{
    Total,
    Ranking,
    Count,
    Share,
    Comparison,
    Evolution,

    /// <summary>Média mensal do período.</summary>
    Average,

    /// <summary>Último mês com registros.</summary>
    Latest,

    /// <summary>Registros da base, do maior para o menor.</summary>
    Records,
}

/// <summary>
/// Pedido fechado de leitura. É tudo o que pode ser pedido à base: quem interpreta a pergunta só preenche
/// estes campos, e as contas ficam em <see cref="Application.ImportOperations"/>.
/// </summary>
public sealed record ImportQuestion
{
    public const int MaximumRows = 20;

    public required QuestionKind Kind { get; init; }
    public required Selection Selection { get; init; }
    public Measure Measure { get; init; }
    public Dimension? By { get; init; }

    /// <summary>Período de referência de uma comparação.</summary>
    public MonthRange? Baseline { get; init; }
    public bool Ascending { get; init; }
    public int Rows { get; init; } = 5;

    /// <summary>"Por ano" lista do mais recente para o mais antigo, e não do maior para o menor.</summary>
    public bool Chronological { get; init; }

    /// <summary>
    /// Nome dos filtros de região ou com exclusão. Os valores que entram na conta estão sempre em
    /// <see cref="Selection"/>, um a um; isto só diz como mostrá-los.
    /// </summary>
    public IReadOnlyDictionary<Dimension, Cut> Cuts { get; init; } = new Dictionary<Dimension, Cut>();

    /// <summary>O que a leitura de uma região precisa avisar.</summary>
    public string RegionNotice { get; init; } = "";

    /// <summary>A pergunta fala em "nós", mas a base é do Brasil inteiro.</summary>
    public bool AsksAboutCompany { get; init; }

    /// <summary>A pergunta fala em fornecedores, mas a fonte só conhece países.</summary>
    public bool AsksAboutSellers { get; init; }

    public ImportQuestion Validated()
    {
        if (!Enum.IsDefined(Kind) || !Enum.IsDefined(Measure) || (By is { } by && !Enum.IsDefined(by)) || Rows is < 1 or > MaximumRows)
        {
            throw new ArgumentException("Pedido inválido.");
        }

        if (Selection.Base == ImportBase.Municipal && Measure is Measure.Freight or Measure.Insurance or Measure.FreightPrice)
        {
            throw new ArgumentException("A base municipal não publica frete nem seguro.");
        }

        if (Kind is QuestionKind.Ranking or QuestionKind.Count && By is null)
        {
            throw new ArgumentException("Falta dizer o que listar.");
        }

        if (Kind == QuestionKind.Comparison && Baseline is null)
        {
            throw new ArgumentException("Falta o período de referência.");
        }

        return this with { Selection = Selection.Validated() };
    }
}
