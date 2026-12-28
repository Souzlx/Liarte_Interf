using System.Text.RegularExpressions;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Escrita de mensagem e fala do dia a dia, traduzidas para as palavras que as regras já conhecem. Só entra aqui o que
/// tem um único sentido em perguntas sobre importações: uma troca errada responderia a outra pergunta.
/// </summary>
internal static partial class Shorthand
{
    /// <summary>Uma palavra abreviada, com os acentos de quando faz diferença: "é" e "nós".</summary>
    private const string AbbreviationTable = """
        oq oque oqe okê oke uq => o que
        dq => de que
        doq doque duq => do que
        noq => no que
        pq pqe porq pork pke => porque
        q ki qe => que
        ql qal kual kal quau qaul qul => qual
        quaiz kuais => quais
        qm kem qem => quem
        qdo qnd qndo qdu kuando qando qnado => quando
        qto qnto qnt qt kto quantu kuanto qunto qaunto qnato quato => quanto
        qta qnta => quanta
        qtos qntos qnts qts => quantos
        qtas qntas => quantas
        ond ondi aonde adonde => onde
        daonde donde => de onde
        vc vce ce tu ocê => voce
        vcs ces => voces
        msm => mesmo
        msma => mesma
        tb tbm tmb tmbm => também
        td tdo => tudo
        tds tdos => todos
        tdas => todas
        dps => depois
        agr agr => agora
        hj hje oje => hoje
        aki aq => aqui
        di => de
        du => do
        nois nóis => nós
        eh => é
        naum nao nn ñ => não
        tah => tá
        tao => estão
        tava tavam => estava
        tamo tamos tamu => estamos
        vlr vl vlrs => valor
        prc prco pco => preço
        qtd qtde qntd qtdd qtds => quantidade
        vol vols => volume
        imp impo => importação
        imps imports => importações
        prod => produto
        prods => produtos
        princ => principais
        pct perc porc => percentual
        part => participação
        med => médio
        max => maximo
        min => minimo
        tri trim => trimestre
        ant => anterior
        comp => compare
        evol => evolução
        hist => histórico
        info => informação
        infos => informações
        orig => origem
        fornec forn => fornecedor
        rel => relatório
        ton kton => tonelada
        tons tonelagem tonelagens => toneladas
        kgs kilo kilos kilograma kilogramas => quilos
        dol dlr => dólar
        korea => coreia
        pls plz plis please pfvr pfvo pfvor porfavor => favor
        obg obgd vlw brigado brigada => obrigado
        ytd => este ano
        vdd => de verdade
        kero kro qro => quero
        preso presso presu => preço
        cm => como
        mando => mandou
        gnt => gente
        mandando enviando fornecendo => vende
        vendendo => vende
        ctz crtz => certeza
        ngm => ninguém
        qqr qlqr => qualquer
        mt mto mta mtos mtas => muito
        neh => né
        sla => sei lá
        importamo importemo => importamos
        compramo compremo => compramos
        gastamo gastemo => gastamos
        pagamo paguemo => pagamos
        trouxemo => trouxemos
        importassao importacaum => importação
        importacoens importassoes => importações
        """;

    /// <summary>Expressões, da mais longa para a mais curta. Sem nada depois da seta, a expressão só enfeita a frase.</summary>
    private const string ExpressionTable = """
        so para confirmar, so pra confirmar, so confirmando, so por curiosidade, por curiosidade, so uma duvida, so pra saber, so para saber =>
        tipo assim, na verdade, na real, de verdade, a proposito, por falar nisso, veja bem, vem ca, e o seguinte, seu lindo, sua linda, meu bem =>
        rapidinho, rapidao, urgente, urgentemente, com urgencia, na correria, por obsequio, por gentileza, por caridade, sem falta, quando puder, se puder, se possivel, se der =>
        a respeito de, no que diz respeito a, no tocante a, referente a, referentes a, acerca de, relativo a, em se tratando de => sobre
        a respeito do, acerca do, referente ao, no que diz respeito ao => sobre o
        a respeito da, acerca da => sobre a
        a respeito dos, acerca dos, referente aos => sobre os
        a respeito das, acerca das, referente as => sobre as

        me ve, me da, me de, me passa, me passe, me arruma, me arranja, me consegue, me descola, me puxa, me levanta, me joga, me solta, me traz, me busca, da para ver, da pra ver, da para voce ver, tem como ver, tem como mostrar, tem como me mostrar, tem como me dizer, tem como me falar, tem como dizer, tem como saber, da para saber, da pra saber, consigo ver, consigo saber, teria como ver, sera que da para ver, sera que da pra ver => me diga
        da uma olhada em, da uma olhada no, da uma olhada na, da uma olhada nos, da uma olhada nas, da uma olhadinha em, da uma olhadinha no, da uma olhadinha na, da uma conferida em, da uma conferida no, da uma conferida na, da uma conferida nos, da uma conferida nas, da uma espiada no, da uma espiada na => diga
        dar uma olhada em, dar uma olhada no, dar uma olhada na, dar uma olhada nos, dar uma olhada nas, dar uma conferida em, dar uma conferida no, dar uma conferida na, dar uma conferida nos, dar uma conferida nas, dar uma espiada no, dar uma espiada na => ver
        bora ver, vamos ver, vamo ver, bora, vamos olhar, simbora ver, cade, cad, kd => diga
        puxa, puxe, puxar, levanta, levante, levantar, confere, confira, conferir, checa, cheque, checar, verifica, verifique, verificar, pesquisa, pesquise, pesquisar, procura, procure, procurar, acha, ache, achar, solta, busca, buscar, extrai, extraia, detalha, detalhe, detalhar => mostre
        joga ai, joga na tela, joga aqui, solta ai, roda ai, bota ai, poe ai, coloca ai, lanca ai => mostre ai
        sera que, sera => 
        estou precisando de, to precisando de, precisava de, vou precisar de => preciso de
        estou precisando do, to precisando do, precisava do, vou precisar do => preciso do
        estou precisando da, to precisando da, precisava da, vou precisar da => preciso da
        estou precisando saber, to precisando saber, precisava saber, necessito saber, me interessa saber, tenho interesse em saber => preciso saber

        quanta grana, quanto dinheiro, quanta bufunfa, quanto de dinheiro, quanto de grana, quanto em dinheiro, quanto deu a conta, quanto foi a conta, quanto custou a conta, quanto ficou a conta => quanto gasto
        grana, dinheiro, montante, quantia, verba => valor
        despesa, desembolso, investimento, dispendio => gasto
        despesas, desembolsos, investimentos => gastos
        torramos, desembolsamos, investimos, despendemos, gastei, desembolsei, investi, torrei, saiu do bolso, saiu do nosso bolso => gastamos
        torrou, desembolsou, investiu, despendeu => gastou
        torraram, desembolsaram, investiram => gastaram
        comprei, adquirimos, adquiri => compramos
        adquiriu => comprou
        adquirido => comprado
        importei => importamos
        paguei => pagamos
        aquisicao => compra
        aquisicoes, compars => compras
        quanto deu => quanto foi
        quanto pesou, quanto pesaram, quanto pesa, quanto pesam => qual o peso
        por quanto sai, por quanto saiu, por quanto esta saindo, por quanto ta saindo, por quanto estava saindo, por quanto chega, por quanto chegou, por quanto esta, por quanto ta, a quanto esta, a quanto ta, a como esta, a como ta, a quanto estava, saindo quanto, saindo a quanto, saindo por quanto, esta quanto, ta quanto, quanto esta, quanto ta => quanto custa
        quanto que esta, quanto que ta, quanto que custa, quanto e que custa, quanto e que esta, quanto e que ta => quanto custa
        em conta, uma pechincha, baratinho, baratinha, baratissimo, baratissima => barato
        salgado, salgada, salgadinho, carissimo, carissima, carinho, carinha, o olho da cara, os olhos da cara, uma fortuna => caro
        salgados, salgadas => caros

        de que lugar, de que lugares, de que canto, de que cantos, de que canto do mundo, de que parte, de que parte do mundo, de que lugar do mundo, de que ponto do mundo, de qual lugar, de quais lugares, de qual parte do mundo, onde e fabricado, onde e fabricada, onde e produzido, onde e produzida, onde e feito, onde e feita => de onde vem
        de onde vem vem => de onde vem
        de onde vem vieram, de onde vem veio => de onde veio
        abastece, supre => fornece
        abastecem, suprem => fornecem
        abasteceu, supriu => forneceu
        abasteceram => forneceram
        esta na frente, ta na frente, ficou na frente, saiu na frente, esta em primeiro lugar, ta em primeiro lugar, ficou em primeiro lugar, esta em primeiro, ta em primeiro, ficou em primeiro, e o numero 1, e o numero um, e a numero 1, e a numero um, e o n 1, domina, dominou, comanda, encabeca, puxa a fila, esta no topo, ta no topo => lidera
        dominam, comandam => lideram
        o destino de, o destino do, o destino da, destino de, destino do, destino da => o estado da
        os destinos de, os destinos do, os destinos da, destinos de, destinos do, destinos da => os estados da
        por destino => por estado
        carro chefe => principal produto
        carros chefe, carros chefes => principais produtos
        maiorais, campeoes de venda => principais
        coisa, coisas => produtos
        desde quando importamos, desde quando compramos, desde quando trazemos, desde quando se importa, desde quando importa, desde quando importam, desde quando entra, desde quando vem, quando comecamos a importar, quando comecamos a comprar, quando comecamos a trazer, quando comecou a importacao, quando comecou a importar, quando comecaram a importar, quando se comecou a importar, quando comecaram as importacoes, quando comecou a compra, a partir de quando importamos, a partir de quando compramos, a partir de quando trazemos, a partir de quando se importa, a partir de quando importa, a partir de quando importam, a partir de quando entra, a partir de quando vem => quando foi a primeira importação de
        ganhou mercado, ganhou espaco, ganhou terreno, ganhou fatia, ganhou participacao => aumentou a participação
        perdeu mercado, perdeu espaco, perdeu terreno, perdeu fatia, perdeu participacao, perdeu de participacao => diminuiu a participação
        ganhou de participacao, ganhou de mercado => aumentou a participação
        panorama, raio x, apanhado, balanco, retrato, visao geral, overview, sintese => resumo
        mais vantajoso, mais vantajosa, mais economico, mais economica, mais em conta, vale mais a pena, compensa mais => mais barato
        que ja pagamos, que ja tivemos, que ja se pagou => de todo o período
        todos os tempos, toda a historia, toda historia => todo o período
        porta de entrada, porta de chegada => porto
        portas de entrada, portas de chegada => portos
        traz de fora, trazemos de fora, vem de fora, compra de fora, compramos de fora, vem la de fora => importamos

        2 propanol => álcool isopropílico
        1 propanol, n propanol => álcool propílico
        propanona, dimetilcetona, acetone => acetona
        butanona, 2 butanona, metil etilcetona => mek
        vinilbenzeno, styrene => estireno
        hidroxido de sodio, naoh => soda cáustica
        dioxido de silicio, sio2 => sílica
        etilenoglicol, etileno glicol, etanodiol, mono etileno glicol => monoetilenoglicol
        butoxietanol, 2 butoxietanol, butil glicol => butilglicol
        etanolamina, mono etanolamina => monoetanolamina
        metilmetacrilato, metacrilato metila => metacrilato de metila
        poliisobuteno, pib => poliisobutileno

        qual que e, qual que foi, qual e que e => qual é
        quais que sao, quais que foram => quais são
        desceu, baixou => caiu
        desceram, baixaram => caíram
        descendo, baixando => caindo
        qual materia prima, quais materia prima, quais materias primas, quais sao as materia prima, quais sao as materias primas => quais produtos
        do ceu =>
        individualmente, separado, separados, separadas, separadamente, um de cada vez, cada um => lado a lado
        como anda, como andam, como vai, como vao, como esta indo, como estao indo => como está
        quero ve, queria ve, preciso ve => quero ver
        deixa eu ve, pra ve, para ve => ver
        quero sabe, queria sabe, preciso sabe => quero saber
        o que aconteceu com, o que houve com, o que rolou com, o que esta acontecendo com, o que esta havendo com, o que ha com, o que deu em => qual a evolução de
        alcool etilico => etanol
        alcool metilico => metanol

        sao palo, sao paolo, san paulo => são paulo

        como se comportou, como se comportaram, como vem se comportando, como tem se comportado, como esta se comportando, aconteceu alguma coisa com, aconteceu algo com => qual a evolução de
        houve alguma mudanca em, houve mudanca em, teve alguma mudanca em, teve mudanca em => qual a evolução de
        houve alguma mudanca no, houve mudanca no, teve alguma mudanca no, teve mudanca no => qual a evolução do
        houve alguma mudanca na, houve mudanca na, teve alguma mudanca na, teve mudanca na => qual a evolução da
        desempenho, comportamento => evolução
        relevancia, importancia, representatividade => participação
        tamanho da importacao, dimensao da importacao => valor da importação
        tamanho das importacoes, dimensao das importacoes => valor das importações
        movimentamos => importamos
        movimentou => importou
        movimentaram => importaram
        movimentado => importado
        com que frequencia, com qual frequencia => quantas vezes
        historicamente => em todo o período
        costuma receber => recebe
        costumam receber => recebem
        chegamos a pagar => pagamos
        chegou a pagar => pagou
        junto com, juntamente com, somado com, somada com, somado a, somada a, junto a => e
        junta, junte, juntar, some, somar, soma ai => total de
        so o numero, somente o numero, apenas o numero => o total
        separa por, separe por, separar por, separando por, separado por, separados por, separada por, separadas por, divide por, divida por, dividir por, agrupa por, agrupe por, agrupar por, agrupado por, agrupados por, agrupadas por, agrupando por, quebra por, quebre por, quebrar por, quebrado por, abra por, abre por, abrir por, aberto por, segmenta por, segmente por, segmentado por, distribua por, distribuido por, distribuidos por, distribuidas por, organizado por, organizados por, organizadas por, desdobra por, desdobre por, discrimine por, discriminado por, discriminados por => por
        no fechamento de, no encerramento de, no exercicio de => em
        no fechamento do, no encerramento do, no exercicio do => no
        compreendido entre, compreendida entre, no intervalo entre => entre
        no intervalo de => de
        me atualiza sobre, me atualize sobre, me situa sobre, me situe sobre, me inteira sobre, me inteire sobre, um pouco mais sobre, um pouco sobre, algo sobre, alguma coisa sobre, mais coisas sobre => sobre
        levando em conta, levando em consideracao => considerando
        levar em conta, levar em consideracao => contar
        com excecao de, a excecao de, com excecao => exceto
        com excecao do, a excecao do => exceto o
        com excecao da, a excecao da => exceto a
        com excecao dos => exceto os
        com excecao das => exceto as
        nao inclua, nao inclui, nao incluir, nao incluindo, nao conte, nao contar, nao contando, nao considere, nao considerar, nao considerando, nao leve em conta => sem
        nao quero a => sem a
        nao quero o => sem o
        com foco em, foco em, focando em, focado em => sobre
        com foco no, foco no, focando no, focado no => sobre o
        com foco na, foco na, focando na, focado na => sobre a
        onde foi parar, onde foram parar => para onde foi
        cara demais => cara
        caro demais => caro
        qual quimico, que quimico, qual substancia, que substancia, qual composto, que composto, qual item, que item => qual produto
        quais quimicos, que quimicos, quais substancias, que substancias, quais compostos, que compostos => quais produtos
        quando devo comprar, quando comprar, quando e melhor comprar, quando e bom comprar, quando devemos comprar, quando vale a pena comprar, qual o melhor momento para comprar, qual o melhor momento pra comprar, qual a melhor epoca para comprar, qual a melhor epoca pra comprar => qual o mês mais barato para comprar
        em que momento, em qual momento, em que epoca, em qual epoca, em que altura => em que mês
        ano corrente, corrente ano => ano atual
        mes corrente, corrente mes => mes atual
        primeira metade => primeiro semestre
        segunda metade => segundo semestre
        no decorrer, no curso, no transcorrer, ao decorrer => durante
        ao longo do tempo, ao longo dos meses, com o passar do tempo, com o passar dos meses, no decorrer do tempo, no decorrer dos meses, de mes em mes, mes por mes, mes apos mes, todo mes, todos os meses => mes a mes
        ate agora, ate aqui, ate o momento, ate hoje, ate o presente momento => 
        nesse momento, neste momento, no momento, hoje em dia, nos dias de hoje, neste exato momento => atualmente

        disparou, explodiu, bombou, saltou, avancou, decolou, valorizou, elevou, deu um salto, deu um pulo, foi nas alturas, foi as alturas, foi la em cima, foi para cima, foi pra cima, engordou, esquentou => subiu
        dispararam, explodiram, bombaram, saltaram, avancaram, decolaram, valorizaram, elevaram => subiram
        disparando, avancando, valorizando, bombando => subindo
        disparada, escalada, avanco, avancos, valorizacao, elevacao => aumento
        despencou, desabou, encolheu, derreteu, afundou, tombou, desvalorizou, retraiu, veio abaixo, foi ladeira abaixo, foi por agua abaixo, esfriou, enxugou, desacelerou => caiu
        despencaram, desabaram, encolheram, derreteram, afundaram, tombaram, desvalorizaram, retrairam => cairam
        despencando, desabando, encolhendo, derretendo => caindo
        tombo, desvalorizacao, retracao, recuo, recuos => queda
        oscilou, flutuou => variou
        oscilaram, flutuaram => variaram
        oscilacao, flutuacao => variacao
        oscilacoes, flutuacoes => variacoes

        bate, confronte, confronta, coloca lado a lado, coloque lado a lado, ponha lado a lado, poe lado a lado, bota lado a lado, compara, faz um comparativo de, faz um comparativo da, faz um comparativo do, faca um comparativo de, faca um comparativo da, faca um comparativo do => compare
        frente a, frente ao, perante, em face de, diante de => em relacao a
        """;

    private static readonly Dictionary<string, string[]> Abbreviations = Table(AbbreviationTable, " ");
    private static readonly Dictionary<string, string[]> Expressions = Table(ExpressionTable, ", ");
    private static readonly int LongestExpression = Expressions.Keys.Max(said => said.Count(letter => letter == ' ')) + 1;

    /// <summary>Palavras que pedem atenção: um chamado, não parte do pedido. "Cara, qual o preço?" não pergunta pelo mais caro.</summary>
    public static readonly HashSet<string> Calls =
        ["mano", "manow", "cara", "vei", "veio", "velho", "amiga", "amigo", "parca", "brother", "bro", "chefe", "chefia", "moca", "querida", "gente", "pessoal", "meu", "minha", "filha", "miga", "fia", "gata", "nossa", "caramba", "poxa", "puxa", "puts", "putz", "eita", "uau", "ixi", "vixe", "ave", "olha", "olhe", "oia", "escuta", "escute", "viu", "seguinte", "alias", "inclusive", "assim", "tipo", "bem", "bom", "veja", "duvida", "pergunta", "pergunta", "e", "uma", "entao", "alo"];

    /// <summary>O que vem depois de "cê": "cê sabe". Sem isso, CE é o Ceará.</summary>
    public static readonly HashSet<string> AfterYou =
        ["sabe", "sabia", "pode", "podia", "poderia", "consegue", "conseguiria", "acha", "tem", "teria", "viu", "ve", "me", "quer", "conhece", "lembra", "entende", "entendeu", "diz", "fala", "mostra", "responde", "ta", "esta", "ai"];

    /// <summary>O que vem depois de "mt" no lugar de "muito". Sem isso, MT é o Mato Grosso.</summary>
    public static readonly HashSet<string> AfterVery =
        ["mais", "menos", "caro", "cara", "caros", "caras", "barato", "barata", "baratos", "baratas", "alto", "alta", "baixo", "baixa", "bom", "boa", "obrigado", "obrigada", "obg", "pouco", "grande", "pequeno"];

    /// <returns>As palavras por extenso, ou nulo quando não é uma abreviação.</returns>
    public static string[]? Word(string key) => Abbreviations.GetValueOrDefault(key);

    /// <returns>A maior expressão conhecida a partir desta posição.</returns>
    public static (int Length, string[] Words)? Expression(IReadOnlyList<string> keys, int start)
    {
        for (var length = Math.Min(LongestExpression, keys.Count - start); length > 0; length--)
        {
            if (Expressions.TryGetValue(string.Join(' ', keys.Skip(start).Take(length)), out var words))
            {
                return (length, words);
            }
        }

        return null;
    }

    /// <summary>"Quantooo" é "quanto". Uma letra só dobrada pode ser da própria palavra.</summary>
    public static string Unstretched(string key) => Stretched().Replace(key, "$1");

    private static Dictionary<string, string[]> Table(string text, string separator) => text.ReplaceLineEndings("\n").Split('\n').Where(line => line.Length > 0)
        .Select(line => line.Split("=>")).SelectMany(parts => parts[0].Trim().Split(separator).Select(said => (Said: SearchText.Key(said.Trim()), Words: parts[1].Split(' ', StringSplitOptions.RemoveEmptyEntries))))
        .Where(pair => pair.Said.Length > 0).DistinctBy(pair => pair.Said).ToDictionary(pair => pair.Said, pair => pair.Words, StringComparer.Ordinal);

    [GeneratedRegex(@"([a-z])\1{2,}")]
    private static partial Regex Stretched();
}
