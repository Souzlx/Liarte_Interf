using System.Text.RegularExpressions;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Pedidos gerais que só fazem sentido quando são a mensagem inteira: "me dá um resumo", "como estamos". Cada um vira uma
/// pergunta por extenso, e a resposta mostra o período usado. Com uma palavra a mais, a frase segue como foi escrita.
/// </summary>
public static partial class WholeRequests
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
        isso e o que a nossa empresa importou, isso e o que a minha empresa importou, isso e o que a empresa importou, isso e so da minha empresa, isso e so da nossa empresa, isso e da minha empresa, isso e da nossa empresa, os dados sao da minha empresa, os dados sao da nossa empresa, esses dados sao da minha empresa, esses dados sao da nossa empresa, esses numeros sao da minha empresa, esses numeros sao da nossa empresa, os numeros sao da minha empresa, os numeros sao da nossa empresa, sao importacoes do brasil todo, sao importacoes do brasil inteiro, sao as importacoes do brasil todo, isso e do brasil todo, isso e do brasil inteiro, e do brasil todo, e do brasil inteiro, os dados sao do brasil todo, os dados sao do brasil inteiro, os numeros sao do brasil todo, isso e nosso, isso tudo e nosso, isso tudo e da nossa empresa, essas importacoes sao nossas, essas importacoes sao da nossa empresa, sao so nossas => dadosdequem
        quem esta em primeiro lugar, quem ficou em primeiro lugar, quem esta em primeiro, quem ficou em primeiro, quem e o primeiro, quem lidera, quem esta liderando, quem esta na frente, quem esta no topo, quem e o lider => qual o maior pais
        quem ficou em ultimo, quem ficou em ultimo lugar, quem esta em ultimo, quem esta em ultimo lugar, quem e o ultimo, quem e o lanterna => qual o menor pais
        estamos importando mais ou menos, a gente esta importando mais ou menos, estamos comprando mais ou menos, este ano esta melhor que o passado, esse ano esta melhor que o passado, este ano esta melhor que o ano passado, esse ano esta melhor que o ano passado, este ano esta melhor, esse ano esta melhor, este ano esta pior que o passado, esse ano esta pior que o passado, este ano esta pior que o ano passado, esse ano esta pior que o ano passado, este ano esta pior, esse ano esta pior => a importacao aumentou este ano
        tem algo estranho nos precos, tem alguma coisa estranha nos precos, algo estranho nos precos, algum preco estranho, algum preco fora do normal, algum preco fora do comum, algum produto com preco estranho, algum produto com preco muito fora, algum produto com preco fora do normal, algum produto com o preco muito fora, algum preco muito fora, teve alguma mudanca estranha nos precos => o que mudou nos precos
        teve alguma alta fora do comum, teve alguma alta fora do normal, teve alguma alta estranha, alguma alta fora do comum, alguma alta estranha, teve alguma alta => quais produtos mais subiram
        teve alguma queda fora do comum, teve alguma queda fora do normal, teve alguma queda estranha, alguma queda fora do comum, alguma queda estranha, teve alguma queda => quais produtos mais cairam
        o que tem na base, o que a base tem, que dados tem na base, quais dados tem na base, quais dados voce tem, que dados voce tem, o que voce tem na base, quais informacoes tem na base, quais informacoes voce tem => o que tem em importacoes
        faz um relatorio, faca um relatorio, me faz um relatorio, me faca um relatorio, quero um relatorio, preciso de um relatorio, monta um relatorio, monte um relatorio, faz um relatorio pra mim, faz um relatorio para mim, prepara um relatorio => como exporto
        guarda essa pergunta, guarde essa pergunta, salva essa pergunta, salve essa pergunta, guarda essa resposta, salva essa resposta, salve essa resposta, guarda isso, guarda isso pra mim, guarda isso para mim => como salvo a resposta
        me lembra disso amanha, me lembre disso amanha, me lembra disso, me lembre disso, me lembra amanha, me lembre amanha, me lembra depois, me lembre depois => voce manda lembrete
        conversa nova, nova conversa, quero uma conversa nova, como comeco uma conversa nova, como comeco outra conversa, como abro uma conversa nova, como faco uma conversa nova, comecar uma conversa nova => como limpo a conversa
        da para voltar numa pergunta antiga, da pra voltar numa pergunta antiga, como volto numa pergunta antiga, como acho uma pergunta antiga, onde ficam as perguntas que eu fiz, onde ficam minhas perguntas, onde ficam as minhas perguntas, onde vejo minhas perguntas antigas, onde vejo as perguntas antigas, onde esta o que eu perguntei => como limpo a conversa
        esta muito claro, esta claro demais, muito claro, claro demais => tela muito clara
        esta muito escuro, esta escuro demais, muito escuro, escuro demais => tela muito escura
        tela em branco, a tela esta em branco, tela branca, a tela ficou em branco, ficou tudo branco => a tela ficou branca
        aumenta a fonte, aumenta a letra, aumente a fonte, aumente a letra, aumenta o texto, diminui a fonte, diminui a letra, diminua a fonte, diminua a letra, diminui o texto, aumenta o tamanho da letra, diminui o tamanho da letra => como aumento a letra
        esta atualizado, esta atualizada, esta tudo atualizado => a base esta atualizada
        funciona sem net, sem net funciona, funciona sem wifi, sem wifi funciona, a internet caiu, estou sem internet, fiquei sem internet, caiu a internet, estou sem net, a net caiu => funciona sem internet
        como passo para outro computador, como passo pra outro computador, como passo para o outro computador, como levo para outro computador, como levo pra outro computador, como uso em outro computador => como mudo de computador
        esses dados sao da empresa ou do brasil todo, os dados sao da empresa ou do brasil todo, isso e da empresa ou do brasil todo, esses numeros sao da empresa ou do brasil todo, esses dados sao da empresa ou do brasil, esses dados sao so nossos, os dados sao so nossos => os numeros sao so da nossa empresa
        meu chefe pode ver, meu chefe ve isso, meu chefe consegue ver, meu chefe ve o que eu escrevo, alguem pode ver, meus dados ficam aonde, meus dados ficam onde, onde ficam meus dados, onde ficam os meus dados, voce veem o que eu escrevo, voces veem o que eu escrevo, alguem ve o que eu escrevo, alguem le o que eu escrevo, voce ve o que eu escrevo => outra pessoa consegue ver o que eu pergunto
        cade minhas consulta, cade minhas consultas, cade as minhas consultas, cade minha consulta, sumiram minhas consultas => onde estao minhas consultas salvas
        como volto para a tela anterior, como volto pra tela anterior, como volto a tela anterior, como volto para tela anterior, como troco de tela, como mudo de tela, como vou para outra tela => onde fica o menu
        voce acessa o totvs, voce acessa o erp, voce acessa o protheus, voce acessa o sap, voce entra no totvs, voce conecta no totvs, voce le o totvs, voce puxa do totvs => integra com o totvs
        o grafico sumiu, grafico sumiu, cade o grafico, sumiu o grafico, o grafico nao aparece, nao aparece o grafico, grafico nao aparece => por que o grafico tem buraco
        porque o numero esta diferente do comex stat, por que o numero esta diferente do comex stat, porque esta diferente do comex stat, por que esta diferente do comex stat, o numero esta diferente do comex stat, os numeros estao diferentes do comex stat => esse numero nao bate
        em que pasta salva, em qual pasta salva, em que pasta salvou, em qual pasta salvou, onde salva, onde salvou, onde ele salva => onde esta o arquivo exportado
        te ensinei errado, eu te ensinei errado, ensinei errado, te ensinei errado como desfaco, ensinei errado como desfaco, como desfaco o que ensinei => esquece o que eu te ensinei
        troquei de computador, troquei de computador e agora, troquei de pc, comprei outro computador, vou trocar de computador, mudei de computador => como mudo de computador
        voce mente, voce esta mentindo, isso e mentira => voce inventa numeros
        como e feito o calculo do preco por kg, como e feito o calculo do preco por quilo, como e feito o calculo do preco, como e feito o calculo do cif/kg, como e feita a conta do preco => como e calculado o preco por kg
        quero ver em lista, quero uma lista, me mostra em lista, me mostra a lista => como vejo os registros
        exportou mas nao achei o arquivo, exportei mas nao achei o arquivo, exportei e nao achei o arquivo, exportei e nao sei onde foi parar, nao achei o arquivo, nao acho o arquivo, nao encontro o arquivo, nao encontrei o arquivo => onde esta o arquivo exportado
        os maiores aumentos, quais os maiores aumentos, quais foram os maiores aumentos, maiores aumentos => quais produtos mais subiram
        """;

    private static readonly Dictionary<string, string> Requests = Table.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(line => line.Split(" => ")).SelectMany(parts => parts[0].Split(", ").Select(said => (said, parts[1])))
        .ToDictionary(pair => pair.said, pair => pair.Item2, StringComparer.Ordinal);

    /// <returns>A pergunta por extenso, ou o próprio texto quando não é um desses pedidos.</returns>
    public static string Expand(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!text.Any(char.IsLetterOrDigit))
        {
            return Drawings.FirstOrDefault(drawing => drawing.Signs.Split(' ').Any(sign => text.Contains(sign, StringComparison.Ordinal))).Said ?? text;
        }

        if (AboutLia().IsMatch(SearchText.Key(text)))
        {
            return "quem e voce";
        }

        if (Trivia().IsMatch(SearchText.Key(text)))
        {
            return "quem descobriu o brasil";
        }

        if (Recipe().IsMatch(SearchText.Key(text)))
        {
            return "como e fabricado";
        }

        var said = SmallTalk.Spoken(text);
        return Requests.TryGetValue(said, out var request) ? request : Watch().IsMatch(said) ? "como acompanho o preco de um produto" : Arrival().IsMatch(said) ? "qual o prazo de entrega" : Priceless().IsMatch(said) ? "por que o grafico tem buraco" : text;
    }

    /// <summary>Uma figurinha sozinha também diz alguma coisa.</summary>
    private static readonly (string Signs, string Said)[] Drawings =
    [
        ("👍 👌 ✅ 🤝 🆗 ✔ 👊 🤙", "ok"), ("🙏", "obrigado"), ("👏 🎉 🙌 🚀 💯 ⭐ 🌟 🤩 🔥 💪", "muito bom"), ("❤ 💙 💚 💛 🧡 💜 🖤 😍 🥰 😘 🤗 💕", "gosto de voce"),
        ("😂 🤣 😆 😅 😄 😁 😀 😃 😊 🙂 😉 😜 :) :D ;)", "kkkk"), ("👎", "nao gostei"), ("😢 😭 😔 😞 ☹ 🙁 💔 :(", "estou triste"), ("😡 😠 🤬 😤 🙄 😒", "que raiva"),
        ("😴 😩 😫 🥱 😪 😓", "estou cansado"), ("👋", "oi"), ("🤔 😕 😐 🤷 ❓ ❔", "nao sei"), ("😱 😮 😲 😳 🤯", "nossa"),
    ];

    /// <summary>"Acompanha a acetona pra mim" e "fica de olho no estireno".</summary>
    [GeneratedRegex(@"^(acompanha|acompanhe|monitora|monitore|vigia|vigie|fica de olho|fique de olho)\s\S")]
    private static partial Regex Watch();

    /// <summary>"Quando chega o próximo navio?" e "quanto tempo demora para vir da China?".</summary>
    [GeneratedRegex(@"\bproxim[ao] (navio|carga|embarque|container|conteiner|carregamento|remessa|lote|entrega)\b|^quanto tempo (demora|leva)\b.*\b(chegar|vir|entregar|trazer|importar)\b|^(rastreia|rastreie|rastrear|como rastreio)\b")]
    private static partial Regex Arrival();

    /// <summary>"Em que ano o Brasil foi descoberto?" pergunta por um ano, mas não pelo período da consulta.</summary>
    [GeneratedRegex(@"\b(foi|foram) (descobert|inventad|colonizad|fundad|proclamad)[oa]s?\b")]
    private static partial Regex Trivia();

    /// <summary>"Como se faz acetona?": depois do verbo, só um nome. "Como se faz o filtro?" e "como faz para exportar?" são dúvidas de uso.</summary>
    [GeneratedRegex(@"^\W*como (se faz|e feit[oa]|e que se faz|e que faz) (a |o )?(acetona|mek|estireno|silica|soda|resina|metil\w*|etil\w*|butil\w*|acetato|acido|alcool|tolueno|xileno|dioxido|\w+(eno|ona|ol))\b")]
    private static partial Regex Recipe();

    /// <summary>"O que é Lia?": o nome dela no fim não é um chamado.</summary>
    [GeneratedRegex(@"^\W*(o que|quem) (e|eh|seria) (a )?lia\W*$")]
    private static partial Regex AboutLia();

    /// <summary>"Por que a acetona está sem preço?" pergunta pela falta, não pelo motivo de uma queda.</summary>
    [GeneratedRegex(@"^(por ?que|pq)\b.*\bsem (preco|valor)( no grafico| em \w+)?$")]
    private static partial Regex Priceless();
}
