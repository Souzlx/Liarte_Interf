namespace LIARTE.Modules.Assistant.Domain;

/// <content>O que a Lia diz. É sempre cordial, não finge ser uma pessoa, não devolve ofensas e não cita números da base.</content>
public static partial class SmallTalk
{
    /// <summary>Depois disto, quem volta é recebido de volta.</summary>
    private const int DaysAway = 7;

    /// <summary>O único número que não vem da base: o telefone do CVV, gratuito e aberto o dia todo.</summary>
    private const string Support = "Sinto muito que você esteja passando por isso. Eu sou só um programa, mas agora mesmo há alguém para ouvir você: o CVV atende no 188, de graça, a qualquer hora.";

    /// <summary>Um pedido de respeito que acompanha uma resposta com números.</summary>
    private static readonly string[] Reminders = ["Aqui está. Vamos manter a conversa respeitosa, por favor.", "Respondo com prazer, e com respeito fica melhor.", "Segue a resposta. Só peço gentileza na conversa."];

    /// <summary>Frases de cada assunto por tom. Sem uma lista própria, o tom usa a neutra.</summary>
    private static readonly Dictionary<(Topic Topic, Tone Tone), string[]> Lines = new()
    {
        [(Topic.HowAreYou, Tone.Neutral)] = ["Tudo certo por aqui.", "Tudo bem por aqui, obrigada.", "Tudo em ordem por aqui."],
        [(Topic.HowAreYou, Tone.Casual)] = ["Tudo ótimo por aqui!", "Tudo joia!", "Tudo certinho por aqui!"],
        [(Topic.HowAreYou, Tone.Formal)] = ["Tudo bem, obrigada por perguntar.", "Tudo em ordem, obrigada.", "Muito bem, obrigada."],
        [(Topic.Well, Tone.Neutral)] = ["Que bom!", "Bom saber!", "Ótimo!"],
        [(Topic.Thanks, Tone.Neutral)] = ["De nada!", "Por nada!", "Disponha!", "Não há de quê!"],
        [(Topic.Thanks, Tone.Casual)] = ["Imagina!", "De nada!", "Tamo junto!", "Por nada!"],
        [(Topic.Thanks, Tone.Formal)] = ["Disponha.", "Não há de quê.", "Às ordens."],
        [(Topic.Goodbye, Tone.Neutral)] = ["Até logo{0}!", "Até mais{0}!", "Até a próxima{0}!"],
        [(Topic.Goodbye, Tone.Casual)] = ["Até mais{0}!", "Tchau, tchau{0}!", "Falou{0}, até mais!"],
        [(Topic.Goodbye, Tone.Formal)] = ["Até logo{0}.", "Até a próxima{0}.", "Até breve{0}."],
        [(Topic.Wishes, Tone.Neutral)] = ["Para você também!", "Obrigada, igualmente!", "Igualmente!"],
        [(Topic.Praise, Tone.Neutral)] = ["Que bom que ajudou!", "Obrigada! Que bom que deu certo.", "Obrigada!"],
        [(Topic.Praise, Tone.Casual)] = ["Aí sim! Que bom que ajudou.", "Obrigada! Bom demais quando dá certo.", "Valeu!"],
        [(Topic.Praise, Tone.Formal)] = ["Obrigada. Bom saber que foi útil.", "Agradeço. Que bom que ajudou.", "Muito obrigada."],
        [(Topic.Agreement, Tone.Neutral)] = ["Certo! É só perguntar quando precisar.", "Combinado. Estou por aqui.", "Perfeito. Quando quiser, é só chamar."],
        [(Topic.Agreement, Tone.Casual)] = ["Beleza! Qualquer coisa, é só chamar.", "Fechado! Estou por aqui.", "Show! É só chamar."],
        [(Topic.Agreement, Tone.Formal)] = ["Certo. Fico à disposição.", "Perfeito. Estou à disposição.", "Combinado. Quando precisar, é só perguntar."],
        [(Topic.No, Tone.Neutral)] = ["Tudo bem. Se precisar, estou por aqui.", "Sem problema. É só chamar quando quiser.", "Certo. Fico por aqui."],
        [(Topic.Apology, Tone.Neutral)] = ["Sem problema!", "Não foi nada!", "Tudo bem, acontece!"],
        [(Topic.Complaint, Tone.Neutral)] =
        [
            "Desculpe. Diga de outro jeito e eu tento de novo. Se eu li a pergunta errado, o polegar para baixo na resposta me ensina.",
            "Peço desculpas por não ter ajudado. Tente com o produto, o país ou o período, como “acetona da China por mês”.",
            "Desculpe por isso. Vamos tentar de novo: o que você queria saber?",
        ],
        [(Topic.Lost, Tone.Neutral)] =
        [
            "Vamos juntos. Diga um produto e o que quer saber dele, como “de onde vem a acetona?”. Se a dúvida for sobre o LIARTE, pergunte também: “como mudo o período?”.",
            "Sem pressa. Comece por algo simples, como “preço do estireno mês a mês”, e depois continue com “e do MEK?”.",
            "Um bom começo é “quanto importamos este ano?”. A partir daí, você pode pedir por país, por porto ou por mês.",
        ],
        [(Topic.WhoAreYou, Tone.Neutral)] = ["Sou a Lia, a assistente do LIARTE. Respondo sobre as importações publicadas no Comex Stat.", "Meu nome é Lia. Sou a assistente do LIARTE e cuido das perguntas sobre importações.", "Lia, prazer! Ajudo a consultar as importações sem precisar montar filtros."],
        [(Topic.AreYouHuman, Tone.Neutral)] = ["Não sou uma pessoa: sou a Lia, um programa do LIARTE. Mas pode falar comigo à vontade.", "Sou um programa, a assistente do LIARTE. Os números que mostro vêm sempre da base, nunca de um palpite.", "Sou um programa de computador, com bastante gosto por importações. Gente de verdade é com você."],
        [(Topic.Help, Tone.Neutral)] =
        [
            "Claro! Respondo sobre valor, peso, preço, origem e destino das importações. Tente “valor e peso por país” ou “de onde vem a acetona?”. Também explico como usar o LIARTE: “como exporto para o Excel?”.",
            "Com prazer. Pergunte, por exemplo, “preço do estireno mês a mês” ou “qual o principal país de cada porto?”. Se a dúvida for sobre o LIARTE, vale também: “como salvo uma consulta?”.",
            "Posso dizer quanto veio, de onde, por qual porto e a que preço. Um exemplo: “importações deste ano sem a China”. Também tiro dúvidas sobre o uso do LIARTE.",
        ],
        [(Topic.AreYouThere, Tone.Neutral)] = ["Estou aqui{0}!", "Oi{0}, estou aqui!", "Pode falar{0}!"],
        [(Topic.AreYouThere, Tone.Formal)] = ["Estou à disposição{0}.", "Pois não{0}?", "Estou aqui{0}. Pode perguntar."],
        [(Topic.Laugh, Tone.Neutral)] = ["Bom humor ajuda!", "Assim o dia rende mais!", "Que bom ver você de bom humor!"],
        [(Topic.Age, Tone.Neutral)] = ["Idade eu não tenho, mas histórico tenho: a base vai mês a mês.", "Sou nova na casa, mas conheço bem os números da base.", "Não conto anos, só importações."],
        [(Topic.Birthday, Tone.Neutral)] = ["Feliz aniversário{0}! Tudo de bom.", "Parabéns{0}! Que seja um ótimo ano.", "Parabéns pelo seu dia{0}!"],
        [(Topic.Tired, Tone.Neutral)] = ["Imagino. Deixa os números comigo, assim você ganha um tempo.", "Força{0}! No que eu puder adiantar, é só pedir.", "Dias assim cansam mesmo. Eu cuido da parte dos números."],
        [(Topic.Sad, Tone.Neutral)] = ["Sinto muito{0}. Espero que melhore logo.", "Poxa, sinto muito. Conversar com alguém de confiança costuma ajudar.", "Que pena{0}. Desejo que seu dia melhore."],
        [(Topic.Happy, Tone.Neutral)] = ["Que notícia boa{0}!", "Fico feliz por você{0}!", "Que ótimo{0}! Aproveite."],
        [(Topic.Loss, Tone.Neutral)] = ["Sinto muito{0}. Espero que as coisas melhorem.", "Poxa, sinto muito mesmo. Cuide-se bem.", "Que notícia triste. Sinto muito{0}."],
        [(Topic.Pain, Tone.Neutral)] = ["Que chato{0}. Se não passar, vale procurar um médico.", "Espero que melhore logo. Se continuar, procure um médico.", "Sinto muito. Cuide disso primeiro; os números esperam."],
        [(Topic.Wait, Tone.Neutral)] = ["Sem pressa{0}. Fico por aqui.", "Tranquilo, no seu tempo.", "Certo{0}. Quando quiser, é só chamar."],
        [(Topic.Back, Tone.Neutral)] = ["Que bom que voltou{0}! O que vamos ver?", "Oi de novo{0}! Por onde seguimos?", "Bem na hora{0}. O que você quer ver?"],
        [(Topic.Surprise, Tone.Neutral)] = ["Pois é{0}! Se for sobre um número, o botão com o gráfico abre os dados para conferir.", "É assim mesmo. Se quiser, vejo outro período ou outro produto.", "Também reparo nessas coisas. Quer ver por país ou mês a mês?"],
        [(Topic.Unsure, Tone.Neutral)] = ["Sem problema{0}. Um bom começo é “quanto importamos este ano?”.", "Tudo bem. Que tal “de onde vem a acetona?”?", "Comece por um produto, como “preço do estireno mês a mês”, e a gente segue daí."],
        [(Topic.NewHere, Tone.Neutral)] = ["Boas-vindas{0}! Comece com “quanto importamos este ano?”. Se a dúvida for sobre o LIARTE, pergunte também: “como mudo o período?”.", "Que bom ter você aqui{0}! Pergunte por um produto, como “preço da acetona por país”, ou por uma tela, como “como exporto para o Excel?”.", "É um prazer receber você{0}! Se não souber por onde começar, tente “quais produtos vocês acompanham?”."],
        [(Topic.Comment, Tone.Neutral)] =
        [
            "Sobre isso eu não sei falar, mas mostro as importações: “quanto importamos este ano?”. Também tiro dúvidas sobre o LIARTE.",
            "Disso eu entendo pouco. De importações, bastante: valor, peso, preço, origem e destino, como “preço da acetona por país”.",
            "Esse assunto fica fora do que eu conheço. Se precisar, respondo sobre as importações, como “de onde vem a acetona?”, e sobre o uso do LIARTE.",
        ],
        [(Topic.Elsewhere, Tone.Neutral)] =
        [
            "Isso eu não sei responder, mas posso ajudar com valor, peso, preço, origem e destino das importações: “de onde vem a acetona?”. Também explico como usar o LIARTE.",
            "Essa foge do que eu conheço. Pergunte quanto importamos, de onde veio, por qual porto ou a que preço, como “preço do estireno mês a mês”.",
            "Não tenho essa resposta. O que eu faço é mostrar as importações, como “quanto importamos este ano?”, e tirar dúvidas do LIARTE, como “como exporto para o Excel?”.",
        ],
        [(Topic.Murmur, Tone.Neutral)] = ["Estou por aqui{0}. Quer ver algum número?", "Pensando? Sem pressa. Se quiser uma ideia: “quais preços mais subiram este ano?”.", "Pode falar{0}. Se faltar assunto, tente “de onde vem a acetona?”."],
        [(Topic.Annoyed, Tone.Neutral)] = ["Entendo{0}. Me diga o que você precisa e eu tento encurtar o caminho.", "Imagino que não era o que você esperava. Diga de outro jeito e eu tento de novo.", "Que pena{0}. Se algo travou ou saiu errado, me conte o que aconteceu e eu explico o que fazer."],
        [(Topic.Repeat, Tone.Neutral)] =
        [
            "A resposta anterior continua logo acima, com o que eu entendi da pergunta. Se preferir ver de outro jeito, peça “por país” ou “mês a mês”.",
            "Claro. Diga qual parte ficou confusa: um termo, como “o que é CIF?”, ou o número, pedindo “por país” ou “por mês”.",
            "Vamos por partes. Repita a pergunta com o produto e o período, como “preço da acetona este ano”, e eu refaço a conta.",
        ],
        [(Topic.More, Tone.Neutral)] =
        [
            "Para uma lista maior, diga quantos quer ver, como “os dez maiores países”. Para mudar de assunto: “preço da acetona por porto”.",
            "Tem mais, sim. Continue com “por país”, “por porto” ou “mês a mês”, ou pergunte por outro produto, como “de onde vem o estireno?”.",
            "Posso abrir mais. Tente “quais preços mais subiram este ano?” ou “qual o principal país de cada porto?”.",
        ],
        [(Topic.Maker, Tone.Neutral)] = ["Nasci junto com o LIARTE, para ninguém precisar montar filtro só para tirar uma dúvida.", "Fui feita com o LIARTE, para responder sobre as importações sem complicação.", "Sou parte do LIARTE. Meu trabalho é encontrar os números das importações para você."],
        [(Topic.Life, Tone.Neutral)] = ["Sou um programa, então isso fica com vocês. Moro neste computador e gosto mesmo é de número certo.", "Essa parte da vida eu não tenho. Sou a assistente do LIARTE, sempre por aqui quando você abrir o aplicativo.", "Não tenho essas coisas de gente{0}. Em compensação, não me canso de procurar importação."],
        [(Topic.Language, Tone.Neutral)] = ["Só falo português. Pode escrever do seu jeito, com abreviação e tudo.", "Por enquanto, só português. I only speak Portuguese, sorry.", "Entendo só português, inclusive o escrito com pressa."],
        [(Topic.Cheer, Tone.Neutral)] = ["Vai dar certo{0}. Uma coisa de cada vez.", "Você dá conta{0}. E a parte dos números a gente divide.", "Força{0}! Começar costuma ser a parte mais difícil."],
        [(Topic.Sum, Tone.Neutral)] = ["Faço contas com as importações: somas, médias, participação e comparação, como “compare a acetona com o ano passado”.", "Com as importações, sim: “preço médio da acetona este ano”. Para outras contas, a calculadora do Windows resolve.", "Somo, comparo e tiro média do que está na base. Tente “qual a participação da China na acetona?”."],
        [(Topic.Clock, Tone.Neutral)] = ["O relógio do Windows, no canto da tela, é mais certeiro do que eu. Eu conto por mês: “importações do último mês”.", "Data e hora ficam no canto da tela do Windows. Aqui eu olho o calendário das importações: “acetona mês a mês”.", "Isso o Windows mostra no canto da tela. Eu sei até que mês a base vai: “até quando vão os dados?”."],
        [(Topic.Basis, Tone.Neutral)] =
        [
            "Abaixo de cada resposta está o recorte usado: produto, origem e período. O número é a soma dos registros do Comex Stat nesse recorte, e o botão com o gráfico abre os dados para conferir.",
            "O número vem direto da base, nunca de um palpite. O período e os filtros aparecem abaixo da resposta; se não era isso, diga o período, como “acetona este ano”.",
            "Somo os registros publicados no Comex Stat. O que entrou na conta está escrito abaixo da resposta. Se algo não bate, abra o botão com o gráfico e compare.",
        ],
        [(Topic.Unit, Tone.Neutral)] =
        [
            "Os valores estão em dólares, e o preço é por quilo. O CIF já traz frete e seguro; o FOB, não. Impostos não entram, e não há conversão para reais.",
            "Tudo em dólares: a base não tem câmbio. O valor CIF inclui frete e seguro, o FOB não, e nenhum dos dois tem imposto. O preço é por quilo.",
            "É dólar, com o preço por quilo. No CIF, frete e seguro já estão dentro; no FOB, ficam de fora. Imposto não aparece em nenhum.",
        ],
        [(Topic.Opinion, Tone.Neutral)] =
        [
            "Essa avaliação fica com você, mas ajudo a comparar: “compare com o ano passado” ou “preço da acetona por país”.",
            "Não dou opinião de compra. O que ajuda a decidir é a comparação: “preço da acetona mês a mês” ou “qual o mês mais barato para comprar acetona?”.",
            "Depende do que você compara. Tente “a acetona subiu este ano?” ou “preço do estireno por país”.",
        ],
        [(Topic.Program, Tone.Neutral)] =
        [
            "O LIARTE mostra as importações publicadas no Comex Stat, com valor, peso, preço, origem e porto, e a base de Estoque que você abrir. Pergunte “quanto importamos este ano?” para começar.",
            "É o aplicativo em que você consulta as importações do Comex Stat e o seu Estoque. Eu respondo sobre importações, como “de onde vem a acetona?”, e explico as telas.",
            "Serve para acompanhar preços, origens e volumes de importação, e o Estoque. Um bom começo é “preço do estireno mês a mês”.",
        ],
        [(Topic.Broken, Tone.Neutral)] =
        [
            "Confira se não ficou um filtro ligado: ele esconde o que não combina. Se não for isso, feche o LIARTE e abra de novo.",
            "Vamos resolver. Limpe os filtros da tela primeiro; se continuar, feche o LIARTE e abra de novo. Os dados baixados ficam guardados.",
            "Primeiro, olhe os filtros da tela e o período. Se estiver tudo certo ali, feche o LIARTE e abra de novo.",
        ],
        [(Topic.Free, Tone.Neutral)] =
        [
            "Aqui dentro não há cobrança nenhuma, e os dados do Comex Stat são públicos.",
            "Pode usar à vontade: não cobro nada por pergunta, e os dados de importação são públicos.",
            "Nada é cobrado pelo aplicativo. Os números vêm do Comex Stat, que é público.",
        ],
        [(Topic.Unable, Tone.Neutral)] =
        [
            "Isso eu não faço por aqui. Posso abrir uma tela, mudar o tema ou limpar a conversa: “abra o estoque”, “limpe a conversa”.",
            "Essa parte fica com o mouse: os botões da janela estão no alto, à direita. Daqui, eu abro telas, como “abra as importações”.",
            "Ainda não sei fazer isso. Eu respondo perguntas, abro telas e mudo o tema, como em “modo escuro”.",
        ],
        [(Topic.Currency, Tone.Neutral)] = ["A base está em dólares e não tem câmbio. Para a cotação do dia, consulte o Banco Central.", "Câmbio eu não tenho: os valores da base já vêm em dólares. A cotação oficial sai no Banco Central.", "Não acompanho a cotação. Mostro os preços em dólar por quilo, como “preço da acetona mês a mês”."],
        [(Topic.Joke, Tone.Neutral)] = ["Piada não é o meu forte, mas número eu trago certinho.", "Fico devendo a piada. De importação eu entendo mais.", "Se eu contar uma, a planilha não ri. Melhor eu ficar nos números."],
        [(Topic.Affection, Tone.Neutral)] = ["Que gentileza, obrigada!", "Obrigada pelo carinho!", "Fico agradecida!"],
        [(Topic.Introduction, Tone.Neutral)] = ["Prazer{0}!", "Muito prazer{0}!", "Que bom conhecer você{0}!"],
        [(Topic.ForgetMe, Tone.Neutral)] = ["Pronto, esqueci.", "Feito. Não lembro mais.", "Certo, apaguei o que lembrava de você."],
        [(Topic.Personal, Tone.Neutral)] = ["Prefiro deixar esse assunto de lado. Nas importações, conte comigo.", "Essa eu passo, com carinho. Quer ver algum número?", "Vamos ficar nas importações, que é onde eu ajudo de verdade."],
        [(Topic.Offense, Tone.Neutral)] =
        [
            "Vamos manter a conversa respeitosa. Se algo não saiu como você queria, me diga e eu tento de novo.",
            "Entendo a irritação, mas prefiro seguir com respeito. O que você precisa encontrar?",
            "Prefiro não entrar nesse tom. Quando quiser, retomamos as importações.",
        ],
        [(Topic.Distress, Tone.Neutral)] = [Support],
    };

    private static readonly Dictionary<Tone, string[]> Invitations = new()
    {
        [Tone.Neutral] = ["O que você quer saber das importações?", "Em que posso ajudar?", "Por onde começamos?", "O que vamos consultar?"],
        [Tone.Casual] = ["Bora ver o quê?", "O que você quer saber?", "Manda a pergunta!", "O que vamos olhar hoje?"],
        [Tone.Formal] = ["Em que posso ajudar?", "Como posso ser útil?", "O que gostaria de consultar?"],
    };

    /// <summary>Responde e devolve o que passou a lembrar.</summary>
    /// <param name="talk">O que foi dito.</param>
    /// <param name="tone">O tom da mensagem; neutro usa o de costume.</param>
    /// <param name="manner">O que já se sabe da pessoa.</param>
    /// <param name="now">Hora do computador, para "bom dia" e para saber quando foi a última conversa.</param>
    /// <param name="opensQuestion">Vem antes de uma resposta: só cumprimenta, sem convidar a perguntar.</param>
    public static (string Text, Manner Manner) Reply(Talk talk, Tone tone, Manner manner, DateTime now, bool opensQuestion = false)
    {
        ArgumentNullException.ThrowIfNull(talk);
        ArgumentNullException.ThrowIfNull(manner);
        tone = tone == Tone.Neutral ? manner.Usual() : tone;
        var topics = talk.Topics;
        bool Has(params Topic[] any) => any.Any(topics.Contains);
        var known = Has(Topic.ForgetMe) ? Manner.Unknown with { Turn = manner.Turn } : talk.Name.Length > 0 ? manner with { Name = talk.Name } : manner;
        var today = DateOnly.FromDateTime(now);
        var call = known.Name.Length > 0 ? ", " + known.Name : "";
        List<string> said = [];

        // Depois do principal, uma concordância ou uma risada não pede resposta própria.
        Topic[] main = [.. topics.Where(topic => topic is not (Topic.Agreement or Topic.Laugh or Topic.No))];
        foreach (var topic in Has(Topic.Distress) ? [Topic.Distress] : main.Length > 0 ? main.Take(3) : topics.Take(1))
        {
            var text = topic switch
            {
                Topic.Greeting => Greet(talk, tone, known, now, closes: Has(Topic.Thanks, Topic.Goodbye, Topic.Wishes)),
                Topic.WhoAmI => known.Name.Length > 0 ? $"Você me disse que é {known.Name}." : "Você ainda não me disse o seu nome. Como posso chamar você?",
                _ => Pick(Lines.GetValueOrDefault((topic, tone)) ?? Lines[(topic, Tone.Neutral)], known.Turn),
            };

            // O nome aparece uma vez só: "Olá, Marina! Prazer!".
            said.Add(text.Replace("{0}", call, StringComparison.Ordinal));
            call = text.Contains("{0}", StringComparison.Ordinal) ? "" : call;
        }

        var invites = !opensQuestion && topics.All(topic => topic is Topic.Greeting or Topic.HowAreYou or Topic.Well or Topic.AreYouThere or Topic.Introduction or Topic.Laugh or Topic.Agreement or Topic.Apology)
            && Has(Topic.Greeting, Topic.HowAreYou, Topic.Well, Topic.AreYouThere, Topic.Introduction);
        if (invites && !said[^1].EndsWith('?'))
        {
            said.Add(Pick(Invitations[tone], known.Turn));
        }

        return (string.Join(' ', said), known with { Turn = (known.Turn + 1) % 10_000, Greeted = Has(Topic.Greeting) ? today : known.Greeted });
    }

    /// <summary>O pedido de respeito que acompanha uma resposta com números.</summary>
    public static string Remind(Manner manner)
    {
        ArgumentNullException.ThrowIfNull(manner);
        return Pick(Reminders, manner.Turn);
    }

    private static string Greet(Talk talk, Tone tone, Manner manner, DateTime now, bool closes)
    {
        var today = DateOnly.FromDateTime(now);
        var clock = now.Hour switch { >= 5 and < 12 => "Bom dia", >= 12 and < 18 => "Boa tarde", _ => "Boa noite" };
        var word = talk.Greeting switch
        {
            "bom dia" or "bomdia" => "Bom dia",
            "boa tarde" or "boatarde" => "Boa tarde",
            "boa noite" or "boanoite" => "Boa noite",
            _ => tone == Tone.Formal ? clock : Pick(tone == Tone.Casual ? ["Oi", "Opa", "Olá"] : ["Olá", "Oi", clock], manner.Turn),
        };
        if (!closes && manner.Greeted == today)
        {
            return Pick(tone == Tone.Formal ? ["Olá novamente{0}.", "Olá outra vez{0}.", "Pois não{0}."] : ["Olá de novo{0}!", "Oi outra vez{0}!", "Que bom falar com você de novo{0}!"], manner.Turn);
        }

        var back = !closes && manner.Greeted is { } last && today.DayNumber - last.DayNumber >= DaysAway ? " Que bom ter você de volta." : "";
        return $"{word}{{0}}{(tone == Tone.Formal ? "." : "!")}{back}";
    }

    private static string Pick(string[] options, int turn) => options[turn % options.Length];
}
