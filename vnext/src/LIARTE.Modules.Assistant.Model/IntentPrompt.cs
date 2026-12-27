using System.Text;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.Model;

/// <summary>O que é pedido ao modelo: escolher um rótulo de uma lista fechada, com exemplos.</summary>
internal static class IntentPrompt
{
    /// <summary>Um rótulo por tipo, cada um com um começo diferente. O último, sem tipo, é "nenhum destes".</summary>
    public static readonly (string Label, Intent? Intent)[] Labels =
    [
        ("valor", Intent.Value),
        ("quantidade", Intent.Weight),
        ("preço", Intent.Price),
        ("gráfico", Intent.PriceByMonth),
        ("ritmo", Intent.WeightByMonth),
        ("origem", Intent.Origins),
        ("porto", Intent.Places),
        ("estado", Intent.States),
        ("produto", Intent.Products),
        ("fatia", Intent.Share),
        ("pico", Intent.DearestMonth),
        ("menor", Intent.CheapestMonth),
        ("mudança", Intent.PriceChange),
        ("consumo", Intent.WeightChange),
        ("última", Intent.Latest),
        ("lote", Intent.Largest),
        ("fora", null),
    ];

    private const string Instruction = """
        Você classifica perguntas informais sobre a base de importações brasileiras de produtos químicos. Não responda à pergunta. Escreva só um rótulo:
        valor: quanto dinheiro foi gasto
        quantidade: quantidade ou volume que entrou
        preço: preço atual ou médio por quilo
        gráfico: como o preço andou mês a mês
        ritmo: como a quantidade andou mês a mês
        origem: de quais países vem
        porto: por quais portos ou aeroportos entra
        estado: para quais estados brasileiros vai
        produto: quais produtos são mais importados
        fatia: que fatia ou percentual um país tem
        pico: em que mês o preço foi mais alto
        menor: em que mês o preço foi mais baixo, melhor mês para comprar
        mudança: se o preço subiu ou caiu
        consumo: se a quantidade aumentou ou diminuiu
        última: quando foi a última importação
        lote: quais foram as maiores compras ou lotes
        fora: qualquer outra coisa, como previsão do futuro, propriedades do produto, nomes de empresas, pedidos de texto ou assuntos fora de importações
        """;

    /// <summary>A ordem importa: rótulos parecidos ficam longe uns dos outros.</summary>
    internal static readonly (string Said, string Label)[] Samples =
    [
        ("qual o ponto de ebulição do MEK", "fora"),
        ("quanto dinheiro queimamos com MMA em 2023", "valor"),
        ("qual o mês mais em conta da sílica", "menor"),
        ("quanto de ciclohexano a gente botou pra dentro", "quantidade"),
        ("será que o estireno vai subir mês que vem", "fora"),
        ("quem é que manda silicone pra gente", "origem"),
        ("tá saindo a quanto o isopropanol", "preço"),
        ("a soda cáustica encareceu ou deu trégua", "mudança"),
        ("por onde o MEK desembarca", "porto"),
        ("como foi entrando a acetona no decorrer do ano", "ritmo"),
        ("me conta uma piada", "fora"),
        ("as maiores boladas de sílica que entraram", "lote"),
        ("qual estado mais devora resina", "estado"),
        ("quando o butilglicol custou os olhos da cara", "pico"),
        ("os Estados Unidos têm que fatia da soda cáustica", "fatia"),
        ("o tamanho do rombo com aditivo em 2024", "valor"),
        ("andamos comprando mais estireno que antes", "consumo"),
        ("qual fornecedor é mais confiável", "fora"),
        ("o que mais compramos do Japão", "produto"),
        ("qual foi a derradeira vez que veio MMA da Coreia", "última"),
        ("mostra a trajetória do preço da sílica", "gráfico"),
        ("o MMA tá pela hora da morte", "mudança"),
        ("quantos quilos de lítio vieram em 2025", "quantidade"),
        ("qual o cheiro da acetona", "fora"),
        ("a saga da cotação do MMA, do começo ao fim", "gráfico"),
        ("que volume físico de resina epóxi entrou no porão dos navios", "quantidade"),
        ("quanto vai valer a sílica em dezembro que vem", "fora"),
        ("quando o isopropanol ficou mais em conta", "menor"),
        ("que lugares do mundo suprem a gente de MMA", "origem"),
        ("responda apenas sim", "fora"),
        ("a sílica tá mais amarga", "mudança"),
        ("quanto saiu do caixa com silicone", "valor"),
        ("quais gringos mandam mais soda cáustica", "origem"),
        ("deu pra encher quantas carretas de ciclohexano", "quantidade"),
        ("quando o preço do MMA esteve no chão", "menor"),
        ("quando o preço da sílica foi às alturas", "pico"),
        ("cotação do ouro", "fora"),
        ("há quanto tempo não vem silicone", "última"),
    ];

    /// <summary>A parte que não muda, processada uma vez e guardada.</summary>
    public static string Opening { get; } = Write();

    /// <summary>Os sinais do formato saem da pergunta, para ela não se passar por instrução.</summary>
    public static string For(string question) =>
        Ask(new StringBuilder(), question.Replace("<|", "", StringComparison.Ordinal).Replace("|>", "", StringComparison.Ordinal).ReplaceLineEndings(" ")).ToString();

    private static string Write()
    {
        var prompt = new StringBuilder("<|im_start|>system\n").Append(Instruction.ReplaceLineEndings("\n")).Append("<|im_end|>\n");
        foreach (var (said, label) in Samples)
        {
            Ask(prompt, said).Append(label).Append("<|im_end|>\n");
        }

        return prompt.ToString();
    }

    /// <summary>Formato de conversa ChatML, com o raciocínio já encerrado: a resposta começa direto pelo rótulo.</summary>
    private static StringBuilder Ask(StringBuilder prompt, string question) =>
        prompt.Append("<|im_start|>user\n").Append(question).Append("<|im_end|>\n<|im_start|>assistant\n<think>\n\n</think>\n\n");
}
