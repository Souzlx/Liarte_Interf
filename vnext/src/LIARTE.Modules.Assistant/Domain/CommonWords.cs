namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Palavras comuns do português que não são do assunto. As que só acompanham a frase ("específico", "exatamente") são
/// deixadas de lado; as que mudam o pedido ("acima", "metade") são conhecidas, mas nunca ignoradas.
/// </summary>
public static class CommonWords
{
    /// <summary>Modo, ênfase, ligação e gentileza: o pedido é o mesmo sem elas.</summary>
    private const string ManyWords = """
        especifico especifica especificos especificas especificamente especificado especificada especificados especificadas especial especiais especialmente particular particularmente
        exato exata exatos exatas exatamente exatidao precisamente precisao certo certa certos certas certinho certinha certamente certeza corretamente correto correta corretos corretas direitinho direito
        detalhado detalhada detalhados detalhadas detalhadamente detalhe detalhes detalhamento minuciosamente minucioso completo completa completos completas completamente completinho integralmente integral plenamente totalmente
        simples simplesmente basico basica basicamente resumidamente resumido resumida breve brevemente rapido rapida rapidamente depressa imediatamente logo calmamente cuidadosamente atentamente
        claramente nitidamente objetivamente objetivo objetiva diretamente direto direta necessariamente obviamente obvio evidentemente evidente naturalmente logicamente logico efetivamente efetivo efetiva realmente verdadeiramente verdade
        justamente propriamente propriamente meramente puramente principalmente sobretudo inclusive igualmente respectivamente respectivo respectiva respectivos respectivas devidamente devido devida consequentemente portanto assim pois porem contudo todavia entretanto entanto embora enfim afinal finalmente
        talvez aproximado aproximada aproximados aproximadamente provavelmente possivelmente possivel possiveis provavel supostamente aparentemente porventura acaso quica eventualmente infelizmente felizmente sinceramente francamente honestamente curiosamente basicamente praticamente novamente outrora
        consideravelmente significativamente notavelmente visivelmente absolutamente disparado geralmente normalmente habitualmente usualmente tradicionalmente comumente individual individuais juntos juntas somados somadas
        interessante interessantes importante importantes relevante relevantes util uteis legal bacana maravilha otimo otima excelente excelentes perfeito perfeita bonito bonita bonitinho organizado organizada organizados organizadas arrumado arrumada arrumadinho limpo limpinho
        necessario necessaria necessarios necessarias desejado desejada desejados desejadas solicitado solicitada solicitados solicitadas pedido pedida mencionado mencionada mencionados mencionadas citado citada citados citadas referido referida indicado indicada tal tais determinado determinada determinados determinadas proprio propria proprios proprias
        oficial oficiais oficialmente publicado publicada publicados publicadas registrado registrada registrados registradas existente existentes encontrado encontrada encontrados encontradas constante constam consta
        gentileza gentilmente cordialmente encarecidamente atenciosamente agradecido agradecida grato grata agradeco agradeceria agradecimento gratidao desculpa desculpe desculpas licenca
        querido prezado prezada prezados caro senhor senhora senhores senhorita doutor doutora professor professora colega colegas amigos amigas
        aquilo naquilo daquilo nele nela neles nelas comigo contigo conosco consigo lhe lhes nosso nossa nossos nossas seu sua seus suas teu tua teus tuas
        algo alguma algum
        ne ta ok okay certo beleza blz entao tipo ah oh eh ue ai opa ei hein hem hum uhum aham pronto pois viu tchau
        """;

    /// <summary>Quem pergunta e por quê. Depois de "por", "cada" ou "qual", seriam um recorte, e por isso não são ignoradas.</summary>
    private const string Context = """
        duvida duvidas questao questoes pergunta perguntas pedido pedidos solicitacao curiosidade curiosidades interesse interesses ajuda ajudinha forcinha mao favorzinho
        ideia ideias nocao visao entendimento conhecimento compreensao esclarecimento explicacao levantamento pesquisa pesquisas busca investigacao diagnostico acompanhamento consulta consultas verificacao conferencia
        reuniao reunioes apresentacao apresentacoes trabalho trabalhos projeto projetos tarefa tarefas estudo estudos diretoria diretor diretora gerente gerencia coordenador coordenadora gestor gestora gestao equipe chefe chefes patrao socio socios supervisor supervisora
        cenario contexto assunto assuntos quesito aspecto aspectos topico topicos item forma maneira modo jeito exemplo exemplos sentido respeito termos funcao
        numerozinho valorzinho precinho listinha tabelinha resuminho pouquinho instante instantinho momentinho minutinho segundinho
        """;

    /// <summary>Verbos de quem pede, procura ou pensa. Não contam nada sobre as importações.</summary>
    private const string RequestVerbs = """
        calcular totalizar estudar analisar avaliar observar examinar investigar averiguar apurar explorar descobrir conhecer entender compreender perceber identificar localizar encontrar achar procurar pesquisar buscar checar conferir verificar confirmar visualizar enxergar olhar
        apresentar exibir demonstrar revelar listar relacionar enumerar citar mencionar referir comentar descrever destacar ressaltar apontar indicar informar relatar esclarecer elucidar detalhar especificar explicitar resumir sintetizar
        gerar montar elaborar preparar organizar levantar obter pegar puxar retornar
        perguntar questionar indagar falar contar conversar responder ajudar auxiliar orientar ensinar explicar
        pensar imaginar acreditar presumir lembrar recordar relembrar esquecer querer desejar gostar adorar necessitar precisar tentar aguardar conseguir permitir deixar interessar costumar incomodar atrapalhar
        """;

    /// <summary>Formas que a conjugação regular não alcança.</summary>
    private const string Irregular = """
        vejo vemos vendo vi vimos visse visto olhada olhadinha espiada conferida faz fazer faco fazemos fazendo fiz fizer fizesse faria fariam faca facam feito feita dou dar damos dando dava dei desse daria daria digo dizendo disse dissesse diria digam falei
        digamos alias tava tavam fiquei espero sei sabemos sabendo soube souber soubesse saberia saiba posso podemos podendo pude puder pudesse poderia poderiam podia possa possam quero queremos querendo quis quiser quisesse queria queriam quer querem queira consigo consiga conseguiu
        pediu pediram solicitou solicitaram perguntou perguntaram peco pede pedir pedindo pedi peca pediria parece parecem pareceu parecia trago trazendo traga tragam ponho poe coloque coloca colocar bote bota botar mostrasse mostraria mostrem estar estando estiver estivesse estaria estarei serei sera sendo fosse seja sejam sido
        vou vamos vamo iria indo ir va tenho tendo tiver tivesse teria teriam tenha tenham haver houver haja sinto sentir chamo chama respondesse suponho suponha obtenho obtenha obtive exponha refiro
        """;

    /// <summary>Várias palavras que, juntas, só acompanham.</summary>
    private const string ManyPhrases = """
        em especifico, em especial, em particular, em detalhe, em detalhes, em geral, em suma, em resumo, em sintese, em tese, em teoria, em principio, em questao, em si, em tempo, em todo caso, em ordem, em ordem decrescente, do maior para o menor, do maior pro menor, em outras palavras, em poucas palavras, em linhas gerais
        de longe, de forma significativa, de forma consideravel, em conjunto, em uma frase, em uma linha, em uma palavra, em poucas linhas, resposta curta, resposta rapida, resposta direta, resposta simples, resposta objetiva
        com precisao, com exatidao, com certeza, com calma, com detalhes, com detalhe, com clareza, com cuidado, com atencao, com carinho, com urgencia, com base nisso, com base nos dados, com isso, com licenca
        de forma especifica, de maneira especifica, de modo especifico, de forma geral, de maneira geral, de modo geral, de forma clara, de maneira clara, de forma simples, de maneira simples, de forma detalhada, de maneira detalhada, de forma resumida, de maneira resumida, de forma completa, de maneira completa, de forma rapida, de maneira rapida, de forma precisa, de maneira precisa, de forma exata, de maneira exata, de forma objetiva, de maneira objetiva, de forma direta, de forma correta, de forma organizada
        de fato, de novo, de preferencia, de antemao, de uma vez, de uma vez por todas, de certa forma, de qualquer forma, de qualquer maneira, de qualquer jeito, de todo jeito, de todo modo, de verdade mesmo, de acordo com a base, de acordo com os dados, de acordo com o comex, segundo o comex, segundo a base, segundo os dados, conforme a base, conforme os dados
        por exemplo, por acaso, por enquanto, por fim, por sinal, por ventura, por assim dizer, por ai, por aqui, por la, por isso, por completo, por inteiro, por alto, por curiosidade mesmo, por agora
        mais especificamente, mais precisamente, mais exatamente, mais ou menos assim, mais uma vez, mais detalhes, mais detalhado, mais detalhada, mais detalhadamente, mais propriamente, mais nada, nada mais
        no caso, neste caso, nesse caso, no geral, no detalhe, no fundo, no fim das contas, no final das contas, ao certo, ao todo, a fundo, a principio, a rigor, a titulo de curiosidade, a fim de saber, a fim de ver
        ou seja, isto e, quer dizer, digamos, digamos assim, vamos dizer, vamos supor, por favorzinho, alias, ao que parece, pelo que parece, pelo que vi, pelo que sei, pelo jeito, pelo visto, se nao me engano, salvo engano, salvo erro, se eu nao me engano, se nao for incomodo, se nao for pedir muito, se for possivel, se der certo, se voce puder, se voce conseguir, assim que puder, assim que possivel, o quanto antes, o mais rapido possivel, sem pressa, sem problema, sem enrolacao, sem rodeios
        o que me interessa e, o que interessa e, o que eu quero e, o que quero e, o que eu quero saber e, o que quero saber e, o que eu preciso e, o que preciso e, o que importa e, o mais importante e, o importante e, o ideal seria, o ideal e, o ponto principal e
        o pessoal do comercial, o pessoal do financeiro, o pessoal da diretoria, o pessoal de compras, o pessoal da logistica, o pessoal, a turma, a galera, o comercial, o financeiro, a controladoria, a contabilidade, o setor de compras, o time de compras, a equipe de compras, o cliente quer saber, um cliente quer saber, o cliente perguntou, um cliente perguntou, o cliente pediu, um cliente pediu
        na duvida, em duvida, uma duvida rapida
        para mim, pra mim, para a gente, pra gente, para o meu chefe, pro meu chefe, para meu chefe, para a diretoria, pra diretoria, para a reuniao, pra reuniao, para uma reuniao, pra uma reuniao, para um relatorio, pra um relatorio, para uma apresentacao, pra uma apresentacao, para um trabalho, para eu ver, pra eu ver, para eu saber, pra eu saber, para eu entender, pra eu entender, para entender, pra entender, para analise, para eu analisar, para eu apresentar
        """;

    /// <summary>"Não sei quanto importamos" pede o número.</summary>
    private const string AskingPhrases = """
        nao sei, eu nao sei, nao sei dizer, nao lembro, nao me lembro, eu nao lembro, nao lembro mais, nao tenho certeza, nao tenho certeza de, nao tenho ideia, nao tenho ideia de, nao faco ideia, nao faco ideia de, nao consigo ver, nao consigo achar, nao consigo encontrar, nao consigo saber, nao consegui ver, nao consegui achar, nao consegui encontrar, nao estou achando, nao estou encontrando, nao to achando, nao achei, nao encontrei
        """;

    /// <summary>Mudam o pedido, ou são de outro assunto. A Lia as conhece e avisa que não sabe usá-las.</summary>
    private const string MeaningfulWords = """
        acima abaixo superior superiores inferior inferiores alem aquem metade dobro triplo quadruplo terco quarto dezena duzia centena milhar milhares milhao milhoes bilhao bilhoes trilhao parcial parcialmente proporcional quase cerca estimado estimada estimativa estimativas
        antes depois apos seguinte seguintes segundo segunda terceiro terceira penultimo penultima antepenultimo resto restante restantes sobra sobras alternado intercalado consecutivo consecutivos consecutivas seguido seguidos seguidas ontem anteontem amanha semana semanas semanal semanais semanalmente quinzena quinzenas quinzenal diario diaria diarios diariamente hora horas minuto minutos feriado feriados natal carnaval pascoa verao inverno outono primavera madrugada
        futuro futura futuros futuramente previsao previsoes previsto prevista previstos projecao projecoes projetado tendencia tendencias expectativa expectativas meta metas orcamento orcado orcada planejado planejada planejamento cenarios simulacao hipotese
        lucro lucros lucratividade margem margens prejuizo prejuizos receita receitas faturamento rentabilidade retorno desconto descontos juros multa multas taxa taxas tributo tributos tributacao imposto impostos aliquota aliquotas icms ipi pis cofins tarifa tarifas subsidio dumping inflacao selic cambio cotacoes bolsa acoes
        nacional nacionais internacional internacionais mundial mundiais global globais local locais interno interna internos internas externo externa externos domestico regional regionais fronteira fronteiras rota rotas trajeto distancia prazo prazos atraso atrasos fila filas armazem armazens deposito depositos galpao terminal terminais transito
        navio navios aviao avioes caminhao caminhoes trem trens container containers conteiner conteineres rodoviario rodoviaria maritimo maritima aereo aerea ferroviario modal modais transporte transportes logistica embarque embarques desembaraco contrato contratos fatura faturas boleto recibo
        puro pura puros puras impuro misturado misturada mistura misturas liquido liquida solido solida gasoso concentrado concentracao concentracoes diluido pureza qualidade qualidades grau densidade viscosidade temperatura volume volumes litro litros galao galoes tambor tambores saco sacos
        novo nova novos novas velho velha velhos velhas antigo antiga antigos antigas moderno normal normais anormal comum justo justa injusto alto alta altos altas baixo baixa baixos baixas grande grandes pequeno pequena pequenos pequenas enorme minimo minima maximo maxima ideal ideais ruim ruins bruto bruta brutos fixo fixa variavel variaveis estavel estaveis instavel constantes regular irregular
        cliente clientes concorrente concorrentes concorrencia marca marcas fabricante fabricantes distribuidor distribuidores revenda varejo atacado consumidor consumidores consumo producao estoque estoques inventario saldo saldos demanda oferta escassez excesso falta crise guerra greve pandemia covid eleicao governo presidente politica lei leis norma normas regra regras acordo acordos sancao sancoes
        pena devo deve devem devemos deveria deveriam deveriamos
        clima tempo chuva sol futebol jogo jogos filme filmes musica musicas comida receitas viagem viagens hotel restaurante medico saude escola faculdade noticia noticias historia historias piada familia casa carro carros
        desvio mediana moda variancia correlacao indice indices percentil quartil amplitude raiz potencia equacao dividido multiplicado somado subtraido diferenca divisao multiplicacao subtracao
        outro outra ambos ambas nenhum nenhuma nada ninguem nunca jamais raramente raro raros poucos poucas pouco pouca varios varias diversos diversas alguns algumas qualquer quaisquer
        norte nordeste sudeste leste oeste centro interior litoral capital capitais
        lider falso falsa verdadeiro ilegal suspeito suspeita erro erros errado errada problema problemas risco riscos seguranca vantagem vantagens desvantagem beneficio
        """;

    /// <summary>Contam um fato sobre as importações; ignorá-los trocaria a pergunta.</summary>
    private const string FactVerbs = """
        dobrar triplicar quadruplicar economizar atrasar adiantar cancelar devolver suspender interromper negociar renegociar contratar produzir fabricar consumir estocar armazenar gastar poupar faltar sobrar
        ultrapassar alcancar atingir bater igualar empatar estabilizar normalizar recuperar substituir trocar migrar concentrar diversificar reduzir ampliar aumentar diminuir crescer compensar valer pretender esperar cair subir perder ganhar vencer liderar
        transportar embarcar descarregar atracar viajar demorar durar nacionalizar tributar taxar pagar receber lucrar revender distribuir misturar diluir processar refinar usar utilizar aplicar servir
        """;

    /// <summary>Mercadorias do dia a dia, que não estão entre os produtos acompanhados.</summary>
    public static readonly HashSet<string> Goods = Set("""
        cafe soja milho trigo arroz feijao acucar sal carne frango peixe leite queijo manteiga azeite vinho cerveja agua suco chocolate biscoito fruta frutas banana maca uva laranja batata tomate cebola alho farinha racao fumo tabaco algodao
        gasolina diesel petroleo querosene carvao gas aco ferro aluminio cobre ouro prata zinco niquel estanho chumbo cimento vidro madeira papel papelao celulose borracha plastico plasticos couro tecido tecidos roupa roupas calcado calcados sapato sapatos bolsas
        celular celulares telefone telefones notebook notebooks televisao televisor geladeira maquina maquinas motor motores pneu pneus bateria baterias chip chips semicondutor semicondutores painel paineis brinquedo brinquedos livro livros moveis cama mesa cadeira
        remedio remedios medicamento medicamentos vacina vacinas cosmetico cosmeticos perfume perfumes sabao shampoo adubo adubos fertilizante fertilizantes agrotoxico agrotoxicos herbicida pesticida semente sementes veiculo veiculos moto motos bicicleta bicicletas aeronave aeronaves
        carro carros onibus trator tratores computador computadores tablet tablets fogao televisores relogio relogios oculos lampada lampadas ferramenta ferramentas parafuso parafusos arma armas cigarro cigarros
        abacaxi abacaxis limao limoes morango morangos manga mangas mamao melancia melao pera peras pessego coco cocos abacate maracuja kiwi cereja cerejas ameixa castanha castanhas amendoim nozes cenoura alface repolho pimentao pepino abobora mandioca aipim beterraba ervilha lentilha aveia cevada cacau
        arvore arvores flor flores girassol girassois cachorro cachorros gato gatos cavalo cavalos boi bois vaca vacas porco porcos galinha galinhas salmao bacalhau camarao camaroes atum sardinha linguica presunto iogurte sorvete pizza bolo pao paes macarrao massa refrigerante refrigerantes cachaca vodka uisque whisky bebida bebidas
        camisa camisas camiseta camisetas calca calcas vestido vestidos casaco casacos jaqueta tenis meias bone colchao colchoes travesseiro toalha toalhas cobertor tapete sofa sofas armario armarios caneta canetas caderno cadernos lapis copo copos prato pratos panela panelas faca facas talheres
        """);

    private static readonly HashSet<string> Mode = [.. Set(ManyWords), .. Set(Irregular), .. Set(RequestVerbs).SelectMany(verb => Forms(verb, tellsFact: false))];
    private static readonly HashSet<string> Settings = Set(Context);

    /// <summary>Também mudam o pedido quando outra palavra pergunta por elas: "por projeto" seria um recorte.</summary>
    private static readonly HashSet<string> Asks = Set("por cada qual quais que quanto quanta quantos quantas principal principais mesmo mesma outro outra primeiro primeira segundo segunda todos todas");

    /// <summary>"Mais interessante" e "não necessário" não são só um jeito de falar.</summary>
    private static readonly HashSet<string> Turns = Set("mais menos maior menor maiores menores melhor pior melhores piores nao nem sem exceto quao tao tirando fora alem");

    private static readonly HashSet<string> Meaningful = [.. Set(MeaningfulWords), .. Set(FactVerbs).SelectMany(verb => Forms(verb, tellsFact: true))];
    private static readonly HashSet<string> Phrases = [.. List(ManyPhrases)];
    private static readonly HashSet<string> Doubts = [.. List(AskingPhrases)];
    private static readonly int LongestPhrase = Phrases.Concat(Doubts).Max(phrase => phrase.Count(letter => letter == ' ')) + 1;

    /// <summary>Uma palavra certa daqui não é corrigida para o nome de um produto.</summary>
    public static bool Knows(string word) => Mode.Contains(word) || Settings.Contains(word) || Meaningful.Contains(word) || Goods.Contains(word) || Associations.Knows(word) || OrdinaryWords.Knows(word) || IsDiminutive(word);

    /// <summary>"Cachorrinho", "cafezinho", "mesinhas": tão comuns quanto a palavra de onde vêm.</summary>
    private static bool IsDiminutive(string word)
    {
        var single = word.EndsWith('s') ? word[..^1] : word;
        if (single.Length < 6 || !(single.EndsWith("inho", StringComparison.Ordinal) || single.EndsWith("inha", StringComparison.Ordinal)))
        {
            return false;
        }

        var root = single[..^4];
        return Knows(root + single[^1]) || Knows(root + "e") || (root[^1] == 'z' && Knows(root[..^1]));
    }

    /// <summary>Uma palavra que só acompanha, conforme a que vem antes.</summary>
    public static bool Accompanies(string word, string previous) =>
        !Meaningful.Contains(word) && !Turns.Contains(previous) && (Mode.Contains(word) || (Settings.Contains(word) && !Asks.Contains(previous)));

    /// <summary>Comum, mas muda o pedido ou é de outro assunto.</summary>
    public static bool Matters(string word) => Meaningful.Contains(word);

    /// <summary>"Especifco": a palavra comum mais próxima, quando só uma letra as separa.</summary>
    public static string? Corrected(string word) =>
        word.Length < 7 ? null : Mode.Where(known => known.Length >= 7 && known[0] == word[0] && Math.Abs(known.Length - word.Length) <= 1 && Spelling.Distance(known, word) == 1).Order(StringComparer.Ordinal).FirstOrDefault();

    /// <returns>Quantas palavras, a partir desta, formam uma expressão que só acompanha, e se ela pergunta: "não sei quanto".</returns>
    public static (int Length, bool Asks) Phrase(IReadOnlyList<string> words, int start)
    {
        ArgumentNullException.ThrowIfNull(words);
        for (var length = Math.Min(LongestPhrase, words.Count - start); length > 1; length--)
        {
            var said = string.Join(' ', words.Skip(start).Take(length));
            if (Phrases.Contains(said) || Doubts.Contains(said))
            {
                return (length, Doubts.Contains(said));
            }
        }

        return (0, false);
    }

    /// <summary>As formas regulares de um verbo. As do passado de outra pessoa ("dobrou") só interessam a quem conta um fato.</summary>
    public static IEnumerable<string> Forms(string verb, bool tellsFact = true)
    {
        var (root, ending) = (verb[..^2], verb[^2]);

        // "Buscar" e "busque", "conhecer" e "conheço", "corrigir" e "corrijo", "alcançar" e "alcance".
        var soft = (ending, root[^1]) switch { ('a', 'c') when verb is not ("alcancar") => root[..^1] + "qu", ('a', 'g') => root + "u", ('e' or 'i', 'g') => root[..^1] + "j", _ => root };
        string[] endings = ending switch
        {
            'a' => ["ar", "ando", "o", "a", "am", "amos", "aria", "ariamos", "ava", "asse"],
            'e' => ["er", "endo", "e", "em", "emos", "eria", "eriamos", "ia", "esse"],
            _ => ["ir", "indo", "e", "em", "imos", "iria", "iriamos", "ia", "isse"],
        };
        string[] past = ending switch { 'a' => ["ou", "aram", "ado", "ada", "ados", "adas"], 'e' => ["eu", "eram", "ido", "ida", "idos", "idas"], _ => ["iu", "iram", "ido", "ida", "idos", "idas"] };
        string[] changed = ending == 'a' ? ["e", "em", "ei"] : ["a", "am", "o"];
        return [.. endings.Select(item => root + item), .. changed.Select(item => soft + item), root + (ending == 'a' ? "ei" : "i"), .. tellsFact ? past.Select(item => root + item) : []];
    }

    private static HashSet<string> Set(string words) => [.. words.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)];

    private static IEnumerable<string> List(string phrases) => phrases.ReplaceLineEndings(",").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
