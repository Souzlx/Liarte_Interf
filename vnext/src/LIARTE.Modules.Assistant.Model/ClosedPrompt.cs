using System.Text;

namespace LIARTE.Modules.Assistant.Model;

/// <summary>Uma escolha entre rótulos fechados: as instruções, com exemplos, e os rótulos aceitos. O modelo não escreve nada além disso.</summary>
/// <param name="File">Onde guardar as instruções já processadas.</param>
/// <param name="Opening">A parte que não muda, processada uma vez e guardada.</param>
/// <param name="Labels">Rótulos, cada um com um começo diferente.</param>
internal sealed record ClosedPrompt(string File, string Opening, IReadOnlyList<string> Labels)
{
    /// <summary>Os sinais do formato saem da frase, para ela não se passar por instrução.</summary>
    public static string For(string said) =>
        Ask(new StringBuilder(), said.Replace("<|", "", StringComparison.Ordinal).Replace("|>", "", StringComparison.Ordinal).ReplaceLineEndings(" ")).ToString();

    public static string Write(string instruction, IEnumerable<(string Said, string Label)> samples)
    {
        var prompt = new StringBuilder("<|im_start|>system\n").Append(instruction.ReplaceLineEndings("\n")).Append("<|im_end|>\n");
        foreach (var (said, label) in samples)
        {
            Ask(prompt, said).Append(label).Append("<|im_end|>\n");
        }

        return prompt.ToString();
    }

    /// <summary>Formato de conversa ChatML, com o raciocínio já encerrado: a resposta começa direto pelo rótulo.</summary>
    private static StringBuilder Ask(StringBuilder prompt, string said) =>
        prompt.Append("<|im_start|>user\n").Append(said).Append("<|im_end|>\n<|im_start|>assistant\n<think>\n\n</think>\n\n");
}
