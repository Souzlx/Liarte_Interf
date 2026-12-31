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
        precso presiso prciso presizo precizo prescisa => preciso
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
        kilo => quilo
        kilos => quilos
        yoy => em relação ao mesmo período do ano passado
        mom => em relação ao mês anterior
        acum => acumulado
        vz => vez
        vzs => vezes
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
        abocanhou, abocanharam => mais comprou
        abocanhou mais, abocanhou a maior parte da, abocanhou a maior parte do, abocanhou a maior fatia da, abocanhou a maior fatia do => mais vendeu
        adquirida, trazida, desembarcada, despachada, desembaracada, nacionalizada, internalizada, descarregada, recebida => importada
        adquiridas, trazidas, desembarcadas, despachadas, desembaracadas, nacionalizadas, internalizadas, descarregadas, recebidas => importadas
        trazido, desembarcado, despachado, desembaracado, nacionalizado, internalizado, descarregado, recebido => importado
        adquiridos, trazidos, desembarcados, despachados, desembaracados, nacionalizados, internalizados, descarregados, recebidos => importados
        proveniente de, provenientes de, procedente de, procedentes de, oriunda de, oriundo de, oriundas de, oriundos de, originaria de, originario de, originarias de, originarios de, com procedencia de => de
        proveniente da, provenientes da, procedente da, procedentes da, oriunda da, oriundo da, oriundas da, oriundos da, originaria da, originario da, originarias da, originarios da => da
        proveniente do, provenientes do, procedente do, procedentes do, oriunda do, oriundo do, oriundas do, oriundos do, originaria do, originario do, originarias do, originarios do => do
        proveniente dos, provenientes dos, procedente dos, oriunda dos, oriundo dos, oriundas dos, oriundos dos => dos
        com destino a, com destino para, destinada a, destinado a, destinadas a, destinados a, destinada para, destinado para, com destino ao, destinada ao, destinado ao => para
        com destino final em => para
        de fora do brasil, de fora do pais, la de fora, do estrangeiro => do exterior
        veio de fora, vieram de fora, chegou de fora, chegaram de fora, trouxemos de fora, compramos de fora, importamos de fora => veio do exterior
        veio de fora da, vieram de fora da => veio fora da
        veio de fora do, vieram de fora do => veio fora do
        fluxo de importacao, fluxo de importacoes, fluxo das importacoes, fluxo da importacao, movimento das importacoes, movimentacao das importacoes, volume de negocios => importacoes
        fluxo, movimentacao => importacoes
        negocios, negocio, transacoes, transacao => importacoes
        retrospectiva, panorama, apanhado, ficha, perfil, radiografia, extrato, dossie, bastidores => resumo
        o passado da => o resumo da
        o passado do => o resumo do
        a estrela, o destaque, a vedete, o xodo, o queridinho, a queridinha => o principal produto
        estrela das importacoes, estrela da importacao => principal produto
        reina na, reina absoluta na, reina sozinha na, impera na => lidera na
        reina no, reina absoluta no, reina sozinha no, impera no => lidera no
        reina nas, reina nos, impera nas, impera nos => lidera as
        reinou na, imperou na => liderou na
        reinou no, imperou no => liderou no
        o rei da, a rainha da, o dono da, a dona da, o maioral da, o maioral na, o todo poderoso da, o chefao da => o principal fornecedor da
        o rei do, a rainha do, o dono do, a dona do, o maioral do, o maioral no, o todo poderoso do, o chefao do => o principal fornecedor do
        flopou, floparam => caiu
        me surpreenda, me surpreende, me conta algo interessante, me conte algo interessante, me conta uma curiosidade, me conte uma curiosidade, conta uma curiosidade, fala alguma coisa, fale alguma coisa, diz alguma coisa, me conta uma novidade => o que mais encareceu este ano
        tiquete medio, ticket medio, tiquete, ticket => preco medio
        resumo executivo, resumo geral, resumao, visao geral, fechamento, consolidado => resumo
        os destaques, destaques => os principais produtos
        como fechou, como fecharam, como terminou, como encerrou, como se saiu => como foi
        mais careiro, mais careira, mais careiros => mais caro
        ncms voces acompanham, ncm voces acompanham, ncms o liarte acompanha, ncms sao acompanhados, ncms acompanhados => produtos voces acompanham
        tenho reuniao amanha e, tenho reuniao hoje e, tenho uma reuniao amanha e, tenho uma reuniao hoje e, tenho uma reuniao e, tenho reuniao e, tenho reuniao amanha, tenho reuniao hoje, tenho uma reuniao, tenho reuniao, estou em reuniao, na reuniao, em reuniao => 
        pelo amor de deus, por amor de deus, se deus quiser, gracas a deus, meu deus, meu deus do ceu, ai meu deus, deus me livre, nossa senhora, minha nossa, pelo amor => 
        minha linda, meu lindo, minha querida, meu querido, meu anjo, minha flor, minha rainha, meu rei, minha princesa, meu amor, meu bem, minha joia => 
        nao sei bem o que quero mas, nao sei bem o que eu quero mas, nao sei direito mas, nao sei bem mas, nao sei explicar mas, nao sei se da mas, nao sei se voce sabe mas => 
        nunca compramos, nunca importamos => ja compramos
        nunca veio, nunca vieram => ja veio
        custaria, custariam => custa
        os parceiros comerciais, parceiros comerciais, nossos parceiros, parceiros de negocio => paises
        negociamos => compramos
        cobra mais caro, cobra caro, cobram mais caro, cobra mais, cobram mais => vende mais caro
        cobra mais barato, cobra barato, cobram mais barato, cobra menos, cobram menos => vende mais barato
        pesou mais no bolso, pesou no bolso, pesaram mais no bolso, doeu no bolso, doeu mais no bolso => custou mais
        qual o vilao dos custos, qual o vilao dos gastos, quais os viloes dos custos, qual o vilao do preco => o que mais encareceu
        brusca, brusco, bruscas, bruscos, abrupta, abrupto, acentuada, acentuado, repentina, repentino, subita, subito, drastica, drastico, significativa, significativo, expressiva, expressivo, relevante, consideravel, gritante, assustadora, assustador, absurda, absurdo, enorme, tremenda, tremendo, baita, ligeira, ligeiro, discreta, discreto => 
        de forma brusca, de forma abrupta, de forma acentuada, de forma repentina, de forma subita, de forma drastica, de forma significativa, de forma expressiva, de forma relevante, de forma consideravel, de forma gritante, de forma assustadora, de forma absurda, de forma enorme, de forma tremenda, de forma baita, de forma ligeira, de forma discreta, de maneira brusca, de maneira abrupta, de maneira acentuada, de maneira repentina, de maneira subita, de maneira drastica, de maneira significativa, de maneira expressiva, de maneira relevante, de maneira consideravel, de maneira gritante, de maneira assustadora, de maneira absurda, de maneira enorme, de maneira tremenda, de maneira baita, de maneira ligeira, de maneira discreta => 
        mais importantes, mais relevantes, mais expressivos, mais expressivas, mais significativos, mais significativas => principais
        pais mais importante, pais mais relevante, pais mais expressivo, pais mais expressiva, pais mais significativo => principal pais
        paises mais importantes, paises mais relevantes, paises mais expressivos, paises mais expressivas, paises mais significativos => principais paises
        produto mais importante, produto mais relevante, produto mais expressivo, produto mais expressiva, produto mais significativo => principal produto
        produtos mais importantes, produtos mais relevantes, produtos mais expressivos, produtos mais expressivas, produtos mais significativos => principais produtos
        estado mais importante, estado mais relevante, estado mais expressivo, estado mais expressiva, estado mais significativo => principal estado
        estados mais importantes, estados mais relevantes, estados mais expressivos, estados mais expressivas, estados mais significativos => principais estados
        porto mais importante, porto mais relevante, porto mais expressivo, porto mais expressiva, porto mais significativo => principal porto
        portos mais importantes, portos mais relevantes, portos mais expressivos, portos mais expressivas, portos mais significativos => principais portos
        fornecedor mais importante, fornecedor mais relevante, fornecedor mais expressivo, fornecedor mais expressiva, fornecedor mais significativo => principal fornecedor
        fornecedores mais importantes, fornecedores mais relevantes, fornecedores mais expressivos, fornecedores mais expressivas, fornecedores mais significativos => principais fornecedores
        origem mais importante, origem mais relevante, origem mais expressivo, origem mais expressiva, origem mais significativo => principal origem
        origens mais importantes, origens mais relevantes, origens mais expressivos, origens mais expressivas, origens mais significativos => principais origens
        sem querer, sem perceber, sem saber, por engano, a toa, atoa, por acaso => 
        esta saudavel, ta saudavel, anda saudavel, vai de vento em popa => vai bem
        se destacou mais, se destaca mais, se destacou, se destacaram, se destacam => lidera
        o que rolou, que rolou, o que rola, o que aconteceu de bom, o que teve de bom, o que aconteceu, que aconteceu, o que ocorreu, o que se passou => o que mudou
        quais as novidades, qual a novidade, alguma novidade, quais novidades => o que mudou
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
        deu quanto, da quanto, deu quantos => quanto foi
        pesa nas => representa nas
        pesa nos => representa nos
        pesa na => representa na
        pesa no => representa no
        quando foi que => quando
        bateu o maior, atingiu o maior, alcancou o maior, chegou ao maior, chegou no maior, registrou o maior => teve o maior
        bateu o menor, atingiu o menor, alcancou o menor, chegou ao menor, chegou no menor, registrou o menor => teve o menor
        crescemos quanto, crescemos, nos crescemos, a gente cresceu, evoluimos => a importação aumentou
        caimos quanto, caimos, encolhemos => a importação diminuiu
        estamos gastando mais, a gente esta gastando mais, a gente ta gastando mais => a importação aumentou
        estamos gastando menos, a gente esta gastando menos, a gente ta gastando menos => a importação diminuiu
        estamos pagando mais caro, estamos pagando mais, a gente esta pagando mais caro, a gente ta pagando mais caro, a gente esta pagando mais, a gente ta pagando mais, pagando mais caro => o preço aumentou
        estamos pagando mais barato, estamos pagando menos, a gente esta pagando mais barato, a gente ta pagando mais barato, a gente esta pagando menos, a gente ta pagando menos, pagando mais barato => o preço caiu
        esta estavel, ta estavel, ficou estavel, estavel, estaveis, estabilizou, estabilizaram => variou
        quase nao veio, quase nao vieram, quase nao entrou, quase nao entraram, quase nao chegou, quase nao chegaram => menos veio
        quase nao importamos, quase nao compramos, quase nao trouxemos => menos importamos
        algum produto novo, tem produto novo, tem algum produto novo, produtos novos apareceram, novos produtos apareceram, produtos novos entraram, produtos novos vieram, que produtos novos apareceram => quais produtos começaram a vir
        algum pais novo, tem pais novo, tem algum pais novo, alguma origem nova, tem origem nova, paises novos apareceram, novos paises apareceram, quais paises novos apareceram, que paises novos apareceram, quais novos paises apareceram => quais países começaram a vender
        quais produtos novos apareceram, quais novos produtos apareceram, quais produtos novos entraram, quais produtos novos vieram => quais produtos começaram a vir
        o que explica, o que justifica, como se explica, qual a explicacao para, qual a explicacao da, qual a explicacao do => por que
        explica essa alta, explique essa alta, explica essa queda, explique essa queda, explica esse aumento, explique esse aumento, explica essa subida, explica essa baixa, explica essa diferenca, explica essa variacao => por que mudou
        a gente usa, que usamos, usamos => importamos
        fecha o ano de, feche o ano de, fecha o mes de, feche o mes de, fecha o ano, feche o ano, fecha o mes, feche o mes => total de
        nome do exportador, nome do fornecedor, nome do importador, nome da empresa, nomes dos exportadores, nomes dos fornecedores, nomes dos importadores, nomes das empresas, qual o nome do exportador, qual o nome do fornecedor => qual empresa
        ncms estao cadastrados, ncms cadastrados, produtos estao cadastrados, produtos cadastrados, ncms tem na base, produtos tem na base, ncms existem, ncms tem => produtos voces acompanham
        preciso mandar, preciso enviar, preciso passar, preciso apresentar, preciso levar, preciso entregar, tenho que mandar, tenho que enviar, tenho que passar, tenho que apresentar, tenho que levar, tenho que entregar => preciso de
        estou numa reuniao, to numa reuniao, estou na reuniao, to na reuniao, estou no meio de uma reuniao, estou entrando numa reuniao, estou entrando em reuniao =>
        quanto sai a tonelada, quanto custa a tonelada, quanto esta a tonelada, quanto ta a tonelada, quanto custou a tonelada, quanto saiu a tonelada, quanto sai o quilo, quanto esta o quilo, quanto ta o quilo, quanto saiu o quilo => qual o preço
        quanto pagamos por quilo, quanto pagamos por quilos, quanto a gente paga por quilos, quanto a gente pagou por quilos, quanto a gente pagou por quilo, quanto pagaram por quilo, quanto pagamos por tonelada, quanto a gente paga por quilo, quanto pagamos no quilo => qual o preço
        faz tempo que nao vem, faz tempo que nao chega, faz tempo que nao entra, faz tempo que nao importamos, faz tempo que nao compramos, faz tempo que nao trazemos, faz tempo que nao trouxemos => quando foi a última importação de
        faz quanto tempo que nao vem, faz quanto tempo que nao chega, faz quanto tempo que nao importamos, quanto tempo faz que nao vem, quanto tempo faz que nao importamos, ha quanto tempo nao vem, ha quanto tempo nao importamos, ha quanto tempo nao chega => quando foi a última importação de
        saber mais sobre, saber mais do, saber mais da, conhecer mais sobre, entender melhor => tudo sobre
        e melhor comprar, melhor comprar, e melhor trazer, melhor trazer, e melhor importar, compensa comprar, compensa trazer, compensa importar, compensa mais comprar, compensa mais trazer => mais barato trazer
        estou achando a, estou achando o, to achando a, to achando o, estou achando, to achando, acho que a, acho que o => será que
        os numero, os numeros todos => os números
        os dado => os dados
        produtos que nao vieram => quais produtos não vieram
        o que sumiu da lista, o que sumiu, quais produtos sumiram, produtos que sumiram => quais produtos deixaram de vir
        paises que sumiram, quais paises sumiram => quais países deixaram de vender
        vendeu mais esse ano, vendeu mais este ano, vendeu mais neste ano, vendeu mais nesse ano => aumentou este ano
        vendeu menos esse ano, vendeu menos este ano, vendeu menos neste ano, vendeu menos nesse ano => diminuiu este ano
        ordena por, ordene por, ordenado por, ordenada por, ordenados por, ordenadas por, classifica por, classifique por, em ordem de => por
        temos guardado, temos guardada, temos guardados, temos em casa, temos armazenado, temos armazenados, temos disponivel => temos no estoque
        nos precos algo estranho => o que mudou nos preços
        quanto estamos pagando no, quanto estao pagando no, quanto a gente esta pagando no, quanto a gente ta pagando no, quanto ta pagando no, quanto esta pagando no, quanto estao cobrando no, quanto tao cobrando no, quanto ta cobrando no, quanto cobram no, quanto estamos pagando pelo, quanto estao pagando pelo, quanto a gente esta pagando pelo, quanto a gente ta pagando pelo, quanto estao cobrando pelo, quanto cobram pelo => qual o preço do
        quanto estamos pagando na, quanto estao pagando na, quanto a gente esta pagando na, quanto a gente ta pagando na, quanto ta pagando na, quanto esta pagando na, quanto estao cobrando na, quanto tao cobrando na, quanto ta cobrando na, quanto cobram na, quanto estamos pagando pela, quanto estao pagando pela, quanto a gente esta pagando pela, quanto a gente ta pagando pela, quanto estao cobrando pela, quanto cobram pela => qual o preço da
        nos ultimos anos, ao longo dos anos, com o passar dos anos => ano a ano
        ve ai, ve ai pra mim, veja ai, olha ai => mostre
        tem dado de, tem os dados de => tem dados de
        aumentos => altas
        minas importa => minas gerais importa
        minas compra => minas gerais compra
        em minas => em minas gerais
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
        quando devo comprar, quando comprar, quando e melhor comprar, quando e bom comprar, quando devemos comprar, quando vale a pena comprar, qual o melhor momento para comprar, qual o melhor momento pra comprar, qual a melhor epoca para comprar, qual a melhor epoca do ano para comprar, qual a melhor epoca do ano pra comprar, melhor epoca do ano para comprar, melhor epoca do ano pra comprar, qual a melhor epoca do ano para importar, qual a melhor epoca do ano pra importar, qual a melhor epoca para importar, qual a melhor epoca pra importar, qual a melhor epoca pra comprar => qual o mês mais barato para comprar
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
