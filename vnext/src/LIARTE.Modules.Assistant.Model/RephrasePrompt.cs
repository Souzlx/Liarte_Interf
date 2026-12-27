using System.Text;

namespace LIARTE.Modules.Assistant.Model;

/// <summary>O que é pedido ao modelo e a única forma de resposta que ele pode dar: uma frase curta ou "?".</summary>
internal static class RephrasePrompt
{
    internal const string Unsure = "?";

    /// <summary>Uma linha com letras, números e pontuação simples.</summary>
    public const string Grammar = """
        root ::= "?" | first rest{2,140} "?"?
        first ::= [A-Za-zÀ-ÿ]
        rest ::= [A-Za-zÀ-ÿ0-9 ,.%/-]
        """;

    private const string Instruction = """
        Você reescreve perguntas sobre importações brasileiras em uma frase curta e direta. Você não responde à pergunta.
        Copie os nomes de produtos, países, estados, portos, meses e números exatamente como foram escritos. Nunca acrescente nem troque um deles.
        Medidas: valor, peso, preço, frete, seguro. Listas: por país, por produto, por estado, por porto, mês a mês, por ano. Contas: total, participação, média mensal, variação, comparação, maiores, menores.
        Se a frase não for sobre importações, ou se houver um nome que você não sabe o que é, responda só "?".
        """;

    internal static readonly (string Said, string Written)[] Samples =
    [
        ("tô querendo ter uma noção de quanta acetona a gente anda botando por aqui", "Qual o peso de acetona importado?"),
        ("quem é que tá abastecendo a gente de estireno em 2025", "De onde vem o estireno em 2025?"),
        ("o bolso doeu mais em que mês com o MEK", "Em que mês o preço do MEK foi maior?"),
        ("dá pra desenhar como andou o preço do ciclohexano", "Preço do ciclohexano mês a mês"),
        ("a China abocanha quanto dos acetatos", "Qual a participação da China nos acetatos?"),
        ("qual a capital da França", Unsure),
        ("me vê o preço do zorbital", Unsure),
    ];

    /// <summary>Formato de conversa ChatML, com o raciocínio já encerrado: a resposta começa direto pela frase.</summary>
    public static string For(string question)
    {
        var prompt = new StringBuilder("<|im_start|>system\n").Append(Instruction).Append("<|im_end|>\n");
        foreach (var (said, written) in Samples)
        {
            Ask(prompt, said).Append(written).Append("<|im_end|>\n");
        }

        // Os sinais do formato saem da pergunta para ela não se passar por instrução.
        return Ask(prompt, question.Replace("<|", "", StringComparison.Ordinal).Replace("|>", "", StringComparison.Ordinal).ReplaceLineEndings(" ")).ToString();
    }

    public static string Read(string written)
    {
        var text = written.Trim();
        return text == Unsure ? "" : text;
    }

    private static StringBuilder Ask(StringBuilder prompt, string question) =>
        prompt.Append("<|im_start|>user\n").Append(question).Append("<|im_end|>\n<|im_start|>assistant\n<think>\n\n</think>\n\n");
}
