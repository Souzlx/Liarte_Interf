using LIARTE.Modules.Imports.Application;

namespace LIARTE.Modules.Assistant.Domain;

/// <param name="Title">Nome do número.</param>
/// <param name="Value">Forma curta.</param>
/// <param name="Exact">Valor completo.</param>
/// <param name="Detail">Só quando muda a leitura do número.</param>
public sealed record Figure(string Title, string Value, string Exact = "", string Detail = "");

/// <param name="Label">Item da lista.</param>
/// <param name="Value">Valor formatado.</param>
/// <param name="Detail">Participação, variação ou peso.</param>
/// <param name="Percentage">Participação no total; nula quando a medida não se soma.</param>
public sealed record AnswerRow(string Label, string Value, string Detail, ExactRatio? Percentage = null);

/// <summary>Mês sem valor calculável fica nulo, nunca zero.</summary>
public sealed record AnswerPoint(Month Month, ExactRatio? Value, string Text);

/// <summary>Resposta pronta. Todo número foi calculado e escrito pelo LIARTE a partir de uma única revisão.</summary>
public sealed record Answer
{
    public required ImportQuestion Question { get; init; }
    public required RevisionInfo Revision { get; init; }
    public required Figure Headline { get; init; }

    /// <summary>Recorte entendido, sempre visível: é como o usuário confere a interpretação.</summary>
    public required string Scope { get; init; }
    public IReadOnlyList<Figure> Figures { get; init; } = [];
    public IReadOnlyList<AnswerRow> Rows { get; init; } = [];
    public IReadOnlyList<AnswerPoint> Series { get; init; } = [];
    public string Notice { get; init; } = "";
}

/// <summary>Uma resposta com números, um comando reconhecido ou o motivo de não haver nenhum dos dois.</summary>
public sealed record Reply(Answer? Answer, string Message = "")
{
    /// <summary>O que a tela deve fazer depois de mostrar a resposta.</summary>
    public AssistantCommand Command { get; init; }

    /// <summary>Trecho não reconhecido, que o usuário pode ensinar.</summary>
    public string Unknown { get; init; } = "";

    /// <summary>A leitura usou a pergunta anterior e não vale fora desta conversa.</summary>
    public bool Follows { get; init; }

    /// <summary>Lições que mudaram a leitura desta pergunta.</summary>
    public IReadOnlyList<Lesson> Used { get; init; } = [];
}
