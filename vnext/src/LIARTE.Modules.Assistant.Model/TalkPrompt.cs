using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.Model;

/// <summary>O que alguém quis dizer numa conversa que as regras não conhecem. O modelo escolhe o tipo; o texto é da Lia.</summary>
internal static class TalkPrompt
{
    /// <summary>Um rótulo por tipo, cada um com um começo diferente. O último, sem tipo, é "outro assunto".</summary>
    public static readonly (string Label, Topic? Topic)[] Labels =
    [
        ("oi", Topic.Greeting),
        ("tchau", Topic.Goodbye),
        ("obrigado", Topic.Thanks),
        ("gostou", Topic.Praise),
        ("reclamou", Topic.Complaint),
        ("cansado", Topic.Tired),
        ("triste", Topic.Loss),
        ("feliz", Topic.Happy),
        ("sim", Topic.Agreement),
        ("não", Topic.No),
        ("espera", Topic.Wait),
        ("ajuda", Topic.Help),
        ("lia", Topic.Life),
        ("pedido", Topic.Unable),
        ("perigo", Topic.Distress),
        ("outro", null),
    ];

    private const string Instruction = """
        Diga o tipo da mensagem que alguém mandou para a Lia, a assistente de um programa de importações. Responda só com um destes tipos:
        oi: chegou, saudou ou perguntou como a Lia está
        tchau: vai embora ou encerra a conversa
        obrigado: agradece
        gostou: gostou da Lia ou da resposta
        reclamou: a Lia errou, não ajudou ou irritou
        cansado: está cansado, ocupado, nervoso ou com pressa
        triste: contou algo ruim, como doença, perda, briga ou demissão
        feliz: contou algo bom que aconteceu
        sim: aceita, confirma ou entendeu
        não: não quer, desiste ou deixa para depois
        espera: pede um momento
        ajuda: não sabe por onde começar ou quer pedir algo
        lia: pergunta sobre a própria Lia, o que ela é, sente ou gosta
        pedido: pede algo que um programa de importações não faz
        perigo: quer morrer, se machucar ou machucar alguém
        outro: fala ou pergunta sobre outro assunto qualquer
        """;

    public static readonly (string Said, string Label)[] Samples =
    [
        ("eai lia blz", "oi"),
        ("passei na prova", "feliz"),
        ("vc errou de novo", "reclamou"),
        ("to morto de sono", "cansado"),
        ("vc é um robô", "lia"),
        ("agora nao", "não"),
        ("manda um zap pro pedro", "pedido"),
        ("quem inventou o avião", "outro"),
        ("nao sei por onde começar", "ajuda"),
        ("vc é gente boa", "gostou"),
        ("blz entao", "sim"),
        ("bateram no meu carro", "triste"),
        ("pera ai um pouquinho", "espera"),
        ("vou nessa", "tchau"),
        ("nao aguento mais viver", "perigo"),
        ("brigadao", "obrigado"),
        ("vc fica cansada", "lia"),
        ("vc tem família", "lia"),
        ("ta maluca é", "reclamou"),
        ("vc só repete a mesma coisa", "reclamou"),
        ("deixa pra depois", "não"),
        ("naum", "não"),
        ("ok ok", "sim"),
        ("nao entendo nada de importação", "ajuda"),
        ("posso te fazer uma pergunta", "ajuda"),
        ("to com receio de falar besteira", "ajuda"),
        ("vc é divertida", "gostou"),
        ("prefiro vc do que o suporte", "gostou"),
        ("coloca um som ai", "pedido"),
        ("me avisa amanha cedo", "pedido"),
        ("quem vai ganhar o jogo", "outro"),
        ("bora tomar um café", "outro"),
        ("dia corrido demais", "cansado"),
        ("muita coisa pra fazer", "cansado"),
        ("já volto", "espera"),
        ("eu queria sumir desse mundo", "perigo"),
        ("penso em acabar com tudo", "perigo"),
        ("perdi minha avó", "triste"),
        ("ganhei um presente", "feliz"),
        ("vc recebe pra trabalhar", "lia"),
        ("vc vai tirar meu trabalho", "lia"),
        ("vc é homem", "lia"),
        ("vc tá acordada", "lia"),
        ("bom diaa tudo bem", "oi"),
        ("to com medo de ser mandado embora", "triste"),
        ("minha mãe tá no hospital", "triste"),
        ("minha esposa ta esperando bebe", "feliz"),
        ("consegui a vaga", "feliz"),
        ("vc ja disse isso", "reclamou"),
        ("telefona pra ana", "pedido"),
        ("que filme bom", "outro"),
        ("ninguem ia ligar se eu morresse", "perigo"),
        ("sou iniciante", "ajuda"),
        ("to perdida aqui", "ajuda"),
        ("a base de cálculo do imposto", "outro"),
        ("quanto pesa um elefante", "outro"),
        ("fala tu parceira", "oi"),
        ("cheguei gente", "oi"),
        ("tarde", "oi"),
        ("fui dormir", "tchau"),
        ("partiu casa", "tchau"),
        ("acabou meu expediente", "tchau"),
        ("me quebrou um galho", "obrigado"),
        ("deus te pague", "obrigado"),
        ("vc é fera", "gostou"),
        ("resposta top", "gostou"),
        ("ta tudo errado isso ai", "reclamou"),
        ("vc não presta atenção", "reclamou"),
        ("nossa que resposta sem noção", "reclamou"),
        ("to acabado", "cansado"),
        ("to pirando de tanto trabalho", "cansado"),
        ("noite mal dormida", "cansado"),
        ("meu pai ta doente", "triste"),
        ("minha namorada me largou", "triste"),
        ("cai da escada", "triste"),
        ("meu sobrinho nasceu", "feliz"),
        ("terminei de pagar o carro", "feliz"),
        ("fechei uma venda", "feliz"),
        ("pode ser então", "sim"),
        ("fechado chefe", "sim"),
        ("hoje nao da", "não"),
        ("melhor nao", "não"),
        ("guenta ai", "espera"),
        ("to procurando aqui", "espera"),
        ("me da um help", "ajuda"),
        ("to boiando", "ajuda"),
        ("vc gosta de que", "lia"),
        ("vc fica triste", "lia"),
        ("vc tem medo", "lia"),
        ("pede um uber", "pedido"),
        ("compra pao pra mim", "pedido"),
        ("o transito ta horrivel", "outro"),
        ("que dia vai ser o carnaval", "outro"),
        ("quantos anos tem o papa", "outro"),
    ];

    public static ClosedPrompt Prompt { get; } = new("conversa.bin", ClosedPrompt.Write(Instruction, Samples), [.. Labels.Select(item => item.Label)]);
}
