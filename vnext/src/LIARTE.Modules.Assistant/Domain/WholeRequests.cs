namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Pedidos gerais que só fazem sentido quando são a mensagem inteira: "me dá um resumo", "como estamos". Cada um vira uma
/// pergunta por extenso, e a resposta mostra o período usado. Com uma palavra a mais, a frase segue como foi escrita.
/// </summary>
public static class WholeRequests
{
    private const string Table = """
        resumo, um resumo, me da um resumo, me de um resumo, faz um resumo geral, resumo geral, quero um resumo, me passa um resumo, visao geral, uma visao geral, me da uma visao geral, me de uma visao geral, panorama, panorama geral, me da um panorama, balanco, balanco geral, numeros gerais, quais os numeros, como estamos, como nos estamos, como a gente esta, como estamos indo, como estamos este ano, situacao atual, qual a situacao => quanto importamos este ano
        como esta o mercado, como esta o mercado hoje, como anda o mercado, como vai o mercado, como esta o mercado agora, como esta o mercado atualmente, como esta o movimento, como andam as coisas no mercado => a importacao aumentou este ano
        novidades, novidade, tem novidade, tem novidades, tem alguma novidade, tem alguma novidade hoje, alguma novidade hoje, o que ha de novo, o que tem de novo, o que temos de novo, quais as novidades de hoje, novidades de hoje => o que mudou
        estamos importando mais, a gente esta importando mais, estamos comprando mais, a gente esta comprando mais, importamos mais => a importacao aumentou
        estamos importando menos, a gente esta importando menos, estamos comprando menos, a gente esta comprando menos, importamos menos => a importacao diminuiu
        isso e caro, e caro, e caro isso, esta muito caro, isso esta caro => esta caro
        isso e barato, e barato, e barato isso, esta muito barato, isso esta barato => esta barato
        os dados sao reais, os dados sao de verdade, esses dados sao reais, esses dados sao de verdade, os numeros sao reais, esses numeros sao reais => posso confiar nos dados
        aumenta a tela, aumente a tela, amplia a tela, amplie a tela, aumenta tudo, deixa a tela maior, deixa tudo maior, diminui a tela, diminua a tela => como aumento a letra
        como faco para pagar menos, como faco pra pagar menos, como pagar menos, como pago menos => como economizar
        telefone do fornecedor, me passa o telefone do fornecedor, qual o telefone do fornecedor, contato do fornecedor, me passa o contato do fornecedor, qual o contato do fornecedor, email do fornecedor, qual o email do fornecedor => qual o cnpj do fornecedor
        fala algo, fale algo, diga algo, diga alguma coisa, me fala alguma coisa, me fala algo, me diz algo, me conta algo, me conta alguma coisa, me conta algo legal, me conte algo legal, me conta algo interessante, curiosidade, uma curiosidade, curiosidades, alguma curiosidade, tem alguma curiosidade => me surpreenda
        total geral, o total geral, quanto deu no total, quanto foi no total, quanto deu tudo, quanto foi tudo, qual o total, qual e o total, soma tudo, some tudo, tudo somado => quanto importamos
        algum pais novo, tem pais novo, tem algum pais novo, algum fornecedor novo, tem fornecedor novo, tem algum fornecedor novo, fornecedores novos, novos fornecedores, paises novos, tem fornecedores novos => quais paises comecaram a vender este ano
        tem algo estranho, tem alguma coisa estranha, algo estranho, alguma coisa estranha, algo fora do normal, tem algo fora do normal, alguma anormalidade, algo diferente, tem algo diferente => o que mudou
        e os outros paises, e os demais paises, quais os outros paises, e o resto dos paises => maiores paises
        os maiores aumentos, quais os maiores aumentos, quais foram os maiores aumentos, maiores aumentos => quais produtos mais subiram
        """;

    private static readonly Dictionary<string, string> Requests = Table.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(line => line.Split(" => ")).SelectMany(parts => parts[0].Split(", ").Select(said => (said, parts[1])))
        .ToDictionary(pair => pair.said, pair => pair.Item2, StringComparer.Ordinal);

    /// <returns>A pergunta por extenso, ou o próprio texto quando não é um desses pedidos.</returns>
    public static string Expand(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Requests.GetValueOrDefault(SmallTalk.Spoken(text), text);
    }
}
