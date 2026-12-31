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

/// <summary>Combinação que sai da conta: "sem a acetona da China". Lista vazia não restringe aquela dimensão.</summary>
/// <param name="Label">Como mostrar, no recorte.</param>
public sealed record Exclusion(
    IReadOnlyList<string> Codes, IReadOnlyList<string> Countries, IReadOnlyList<string> States, IReadOnlyList<string> Places, string Label)
{
    /// <summary>O recorte inteiro está dentro da exclusão.</summary>
    public bool Covers(Selection selection) =>
        Holds(Codes, selection.Codes) && Holds(Countries, selection.Countries) && Holds(States, selection.States) && Holds(Places, selection.Places);

    /// <summary>A parte da exclusão que está no recorte; nula quando não há nada em comum.</summary>
    public Selection? Within(Selection selection)
    {
        IReadOnlyList<string>?[] parts = [Meet(Codes, selection.Codes), Meet(Countries, selection.Countries), Meet(States, selection.States), Meet(Places, selection.Places)];
        return parts.Contains(null) ? null : selection with { Codes = parts[0]!, Countries = parts[1]!, States = parts[2]!, Places = parts[3]! };
    }

    private static bool Holds(IReadOnlyList<string> own, IReadOnlyList<string> chosen) =>
        own.Count == 0 || (chosen.Count > 0 && !chosen.Except(own, StringComparer.Ordinal).Any());

    private static IReadOnlyList<string>? Meet(IReadOnlyList<string> own, IReadOnlyList<string> chosen)
    {
        if (own.Count == 0 || chosen.Count == 0)
        {
            return own.Count == 0 ? chosen : own;
        }

        string[] both = [.. own.Intersect(chosen, StringComparer.Ordinal)];
        return both.Length == 0 ? null : both;
    }
}

/// <summary>Quais variações interessam: "em que meses caiu" pede só as quedas.</summary>
public enum Turn
{
    Any,
    Rise,
    Fall,
}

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

    /// <summary>Último mês com registros, ou o primeiro, com <see cref="ImportQuestion.Ascending"/>.</summary>
    Latest,

    /// <summary>Quem aparece num período e não no de referência; com <see cref="ImportQuestion.Ascending"/>, quem deixou de aparecer.</summary>
    Turnover,

    /// <summary>Registros da base, do maior para o menor.</summary>
    Records,

    /// <summary>Cada mês, trimestre, semestre ou ano contra o anterior.</summary>
    Steps,

    /// <summary>Duas listas cruzadas: "por país e por porto".</summary>
    Cross,

    /// <summary>Os primeiros de uma lista em cada item de outra: "o principal país de cada porto".</summary>
    Leaders,
}

/// <summary>
/// Pedido fechado de leitura. É tudo o que pode ser pedido à base: quem interpreta a pergunta só preenche
/// estes campos, e as contas ficam em <see cref="Application.ImportOperations"/>.
/// </summary>
public sealed record ImportQuestion
{
    public const int MaximumRows = 20;

    /// <summary>Quantos cabem lado a lado em cada linha.</summary>
    public const int MaximumLeaders = 5;

    public required QuestionKind Kind { get; init; }
    public required Selection Selection { get; init; }
    public Measure Measure { get; init; }

    /// <summary>Os outros números pedidos juntos: em "valor e peso por país", o peso.</summary>
    public IReadOnlyList<Measure> Also { get; init; } = [];
    public Dimension? By { get; init; }

    /// <summary>Segunda lista de um cruzamento; em <see cref="QuestionKind.Leaders"/>, a do "de cada".</summary>
    public Dimension? Across { get; init; }

    public Turn Turn { get; init; }

    /// <summary>Combinações fora da conta. As exclusões de uma dimensão só já saem de <see cref="Selection"/>.</summary>
    public IReadOnlyList<Exclusion> Except { get; init; } = [];

    /// <summary>Período de referência de uma comparação. Numa participação, só quando se pergunta se ela mudou.</summary>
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

    /// <summary>O recorte da pergunta anterior da mesma conversa, para "qual a diferença?" e "soma os dois".</summary>
    public Selection? Before { get; init; }

    public ImportQuestion Validated()
    {
        if (!Enum.IsDefined(Kind) || !Enum.IsDefined(Measure) || (By is { } by && !Enum.IsDefined(by)) || Rows is < 1 or > MaximumRows)
        {
            throw new ArgumentException("Pedido inválido.");
        }

        if (Selection.Base == ImportBase.Municipal && Also.Prepend(Measure).Any(measure => measure is Measure.Freight or Measure.Insurance or Measure.FreightPrice))
        {
            throw new ArgumentException("A base municipal não publica frete nem seguro.");
        }

        if (Kind is QuestionKind.Ranking or QuestionKind.Count or QuestionKind.Turnover && By is null)
        {
            throw new ArgumentException("Falta dizer o que listar.");
        }

        // Um registro já mostra o valor e o peso.
        if (Also.Count > 0 && Kind is not (QuestionKind.Total or QuestionKind.Latest or QuestionKind.Ranking)
            && !(Kind == QuestionKind.Records && Also.Prepend(Measure).All(measure => measure is Measure.Value or Measure.Weight)))
        {
            throw new ArgumentException("Esta conta sai com um número de cada vez: valor, peso ou preço.");
        }

        if (Kind == QuestionKind.Steps ? !IsTime(By) : Kind is QuestionKind.Cross or QuestionKind.Leaders && (By is null || Across is null || By == Across))
        {
            throw new ArgumentException("Falta dizer o que listar.");
        }

        if (Kind == QuestionKind.Records && Except.Count > 0)
        {
            throw new ArgumentException("Não listo registros com essa exclusão. Exclua a origem ou o produto.");
        }

        if (Kind is QuestionKind.Comparison or QuestionKind.Turnover && Baseline is null)
        {
            throw new ArgumentException("Falta o período de referência.");
        }

        return this with { Selection = Selection.Validated() };
    }

    public static bool IsPrice(Measure measure) => measure is Measure.Price or Measure.FobPrice or Measure.FreightPrice;

    public static bool IsTime(Dimension? by) => by is Dimension.Month or Dimension.Year or Dimension.Quarter or Dimension.Semester;
}
