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

/// <param name="Text">Número sem a unidade, que fica no canto da tabela, ou um nome.</param>
/// <param name="Exact">Valor completo.</param>
/// <param name="Detail">Participação ou preço, quando a célula é um nome.</param>
public sealed record AnswerCell(string Text, string Exact = "", string Detail = "");

/// <param name="Label">Item da linha.</param>
/// <param name="Cells">Uma célula por coluna.</param>
/// <param name="IsTotal">Linha de fechamento.</param>
public sealed record AnswerTableRow(string Label, IReadOnlyList<AnswerCell> Cells, bool IsTotal = false);

/// <param name="Corner">Unidade dos números, ou o nome da lista das linhas.</param>
/// <param name="Columns">Títulos das colunas.</param>
/// <param name="Rows">Linhas, com o total no fim.</param>
/// <param name="HasNames">As colunas trazem nomes, e não números.</param>
/// <param name="IsSingle">Só a primeira coluna é um nome; as outras são os números dele.</param>
/// <param name="ClosesRows">A última coluna fecha cada linha.</param>
public sealed record AnswerTable(string Corner, IReadOnlyList<string> Columns, IReadOnlyList<AnswerTableRow> Rows, bool HasNames = false, bool IsSingle = false, bool ClosesRows = false);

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
    public AnswerTable? Table { get; init; }
    public string Notice { get; init; } = "";

    /// <summary>O que aparece ao lado da conversa; nulo quando não há o que mostrar.</summary>
    public Overview? Overview { get; init; }

    /// <summary>A tela de Importações não tem filtro de combinação: abriria com outro número.</summary>
    public bool CanOpen => Question.Except.Count == 0;
}

/// <summary>Uma resposta com números, um comando reconhecido ou o motivo de não haver nenhum dos dois.</summary>
public sealed record Reply(Answer? Answer, string Message = "")
{
    /// <summary>O que a tela deve fazer depois de mostrar a resposta.</summary>
    public AssistantCommand Command { get; init; }

    /// <summary>A mensagem responde à pergunta, sem números: "o que é CIF?".</summary>
    public bool Informs { get; init; }

    /// <summary>Tela em que se faz o que foi perguntado: "como exporto?". Só abre se o usuário clicar.</summary>
    public AssistantCommand Screen { get; init; }

    /// <summary>Trecho não reconhecido, que o usuário pode ensinar.</summary>
    public string Unknown { get; init; } = "";

    /// <summary>Outro jeito de dizer a pergunta não entendida. Só é respondido se o usuário confirmar.</summary>
    public string Suggestion { get; init; } = "";

    /// <summary>A leitura usou a pergunta anterior e não vale fora desta conversa.</summary>
    public bool Follows { get; init; }

    /// <summary>A pergunta veio com um palavrão: foi respondida, mas não entra nas sugestões.</summary>
    public bool Crossed { get; init; }

    /// <summary>Lições que mudaram a leitura desta pergunta.</summary>
    public IReadOnlyList<Lesson> Used { get; init; } = [];
}
