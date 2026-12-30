using LIARTE.Modules.Imports.Application;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>Uma medida mês a mês, no painel ao lado da conversa.</summary>
/// <param name="Title">Nome da medida.</param>
/// <param name="Points">Um ponto por mês; sem valor calculável, o mês fica vazio.</param>
public sealed record OverviewSeries(string Title, IReadOnlyList<AnswerPoint> Points);

/// <summary>
/// O que acompanha uma resposta no painel ao lado da conversa: o mesmo recorte, na mesma revisão, com o que a resposta ainda não mostra.
/// </summary>
public sealed record Overview
{
    /// <summary>Além disso a lista é cortada: ninguém lê centenas de municípios em um painel.</summary>
    public const int MaximumRows = 50;

    /// <summary>De que se fala, sem o período: "Acetona · China".</summary>
    public required string Title { get; init; }
    public required string Period { get; init; }

    /// <summary>Os meses perguntados, quando os gráficos mostram mais do que eles.</summary>
    public MonthRange? Focus { get; init; }

    /// <summary>Valor ou peso; nulo quando a resposta já traz esse gráfico.</summary>
    public OverviewSeries? Amounts { get; init; }

    /// <summary>Preço por quilo; nulo quando a resposta já traz esse gráfico.</summary>
    public OverviewSeries? Prices { get; init; }

    public string ListTitle { get; init; } = "";

    /// <summary>O que a lista conta, no meio de uma frase: "origens".</summary>
    public string Noun { get; init; } = "";
    public IReadOnlyList<AnswerRow> Rows { get; init; } = [];

    /// <summary>Quantos existem, mesmo os que não estão em <see cref="Rows"/>.</summary>
    public int Count { get; init; }
}
