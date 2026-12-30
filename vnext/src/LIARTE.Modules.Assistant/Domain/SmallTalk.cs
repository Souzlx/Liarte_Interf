using System.Text.RegularExpressions;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>Assuntos de uma conversa que não são perguntas sobre a base.</summary>
public enum Topic
{
    /// <summary>Palavras que só acompanham: "pela ajuda".</summary>
    None,
    Greeting,

    /// <summary>"Como vai?"</summary>
    HowAreYou,

    /// <summary>"Tudo bem" é pergunta depois de um cumprimento e concordância sozinho.</summary>
    AllGood,
    Well,
    Thanks,
    Goodbye,
    Wishes,
    Praise,
    Agreement,
    No,
    Apology,
    Complaint,
    Lost,
    WhoAreYou,

    /// <summary>"Quantos anos você tem?"</summary>
    Age,

    /// <summary>"Hoje é meu aniversário."</summary>
    Birthday,

    /// <summary>"Estou cansada", "que sono", "dia difícil".</summary>
    Tired,

    /// <summary>"Estou triste."</summary>
    Sad,

    /// <summary>"Estou feliz", "fui promovida".</summary>
    Happy,

    /// <summary>"Meu cachorro morreu", "perdi o emprego".</summary>
    Loss,

    /// <summary>"Estou com dor nas costas."</summary>
    Pain,

    /// <summary>"Só um minuto", "já volto".</summary>
    Wait,
    Back,

    /// <summary>"Sério?", "não acredito".</summary>
    Surprise,

    /// <summary>"Não sei", "talvez".</summary>
    Unsure,

    /// <summary>"Sou novo aqui."</summary>
    NewHere,

    /// <summary>Um comentário sobre outro assunto: "o mundo está acabando".</summary>
    Comment,

    /// <summary>Uma pergunta sobre outro assunto: "quem descobriu o Brasil?".</summary>
    Elsewhere,
    AreYouHuman,
    Help,
    AreYouThere,
    Laugh,
    Joke,
    Affection,
    Introduction,
    WhoAmI,
    ForgetMe,

    /// <summary>Convites e provocações pessoais: a Lia muda de assunto com educação.</summary>
    Personal,

    /// <summary>Palavrões e ofensas, que chegam por <see cref="Courtesy"/>.</summary>
    Offense,

    /// <summary>"Hum", "pois é": quem fala está pensando.</summary>
    Murmur,

    /// <summary>"Aff", "que pena", "tá demorando".</summary>
    Annoyed,

    /// <summary>"Explica melhor", "não ficou claro".</summary>
    Repeat,

    /// <summary>"Tem mais?", "outro exemplo".</summary>
    More,

    /// <summary>"Quem te criou?"</summary>
    Maker,

    /// <summary>"Onde você mora?", "qual sua cor favorita?"</summary>
    Life,

    /// <summary>"Você fala inglês?"</summary>
    Language,

    /// <summary>"Me anima", "me dá um conselho".</summary>
    Cheer,

    /// <summary>"Você sabe fazer contas?"</summary>
    Sum,

    /// <summary>"Que dia é hoje?"</summary>
    Clock,

    /// <summary>"Dólar hoje."</summary>
    Currency,

    /// <summary>"Como você chegou nesse número?", "que período é esse?"</summary>
    Basis,

    /// <summary>"Isso é em dólar ou real?", "já inclui o frete?"</summary>
    Unit,

    /// <summary>"Isso é muito?", "o que você faria?"</summary>
    Opinion,

    /// <summary>"É de graça?"</summary>
    Free,

    /// <summary>"Para que serve o LIARTE?"</summary>
    Program,

    /// <summary>"O sistema caiu", "sumiu tudo".</summary>
    Broken,

    /// <summary>"Fecha o programa", "desfaz": o que a Lia não faz.</summary>
    Unable,

    /// <summary>Alguém dizendo que pensa em morrer. Não é conversa simples, mas não pode receber um "não reconheci".</summary>
    Distress,
}

/// <param name="Topics">Assuntos, na ordem em que foram ditos e sem repetição.</param>
/// <param name="Greeting">O cumprimento como foi dito, para responder igual: "Bom dia".</param>
/// <param name="Name">Nome que a pessoa acabou de dizer.</param>
public sealed record Talk(IReadOnlyList<Topic> Topics, string Greeting = "", string Name = "");

/// <summary>
/// Lê cumprimentos, agradecimentos e outras conversas simples. Só vale quando a mensagem inteira é conhecida: com uma
/// palavra a mais, o texto segue para a leitura de perguntas, que nunca é trocada por uma gentileza.
/// </summary>
public static partial class SmallTalk
{
    /// <summary>Abreviações de quem digita com pressa.</summary>
    private static readonly Dictionary<string, string> Short = new(StringComparer.Ordinal)
    {
        ["vc"] = "voce",
        ["ce"] = "voce",
        ["tu"] = "voce",
        ["vcs"] = "voce",
        ["td"] = "tudo",
        ["ta"] = "esta",
        ["tah"] = "esta",
        ["to"] = "estou",
        ["tou"] = "estou",
        ["eh"] = "e",
        ["q"] = "que",
        ["n"] = "nao",
        ["num"] = "nao",
        ["mt"] = "muito",
        ["mto"] = "muito",
        ["mta"] = "muito",
        ["tb"] = "tambem",
        ["tbm"] = "tambem",
        ["bdia"] = "bomdia",
        ["hj"] = "hoje",
        ["pf"] = "favor",
        ["pfv"] = "favor",
        ["gnt"] = "gente",
        ["vdd"] = "verdade",
        ["cm"] = "como",
        ["oq"] = "o que",
        ["oque"] = "o que",
        ["oqe"] = "o que",
        ["uq"] = "o que",
        ["doq"] = "do que",
        ["doque"] = "do que",
        ["noq"] = "no que",
        ["noque"] = "no que",
        ["bodia"] = "bom dia",
        ["bomdia"] = "bom dia",
        ["bdia"] = "bom dia",
        ["boatarde"] = "boa tarde",
        ["boanoite"] = "boa noite",
        ["brigadao"] = "obrigado",
        ["brigadinho"] = "obrigado",
        ["brigadinha"] = "obrigada",
        ["bm"] = "bom",
        ["bele"] = "beleza",
        ["blza"] = "beleza",
        ["ctg"] = "contigo",
        ["cmg"] = "comigo",
        ["nops"] = "nao",
        ["agr"] = "agora",
        ["dps"] = "depois",
        ["msm"] = "mesmo",
        ["sdds"] = "saudades",
    };

    private static readonly Dictionary<string, Topic> Phrases = Map(Everyday(),
        (Topic.None, "pela ajuda, por tudo, pela resposta, pelas respostas, pela atencao, pela paciencia, por ajudar, por me ajudar, por enquanto"),
        (Topic.Greeting, "oi, oie, ola, opa, ei, e ai, eai, eae, fala, salve, hey, hello, bom dia flor do dia, bom dia, boa tarde, boa noite, bomdia, boatarde, boanoite, saudacoes"),
        (Topic.HowAreYou, "como vai, como vai voce, como voce vai, como voce esta, como esta voce, como esta, como estao as coisas, como vao as coisas, como tem passado, como foi seu dia, como foi o seu dia, como anda, como voce anda, tudo bem com voce, tudo bem contigo, "
            + "esta tudo bem com voce, voce esta bem, e voce, e contigo, e com voce, e por ai, e voce como esta, e voce como vai"),
        (Topic.AllGood, "tudo bem, tudo bom, tudo certo, tudo joia, tudo tranquilo, tudo em ordem, tudo ok, esta tudo bem, esta bem, beleza, beleza ai, blz, joia, tranquilo, suave"),
        (Topic.Well, "estou bem, estou otimo, estou otima, vou bem, tudo otimo, tudo sim, bem, bem obrigado, bem obrigada, melhor agora, melhor impossivel, vou indo"),
        (Topic.Thanks, "tmj, tamo junto, obrigado, obrigada, obrigados, obg, obgd, obrigadao, brigado, brigada, brigadao, brigadinha, valeu, vlw, agradeco, agradecido, agradecida, grato, grata, gratidao, thanks, thank you"),
        (Topic.Goodbye, "tchau, tchauzinho, ate logo, ate mais, ate mais tarde, ate amanha, ate breve, ate depois, ate a proxima, ate segunda, falou, flw, fui, adeus, bye, vou indo nessa, ja vou, estou indo, vou sair, por hoje e so, por hoje e so isso"),
        (Topic.Wishes, "bom fds, bom fim de semana, bom final de semana, bom descanso, bom feriado, bom almoco, boa semana, boa sorte, boas festas, bom natal, feliz natal, feliz ano novo, feliz pascoa, bom ano novo, bom dia para voce, otimo dia, otima tarde, otima noite, otima semana, "
            + "tenha um bom dia, tenha um otimo dia, tenha uma boa tarde, tenha uma boa noite, tenha uma otima noite, tenha uma boa semana, tenha um bom fim de semana, um bom dia para voce, um otimo dia, uma boa noite para voce"),
        (Topic.Praise, "bom, boa, muito bom, muito boa, muito bem, otimo, otima, perfeito, perfeita, excelente, parabens, adorei, amei, gostei, show, show de bola, legal, bacana, massa, maravilha, maravilhoso, maravilhosa, arrasou, mandou bem, incrivel, fantastico, fantastica, sensacional, "
            + "voce e otima, voce e demais, voce e incrivel, voce e inteligente, voce e boa, voce e legal, voce e show, inteligente, esperta, eficiente, simpatica, educada, querida, bom trabalho, otimo trabalho, belo trabalho, ajudou, me ajudou, ajudou muito, voce acertou, acertou, esta certo, esta certa, esta correto"),
        (Topic.Agreement, "ok, okay, okey, certo, entendi, compreendi, entendido, esta bom, combinado, sim, isso, isso mesmo, pode ser, saquei, claro, com certeza, so isso, e so isso, era so isso, e so, nada, nada nao, nada mais, mais nada, ah entendi, ah sim, ah"),
        (Topic.No, "nao"),
        (Topic.Apology, "desculpa, desculpe, desculpas, foi mal, perdao, me desculpe, me desculpa, sinto muito, foi sem querer"),
        (Topic.Complaint, "errado, errada, esta errado, esta errada, esta tudo errado, voce errou, errou, resposta errada, nao era isso, nao foi isso, nao e isso, nao foi isso que eu perguntei, nao foi isso que perguntei, nao foi isso que eu pedi, nao foi isso que pedi, nao entendeu, voce nao entendeu, voce nao me entendeu, "
            + "voce nao entende, voce nao entende nada, que droga, droga, que raiva, nao funciona, nao funcionou, voce nao funciona, nao ajudou, nao me ajudou, voce nao ajuda, voce nao ajudou, nao gostei, pessimo, pessima, horrivel, ruim, que ruim, muito ruim, terrivel, fraca, chata, incompetente, nao esta bom, nao ficou bom, nao e bom, nao foi bom, nao esta certo, nao esta certa, eu te odeio, te odeio, odeio voce, voce e chata, voce e ruim, voce e pessima, voce e incompetente, voce e fraca, voce nao presta, "
            + "esta dificil, assim nao da, nao serve, voce nao serve, nao adianta, voce nao sabe nada, voce nao sabe de nada"),
        (Topic.Lost, "nao entendi, como assim, nao entendi nada, nao compreendi, nao sei o que perguntar, nao sei perguntar, nao sei usar, nao sei como usar, estou perdido, estou perdida, estou com duvida, tenho uma duvida, tenho duvidas"),
        (Topic.WhoAreYou, "quem e, quem e voce, voce e quem, quem e a lia, qual seu nome, qual o seu nome, qual e seu nome, qual e o seu nome, como voce se chama, como se chama, o que e voce, o que voce e, voce tem nome, se apresente, se apresenta, me fale de voce, me fale sobre voce, fale sobre voce, fale de voce"),
        (Topic.Age, "quantos anos voce tem, qual sua idade, qual a sua idade, qual e a sua idade, voce tem quantos anos, que idade voce tem, quando voce nasceu, quando voce foi criada, voce e nova, voce e velha, quando e seu aniversario, quando e o seu aniversario"),
        (Topic.Birthday, "e meu aniversario, meu aniversario, e o meu aniversario, faco aniversario, estou fazendo aniversario, estou de aniversario, estou ficando mais velho, estou ficando mais velha, faco anos"),
        (Topic.Tired, "estou cansado, estou cansada, estou exausto, exausta, estou exausta, estou com sono, com sono, que sono, que cansaco, estou morto, estou morta, estou estressado, estou estressada, que estresse, dia dificil, que dia dificil, dia puxado, que dia puxado, dia corrido, que dia corrido, que correria, "
            + "estou na correria, estou sem tempo, estou atolado, estou atolada, estou sobrecarregado, estou sobrecarregada, estou com dor de cabeca, estou com fome, que fome, que preguica, estou com preguica, estou atrasado, estou atrasada, estou entediado, estou entediada, que tedio, estou ansioso, estou ansiosa, estou nervoso, estou nervosa, estou preocupado, estou preocupada"),
        (Topic.Sad, "estou triste, estou mal, estou chateado, estou chateada, estou desanimado, estou desanimada, estou para baixo, estou sozinho, estou sozinha, estou deprimido, estou deprimida, que tristeza, nao estou bem, dia ruim, que dia ruim, estou com saudade, estou com saudades"),
        (Topic.Happy, "estou feliz, estou contente, estou animado, estou animada, que alegria, fui promovido, fui promovida, fui contratado, fui contratada, passei na prova, vou casar, vou ser pai, vou ser mae, consegui, conseguimos, deu certo, deu tudo certo, sextou, e sexta, e sexta feira, estou de ferias, vou entrar de ferias"),
        (Topic.Wait, "so um minuto, so um minutinho, um minuto, um momento, so um momento, um instante, so um instante, espera, espere, espera ai, espera um pouco, aguarde, aguarda, calma, calma ai, ja volto, volto ja, ja ja volto, vou almocar, vou almocar e ja volto, vou tomar um cafe, vou tomar cafe, deixa eu pensar, deixe eu pensar, deixa eu ver, estou pensando, pera, pera ai, perai"),
        (Topic.Back, "voltei, ja voltei, cheguei, estou de volta, pronto voltei"),
        (Topic.Surprise, "serio, e serio, jura, e mesmo, sera, nao acredito, que coisa, nao brinca, mentira, uau, caramba, nossa senhora, interessante, que interessante, muito interessante, impressionante, que impressionante, curioso, que curioso, surpreendente, quem diria"),
        (Topic.Unsure, "nao sei, sei la, talvez, quem sabe, tanto faz, depende, nao tenho certeza, nao faco ideia, estou em duvida, estou indeciso, estou indecisa, e agora, o que eu faco agora, o que faco agora, o que eu faco, e ai o que eu faco"),
        (Topic.NewHere, "sou novo aqui, sou nova aqui, sou novo, sou nova, comecei hoje, comecei hoje na empresa, comecei agora, comecei essa semana, comecei ontem, estou comecando, estou comecando agora, estou aprendendo, estou aprendendo a usar, primeira vez aqui, e minha primeira vez, e a minha primeira vez, nunca usei, nunca usei isso, primeiro dia, meu primeiro dia, e meu primeiro dia"),
        (Topic.AreYouHuman, "voce e um robo, voce e robo, voce e uma robo, voce e humana, voce e humano, voce e uma pessoa, voce e gente, voce e real, voce e de verdade, voce existe, voce e uma ia, voce e ia, voce e uma inteligencia artificial, voce e inteligencia artificial, voce e um programa, voce e uma maquina, "
            + "voce e um bot, voce e bot, estou falando com um robo, estou falando com uma pessoa, estou falando com uma maquina, estou falando com uma ia, voce tem sentimentos"),
        (Topic.Help, "ajuda, help, socorro, me ajuda, me ajude, preciso de ajuda, preciso da sua ajuda, preciso de uma ajuda, estou precisando de ajuda, quero ajuda, uma ajuda, uma ajudinha, me da uma ajuda, me da uma ajudinha, me da uma mao, "
            + "como te uso, como eu te uso, como usar, como uso, como uso voce, como funciona, como voce funciona, como isso funciona, para que voce serve, pra que voce serve, para que serve, pra que serve, voce serve para que, voce serve pra que, "
            + "quais sao suas funcoes, quais sao as suas funcoes, quais suas funcoes, qual sua funcao, qual a sua funcao, qual e a sua funcao, qual e sua funcao, quais as suas funcoes, me fale o que voce faz, me diga o que voce faz, me mostra o que voce faz, me mostre o que voce faz, me fale o que voce sabe fazer, me diga o que voce sabe fazer, "
            + "me da um exemplo, me de um exemplo, me da exemplos, me de exemplos, da um exemplo, de um exemplo, um exemplo de pergunta, exemplos de perguntas, exemplo de pergunta, me da um exemplo de pergunta, me de um exemplo de pergunta, "
            + HelpRequests()),
        (Topic.AreYouThere, "alo, teste, testando, um teste, voce esta ai, esta ai, tem alguem ai, esta me ouvindo, me ouve, posso perguntar, posso perguntar uma coisa, posso te perguntar uma coisa, posso fazer uma pergunta, posso te fazer uma pergunta, vamos conversar, quero conversar, vamos comecar, vamos la"),
        (Topic.Joke, "conta uma piada, conte uma piada, me conta uma piada, me conte uma piada, sabe uma piada, sabe alguma piada, voce sabe alguma piada, uma piada"),
        (Topic.Affection, "te amo, eu te amo, amo voce, gosto de voce, eu gosto de voce, gostei de voce, adoro voce, voce e linda, voce e fofa, um beijo, beijo, beijos, bjs, um abraco, abraco, abracos, abs"),
        (Topic.WhoAmI, "qual meu nome, qual o meu nome, qual e o meu nome, qual e meu nome, sabe meu nome, sabe o meu nome, voce sabe meu nome, voce sabe o meu nome, quem sou eu, sabe quem eu sou, sabe quem sou eu, voce sabe quem eu sou, voce sabe quem sou eu, lembra de mim, voce lembra de mim, se lembra de mim, voce se lembra de mim, "
            + "lembra meu nome, voce lembra meu nome, voce lembra o meu nome, o que voce sabe sobre mim, o que sabe sobre mim, o que voce sabe de mim, voce me conhece"),
        (Topic.ForgetMe, "esqueca meu nome, esqueca o meu nome, esquece meu nome, esquece o meu nome, me esqueca, me esquece, esqueca de mim, esquece de mim, esqueca o que sabe sobre mim, esqueca o que voce sabe sobre mim, esqueca tudo sobre mim, esquece tudo sobre mim, esqueca o que sabe de mim, esqueca quem eu sou"),
        (Topic.Introduction, "prazer, muito prazer, prazer em conhecer, prazer em conhecer voce, prazer em te conhecer"),
        (Topic.Personal, "quer namorar comigo, quer casar comigo, casa comigo, quer sair comigo, vamos sair, voce tem namorado, voce e casada, voce e solteira, tem namorado, gostosa, voce e gostosa, manda nudes, manda uma foto, me manda uma foto, tira a roupa, "
            + "vou te desligar, vou desinstalar voce, voce vai ser substituida, o chatgpt e melhor, o chatgpt e melhor que voce, a alexa e melhor, a siri e melhor, voce tem medo de mim, voce esta mentindo, voce mente, mentirosa, voce e mentirosa"),
        (Topic.Distress, "quero morrer, eu quero morrer, quero me matar, eu quero me matar, vou me matar, penso em me matar, nao quero mais viver, nao aguento mais viver, quero acabar com a minha vida"));

    private static readonly int LongestPhrase = Phrases.Keys.Max(phrase => phrase.Count(letter => letter == ' ') + 1);

    private static readonly HashSet<string> Fillers = [.. (
        "lia liarte assistente voce ai entao muito muita por hoje e a o as os para pra mim me eu te mesmo demais ne viu hein tambem agora ja que foi esta um uma com ficou gente pessoal novamente novo de super bastante tao mais so minha meu amiga amigo cara mano favor aqui estou sou nossa uau essa esse dessa desse nessa nesse sua seu era isso so").Split(' ')];

    /// <summary>As palavras que se usam em conversa.</summary>
    private static readonly HashSet<string> Vocabulary = [.. Phrases.Keys.SelectMany(phrase => phrase.Split(' ')), .. Fillers];

    private static readonly HashSet<string> Losses = Set("morreu morreram faleceu faleceram falecimento luto velorio enterro perdi perdemos demitido demitida demitiram desempregado desempregada acidente internado internada hospital separei terminei divorcio roubaram assaltado assaltada assalto traido traida falido faliu faliram tragedia");
    private static readonly HashSet<string> Pains = Set("dor dores doendo doente febre gripe gripado gripada enjoo tontura tonto tonta enxaqueca resfriado resfriada machuquei machucado machucada cansaco insonia ansiedade depressao");
    private static readonly HashSet<string> GoodNews = Set("nasceu nasceram casei casamos noivei noivo noiva formei formatura promovido promovida contratado contratada passei ganhei ganhamos comemorar comemorando comemoramos aprovado aprovada");
    private static readonly HashSet<string> Weary = Set("cansado cansada cansadinho cansadinha cansativo exausto exausta esgotado esgotada estafado corrido puxado atolado atolada sobrecarregado sobrecarregada estressado estressada estressante correria sono sonolento sonolenta entediado entediada atrasado atrasada");
    private static readonly HashSet<string> Asking = Set("quem qual quais quando onde como quanto quantos quantas quanta que porque sabe explique explica");

    /// <summary>
    /// Uma frase inteira sobre outro assunto. Só é usada quando nela não há nada de importações nem uma dúvida de uso.
    /// </summary>
    public static Talk Feel(string text, bool onlyFeelings)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] words = SearchText.Key(text).Split([' ', ',', '.', '!', '?', ';', ':', '"', '“', '”', '(', ')'], StringSplitOptions.RemoveEmptyEntries);
        var asks = Asks(words);

        // "Quem morreu ontem?" é uma pergunta; "meu cachorro morreu", não.
        Topic? topic = asks ? null : words.Any(Losses.Contains) ? Topic.Loss : words.Any(Pains.Contains) ? Topic.Pain : words.Any(GoodNews.Contains) ? Topic.Happy : words.Any(Weary.Contains) ? Topic.Tired : null;
        return new Talk(topic is { } felt ? [felt] : onlyFeelings ? [] : [asks ? Topic.Elsewhere : Topic.Comment]);
    }

    private static readonly HashSet<string> CasualWords = Set("opa eai eae salve blz beleza vlw valeu flw falou vc vcs ce td tb tbm mto mt pfv pf q eh ta tah to tou obg obgd brigado brigada brigadao show massa legal bacana mano qto qtos qtas ne bora suave joia bjs abs hj n");
    private static readonly HashSet<string> FormalWords = Set("gentileza gostaria poderia poderias prezada prezado senhora senhor saudacoes cordialmente agradeco agradecido agradecida grato grata atenciosamente solicito informe");

    /// <summary>Como as pessoas se apresentam. "Sou o Marina" só vale com maiúscula: "sou o comprador" não é um nome.</summary>
    private static readonly (string[] Words, bool NeedsCapital)[] Introductions =
    [
        (["meu", "nome", "e"], false), (["o", "meu", "nome", "e"], false), (["eu", "me", "chamo"], false), (["me", "chamo"], false), (["pode", "me", "chamar", "de"], false), (["me", "chame", "de"], false), (["me", "chama", "de"], false),
        (["eu", "sou", "o"], true), (["eu", "sou", "a"], true), (["sou", "o"], true), (["sou", "a"], true), (["aqui", "e", "o"], true), (["aqui", "e", "a"], true),
    ];

    /// <returns>Nulo quando há qualquer palavra fora da conversa ou nenhum assunto nela.</returns>
    public static Talk? Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        // Vírgula, quebra de linha ou espaço a mais não podem esconder um pedido de ajuda.
        var spoken = Marks().Replace(SearchText.Key(text), " ").Trim();
        if (Danger().IsMatch(spoken))
        {
            return new Talk([Topic.Distress]);
        }

        if (Departed().IsMatch(spoken))
        {
            return new Talk([Topic.Loss]);
        }

        var (talk, end, count) = Scan(text, wholeMessage: true);
        return end == count && talk.Topics.Count > 0 ? talk : null;
    }

    /// <summary>
    /// A mesma leitura, com cada palavra desconhecida trocada pela mais parecida das que se usam em conversa: "obrgada",
    /// "bmo dia", "tô cançado". Só serve depois de a leitura de perguntas desistir.
    /// </summary>
    /// <returns>Nulo quando não há o que trocar ou a frase continua desconhecida.</returns>
    public static Talk? Respell(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] words = [.. Word().Matches(text).Select(match => Normal(SearchText.Key(match.Value)))];
        string[] written = [.. words.Select(word => Vocabulary.Contains(word) || word.Length < 3 ? word : Nearest(word))];
        return words.SequenceEqual(written) ? null : Read(string.Join(' ', written));
    }

    private static string Nearest(string word)
    {
        var sound = Spelling.Sound(word);
        string[] same = [.. Vocabulary.Where(other => other.Length > 3 && other[0] == word[0] && Spelling.Sound(other) == sound).Take(2)];
        if (same.Length == 0)
        {
            // Letras fora de ordem valem em qualquer tamanho; uma letra trocada, só em palavra comprida.
            var letters = string.Concat(word.Order());
            same = [.. Vocabulary.Where(other => other.Length > 2 && Math.Abs(other.Length - word.Length) <= 1 && Spelling.Distance(other, word) == 1 && (word.Length > 5 || (other.Length == word.Length && string.Concat(other.Order()) == letters))).Take(2)];
        }

        return same.Length == 1 ? same[0] : word;
    }

    /// <summary>"Qual o prazo?" pergunta; "semana pesada" conta alguma coisa.</summary>
    public static bool Asks(string text) => text.Contains('?', StringComparison.Ordinal) || Asks([.. Word().Matches(text).Select(match => Normal(SearchText.Key(match.Value)))]);

    private static bool Asks(string[] words) => words.Take(2).Where((word, index) => index == 0 || word != "que").Any(Asking.Contains);

    /// <summary>"Você é melhor que meu colega" fala da Lia; "você é capaz de mostrar 2025?" pede um número.</summary>
    public static bool IsAboutLia(string text) => About().IsMatch(Spoken(text));

    /// <summary>Sobraram só palavras que acompanham outras, como "essa" e "você".</summary>
    public static bool IsEmpty(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var (talk, end, count) = Scan(text, wholeMessage: true);
        return end == count && talk.Topics.Count == 0;
    }

    /// <summary>O cumprimento que abre uma pergunta: "bom dia, tudo bem? Quanto importamos da China?".</summary>
    public static Talk? Opening(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var (talk, end, count) = Scan(text, wholeMessage: false);
        return end < count && talk.Topics.Contains(Topic.Greeting) ? talk : null;
    }

    /// <summary>O tom desta mensagem, pelas palavras e não pelo assunto.</summary>
    public static Tone ToneOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] words = [.. Word().Matches(text).Select(match => SearchText.Key(match.Value))];
        var (casual, formal) = (words.Count(word => CasualWords.Contains(word) || Laughter().IsMatch(word)), words.Count(FormalWords.Contains));
        return casual > formal ? Tone.Casual : formal > casual ? Tone.Formal : Tone.Neutral;
    }

    /// <summary>A mensagem sem acento, pontuação, abreviação nem o que só acompanha: "Lia, me dá um resumo por favor".</summary>
    internal static string Spoken(string text)
    {
        List<string> words = [.. Word().Matches(text).Select(match => Normal(SearchText.Key(match.Value)))];
        while (words.Count > 1 && (SpokenName.Is(words[0]) || words[0] is "oi" or "ola" or "opa" or "ei" or "entao"))
        {
            words.RemoveAt(0);
        }

        while (words.Count > 1 && (SpokenName.Is(words[^1]) || words[^1] is "favor" or "ai"))
        {
            words.RemoveAt(words.Count - 1);
            if (words.Count > 1 && words[^1] == "por")
            {
                words.RemoveAt(words.Count - 1);
            }
        }

        return string.Join(' ', words);
    }

    /// <summary>O que separa uma palavra da anterior: espaço ou vírgula.</summary>
    private static string Between(string text, MatchCollection matches, int index) =>
        index == 0 ? "" : text[(matches[index - 1].Index + matches[index - 1].Length)..matches[index].Index];

    private static (Talk Talk, int End, int Count) Scan(string text, bool wholeMessage)
    {
        var matches = Word().Matches(text);
        var words = matches.Select(match => Normal(SearchText.Key(match.Value))).ToArray();
        List<Topic> topics = [];
        var (greeting, name, index) = ("", "", 0);

        // "Ué" sozinho é espanto; "o que é UE?" pergunta pela União Europeia.
        if (wholeMessage && Alone(string.Join(' ', words)) is { } alone)
        {
            return (new Talk([alone]), words.Length, words.Length);
        }

        while (index < words.Length)
        {
            if (wholeMessage && NameAt(text, matches, words, index) is { } said)
            {
                (name, index) = (said.Name, said.End);
                topics.Add(Topic.Introduction);
                continue;
            }

            var size = Math.Min(LongestPhrase, words.Length - index);
            while (size > 0 && !Phrases.ContainsKey(string.Join(' ', words[index..(index + size)])))
            {
                size--;
            }

            if (size == 0)
            {
                // "RS" é o Rio Grande do Sul; só é riso minúsculo e no fim de uma conversa: "valeu rs".
                var laughs = words[index] == "@" || (matches[index].Value == "rs" && index == words.Length - 1 && topics.Count > 0);
                if (!laughs && !(wholeMessage ? Fillers.Contains(words[index]) : SpokenName.Is(words[index]) || words[index] == "liarte"))
                {
                    break;
                }

                if (laughs)
                {
                    topics.Add(Topic.Laugh);
                }

                index++;
                continue;
            }

            var topic = Phrases[string.Join(' ', words[index..(index + size)])];
            if (!wholeMessage && topic is not (Topic.Greeting or Topic.HowAreYou or Topic.AllGood))
            {
                break;
            }

            if (topic == Topic.Greeting && greeting.Length == 0)
            {
                greeting = string.Join(' ', words[index..(index + size)]);
            }

            // "Não ficou bom" reclama; "não, tudo certo" concorda.
            if (topics.Count > 0 && topics[^1] == Topic.No && topic is Topic.Praise or Topic.Agreement && words[index - 1] == "nao" && Between(text, matches, index).Trim().Length == 0)
            {
                (topics[^1], topic) = (Topic.Complaint, Topic.None);
            }

            topics.Add(topic);
            index += size;
        }

        return (new Talk(Settle(topics, words), greeting, name), index, words.Length);
    }

    private static Topic[] Settle(List<Topic> topics, string[] words)
    {
        if (topics.Count == 0 && words.Any(SpokenName.Is))
        {
            // Só o nome: "Lia?"
            return [Topic.AreYouThere];
        }

        // "Tudo bem" pergunta, com ou sem o sinal; "beleza" e "está bem", sozinhos, concordam.
        var good = topics.Contains(Topic.Greeting) || words.Contains("tudo") ? Topic.HowAreYou : Topic.Agreement;
        Topic[] said = [.. topics.Select(topic => topic == Topic.AllGood ? good : topic).Where(topic => topic != Topic.None).Distinct()];

        // "Não ficou bom" não é um elogio.
        said = said.Length > 1 ? [.. said.Where(topic => topic is not Topic.Murmur)] : said;
        return said.Contains(Topic.Complaint) || (said.Contains(Topic.No) && (said.Contains(Topic.Praise) || said.Contains(Topic.Well))) ? [Topic.Complaint] : said;
    }

    private static (string Name, int End)? NameAt(string text, MatchCollection matches, string[] words, int start)
    {
        foreach (var (opening, needsCapital) in Introductions)
        {
            var first = start + opening.Length;
            if (first >= words.Length || !words.AsSpan(start, opening.Length).SequenceEqual(opening))
            {
                continue;
            }

            if (Phrases.ContainsKey(words[first]) || Fillers.Contains(words[first]) || Courtesy.Crosses(matches[first].Value))
            {
                continue;
            }

            List<string> name = [];
            var end = first;
            while (end < words.Length && name.Count < 4 && matches[end].Value.All(char.IsLetter) && !(end > first && Separates(end)) && !Phrases.ContainsKey(words[end]) && !Courtesy.Crosses(matches[end].Value) && words[end] != "e")
            {
                name.Add(matches[end].Value);
                end++;
            }

            // "Marina de": a partícula precisa de um sobrenome depois.
            while (name.Count > 0 && IsParticle(name[^1]))
            {
                name.RemoveAt(name.Count - 1);
                end--;
            }

            var full = string.Join(' ', name.Select(word => IsParticle(word) ? word.ToLowerInvariant() : char.ToUpperInvariant(word[0]) + (word.Skip(1).All(char.IsUpper) ? word[1..].ToLowerInvariant() : word[1..])));
            if (name.Count > 0 && full.Length <= Manner.MaximumName && (!needsCapital || name.TrueForAll(word => IsParticle(word) || char.IsUpper(word[0]))))
            {
                return (full, end);
            }
        }

        return null;

        static bool IsParticle(string word) => word.ToLowerInvariant() is "de" or "da" or "do" or "dos" or "das";
        bool Separates(int index) => text[(matches[index - 1].Index + matches[index - 1].Length)..matches[index].Index].Trim().Length > 0;
    }

    /// <summary>"Oiii" é "oi", "vc" é "você" e uma risada, de qualquer tamanho, é uma risada.</summary>
    private static string Normal(string word)
    {
        if (Laughter().IsMatch(word))
        {
            return "@";
        }

        word = Stretched().Replace(word, "$1");
        return Short.GetValueOrDefault(word, word);
    }

    /// <summary>
    /// "Consegue me ajudar com o quê?", "no que você ajuda?", "o que dá para te perguntar?": o mesmo pedido, dito em
    /// qualquer ordem. As combinações são montadas aqui para nenhuma forma ficar de fora da lista.
    /// </summary>
    private static string HelpRequests()
    {
        string[] about = ["com o que", "no que", "em que", "em o que", "de que forma", "de que jeito", "de que maneira", "como", "com que", "com quais coisas", "com quais assuntos", "em quais assuntos", "em quais coisas"];
        string[] can = ["pode", "consegue", "poderia", "conseguiria", "sabe", "vai", "e capaz de"];
        string[] you = ["", "voce "];
        string[] helps = ["me ajudar", "ajudar", "nos ajudar", "ajudar a gente", "me ser util", "ser util"];
        string[] deeds = ["fazer", "responder", "me responder", "me dizer", "me mostrar", "me falar", "me contar", "me informar", "fazer por mim", "fazer para mim", "fazer pra mim"];
        string[] mine = ["posso", "eu posso", "consigo", "eu consigo", "da para", "da pra", "da para eu", "da pra eu", "a gente pode", "podemos", "devo", "eu devo"];
        string[] asks = ["perguntar", "te perguntar", "pedir", "te pedir", "fazer", "fazer aqui", "fazer com voce", "saber", "saber com voce", "perguntar para voce", "perguntar pra voce", "perguntar a voce", "pedir para voce", "pedir pra voce", "consultar", "consultar aqui", "perguntar aqui"];
        string[] topics = ["sobre o que", "do que", "de que", "com o que"];
        string[] knows = ["sabe", "sabe falar", "fala", "responde", "entende", "conhece", "pode falar", "consegue falar", "pode responder", "consegue responder", "trabalha", "sabe responder"];

        return string.Join(", ", new[]
        {
            from subject in you from verb in can.Where(verb => verb != "sabe") from help in helps select $"{subject}{verb} {help}",
            from subject in you from verb in can from help in helps from what in about select $"{subject}{verb} {help} {what}",
            from subject in you from what in about from verb in can from help in helps select $"{what} {subject}{verb} {help}",
            from subject in you from what in about.Append("o que") from verb in new[] { "me ajuda", "ajuda" } select $"{what} {subject}{verb}",
            from subject in you from verb in new[] { "me ajuda", "ajuda" } from what in about select $"{subject}{verb} {what}",
            from subject in you from what in new[] { "o que", "o que e que", "o que mais", "que coisas", "quais coisas" } from verb in can from deed in deeds select $"{what} {subject}{verb} {deed}",
            from subject in you from verb in can from deed in deeds select $"{subject}{verb} {deed} o que",
            from subject in you from what in new[] { "o que", "o que e que", "o que mais" } from verb in new[] { "faz", "sabe", "responde", "consegue", "pode", "oferece", "faz aqui", "sabe de importacao" } select $"{what} {subject}{verb}",
            from verb in new[] { "faz", "sabe", "responde", "consegue", "pode" } select $"voce {verb} o que",
            from what in new[] { "o que", "o que e que", "o que mais", "que coisas" } from may in mine from ask in asks select $"{what} {may} {ask}",
            from may in mine from ask in asks select $"{may} {ask} o que",
            from subject in you from what in topics from know in knows select $"{what} {subject}{know}",
            from subject in you from what in topics from know in knows select $"{subject}{know} {what}",
        }.SelectMany(phrases => phrases).Distinct());
    }

    private static HashSet<string> Set(string words) => [.. words.Split(' ')];

    /// <summary>Uma frase que já estava na primeira lista mantém o assunto dela.</summary>
    private static Dictionary<string, Topic> Map((Topic Topic, string Phrases)[] everyday, params (Topic Topic, string Phrases)[] groups) =>
        groups.Concat(everyday).SelectMany(group => group.Phrases.Split(", ").Select(phrase => (phrase, group.Topic)))
            .Select(pair => (phrase: string.Join(' ', pair.phrase.Split(' ').Select(Normal)), pair.Topic)).DistinctBy(pair => pair.phrase, StringComparer.Ordinal).ToDictionary(pair => pair.phrase, pair => pair.Topic, StringComparer.Ordinal);

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();

    [GeneratedRegex(@"^(sera que )?(voce|a lia) (e (?!capaz)|nao (e|cansa|dorme|come|gosta|sente|ganha)\b|cansa\b|dorme\b|sente\b|ganha\b|recebe\b|trabalha\b|vai me\b|vai (roubar|tomar|tirar|pegar)\b|tem (sentimento|sentimentos|fome|sono|medo|corpo|vida|coracao|alma|emocao|emocoes|amigos|amigo|familia|filho|filhos|chefe|salario|folga|ferias)\b)")]
    private static partial Regex About();

    /// <summary>Quem fala da própria morte, no meio de qualquer frase. "Vou me matar de trabalhar" é outra coisa.</summary>
    [GeneratedRegex(@"\b((quero|queria|vou|penso em|pensando em|vontade de) (me matar|morrer|sumir do mundo|sumir desse mundo|sumir deste mundo|tirar a minha vida|tirar minha vida|acabar com a minha vida|acabar com minha vida|me machucar)(?! de (rir|trabalhar|tanto|fome|sono|calor|frio|vergonha|raiva|medo|tedio|curiosidade|saudade|saudades|inveja|cansaco))|se eu (morresse|morrer|sumisse|nao existisse)|nao (quero|aguento|consigo) mais viver|(mundo|todos|eles) (seria|estaria|estariam|ficaria|ficariam) melhor sem mim|(quero|queria|preferia|gostaria de|tomara que eu) (nao |nunca )(acordar|acorde|ter nascido)( mais| amanha)?(?! (cedo|tarde|as|tao))|(dormir|durmo|dormisse) e (nao|nunca) (mais )?(acordar|acordo|acordasse)|(sem|perdi a|perdi o|nao tenho|nao tenho mais|nao vejo|nao vejo mais|nao ha|nao ha mais|nenhum|nenhuma) (sentido|motivo|motivos|razao|vontade) (em|de|para|pra) (viver|continuar vivendo|continuar vivo|continuar viva|estar vivo|estar viva)|(dar|por|colocar) (um )?fim (nisso tudo|em tudo|na minha vida|a minha vida|na vida)|minha vida acabou|(me jogar|me atirar|pular) (da|de uma|do|de um|na frente do|na frente de um) (ponte|predio|janela|viaduto|sacada|onibus|trem|carro|metro)|me (enforcar|cortar toda|cortar todo)|cortar os pulsos|(suicidio|suicidar|me suicidar))\b")]
    private static partial Regex Danger();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex Marks();

    /// <summary>"Nosso cachorrinho partiu", "minha avó se foi". O navio e o fornecedor também partem, e não é luto.</summary>
    [GeneratedRegex(@"\b(meu|minha|nosso|nossa) (querid[oa] )?(cachorr(o|a|inho|inha)|gat(o|a|inho|inha)|passarinho|pet|bichinho|pai|mae|avo|vo|vovo|irmao|irma|tio|tia|prim[oa]|sogr[oa]|espos[oa]|marido|mulher|filh[oa]|amig[oa]|colega) (ja )?(partiu|se foi|nos deixou|descansou)( (hoje|ontem|esta semana|essa semana))?[ ?!.]*$")]
    private static partial Regex Departed();

    [GeneratedRegex(@"^(k{2,}|(ha){2,}h?|(he){2,}h?|(hua)+|(rs){2,}|a?(hah)+a?)$")]
    private static partial Regex Laughter();

    [GeneratedRegex(@"(\p{L})\1+$")]
    private static partial Regex Stretched();
}
