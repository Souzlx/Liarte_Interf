using System.Text.RegularExpressions;
using LIARTE.Core;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// O vocabulário de quem importa: siglas, documentos, regimes, tributos e fretes. São textos prontos,
/// comparados com páginas do governo e de empresas do setor. Nenhum cita alíquota ou prazo, que mudam.
/// </summary>
public static partial class TradeTerms
{
    /// <summary>Apelidos separados por vírgula, seta e texto. "*" marca palavras do dia a dia da base, que só são definidas quando alguém pergunta o que são.</summary>
    private const string Table = """
        *cif, incoterm cif => CIF é o custo da mercadoria com seguro e frete até o destino: FOB + frete + seguro.
        *fob, incoterm fob => FOB é o valor da mercadoria no embarque, sem o frete e o seguro internacionais.
        *ncm, ncms, nomenclatura comum do mercosul => NCM é a Nomenclatura Comum do Mercosul: o código de 8 dígitos que classifica a mercadoria. Os 6 primeiros vêm do Sistema Harmonizado.
        *sh, sistema harmonizado, sh6, sh 6, hs code => SH é o Sistema Harmonizado, a classificação internacional de mercadorias que dá origem aos 6 primeiros dígitos do NCM.
        *sh4, sh 4, posicao do sh, posicao sh => SH4 são os 4 primeiros dígitos do NCM. Reúne vários produtos parecidos num grupo só.
        *sh2, sh 2, capitulo, capitulos, capitulo do sh => O capítulo são os 2 primeiros dígitos do NCM. O 29, por exemplo, reúne os produtos químicos orgânicos.
        *urf, urfs, local de entrada, unidade da receita federal => URF é a Unidade da Receita Federal onde a carga foi liberada: um porto, um aeroporto ou uma fronteira.
        *comex stat, comexstat, comex => Comex Stat é o portal do governo com as estatísticas do comércio exterior brasileiro.
        *frete, frete internacional => Frete é o custo do transporte internacional da mercadoria até o Brasil. Junto com o seguro, separa o valor FOB do CIF.
        *seguro, seguro internacional => Seguro é o que se paga para cobrir perdas e danos da carga na viagem até o Brasil. Junto com o frete, separa o valor FOB do CIF.
        *pais de origem, origem => País de origem é onde a mercadoria foi produzida, e não onde fica a empresa que vendeu.
        *peso liquido => Peso líquido é o da mercadoria sem a embalagem. É o peso usado na base, em quilos.
        *peso bruto => Peso bruto é o da mercadoria com a embalagem. A base usa o peso líquido, sem ela.
        *importacao, importar => Importação é a entrada de mercadoria estrangeira no país, depois de liberada pela alfândega.
        *exportacao => Exportação é a saída de mercadoria do país para o exterior. A base do LIARTE tem só importações.
        *participacao => Participação é a parte de um país, estado, porto ou produto no total do mesmo recorte.

        *porto, portos => Porto é o local em que navios carregam e descarregam mercadorias. Na base, é uma das unidades em que a carga é liberada.
        *aeroporto, aeroportos => Aeroporto, na base, é uma das unidades da Receita Federal em que a carga é liberada, como Guarulhos e Viracopos.
        *tonelada, toneladas => Uma tonelada tem 1.000 quilos.
        *quilo, quilos, kg, quilograma => Quilo, ou quilograma, é a unidade de peso da base. Mil quilos são uma tonelada.
        *fornecedor, fornecedores => Fornecedor é quem vende a mercadoria. A base mostra o país de origem, não a empresa.
        *importador, importadores => Importador é a empresa que traz a mercadoria para o país. O Comex Stat não identifica quem são.
        *exportador, exportadores => Exportador é a empresa que vende a mercadoria para outro país. O Comex Stat não identifica quem são.
        *cambio, taxa de cambio => Câmbio é o preço de uma moeda em outra, como quantos reais custa um dólar. A base está em dólares e não tem câmbio.
        *dolar => Dólar é a moeda dos Estados Unidos, usada na maior parte do comércio internacional. Todos os valores da base estão em dólares.
        *inflacao => Inflação é a alta geral dos preços ao longo do tempo. A base não desconta a inflação: mostra os valores em dólares de cada mês.
        *logistica => Logística é o planejamento do transporte, da armazenagem e da entrega das mercadorias.
        *conteiner, conteineres, container, containers => Contêiner é a caixa de metal padronizada usada para transportar cargas, em geral de 20 ou 40 pés.
        *cotacao, cotacoes => Cotação é o preço proposto por um fornecedor ou o valor de uma moeda no dia. A base tem só o preço médio do que já foi importado.
        *mercadoria, mercadorias, carga, cargas => Mercadoria é o que se compra e vende; quando está em transporte, costuma ser chamada de carga.
        *mercosul => Mercosul é o bloco de comércio que reúne Argentina, Bolívia, Brasil, Paraguai e Uruguai.
        *uniao europeia, ue => União Europeia é o bloco de 27 países da Europa com mercado comum. Reino Unido, Suíça e Noruega não fazem parte.
        *oriente medio => Oriente Médio é a região entre a Ásia, a África e a Europa, com países como Arábia Saudita, Emirados Árabes, Israel e Turquia.

        incoterm, incoterms => Incoterms são as regras da Câmara de Comércio Internacional que dizem quem paga o frete e o seguro e em que ponto o risco passa do vendedor para o comprador. Os mais citados são EXW, FCA, FOB, CFR, CIF, DAP e DDP.
        exw, ex works => EXW: o comprador retira a mercadoria no local do vendedor e assume custos e riscos a partir dali.
        fca, free carrier => FCA: o vendedor entrega a mercadoria, liberada para exportação, ao transportador escolhido pelo comprador. Daí em diante, frete, seguro e risco são do comprador.
        fas => FAS: o vendedor entrega a mercadoria ao lado do navio, no porto de embarque. Frete, seguro e risco passam ao comprador.
        cfr, c f r, cnf => CFR: o vendedor paga o frete até o porto de destino, e o comprador, o seguro. O risco passa ao comprador quando a carga está a bordo, ainda na origem.
        cpt => CPT: o vendedor paga o frete até o destino, por qualquer transporte. O risco passa ao comprador na entrega ao primeiro transportador.
        cip => CIP: o vendedor paga o frete e um seguro amplo até o destino. O risco passa ao comprador na entrega ao primeiro transportador.
        dap => DAP: o vendedor leva a mercadoria até o destino combinado, sem descarregar. O desembaraço e os tributos de importação ficam com o comprador.
        dpu, dat => DPU: o vendedor leva a mercadoria até o destino e descarrega. Em 2020, tomou o lugar do DAT.
        ddp => DDP: o vendedor entrega a mercadoria no destino com tudo pago, inclusive os tributos de importação.

        siscomex => Siscomex é o sistema pelo qual o governo registra, acompanha e controla o comércio exterior do Brasil.
        portal unico, portal unico siscomex => O Portal Único Siscomex reúne num só lugar os pedidos, documentos e controles de importação e exportação dos vários órgãos do governo.
        di, declaracao de importacao, declaracoes de importacao => DI é a Declaração de Importação, registrada no Siscomex para liberar a mercadoria. A Duimp está tomando o lugar dela.
        dsi, declaracao simplificada de importacao => DSI é a Declaração Simplificada de Importação, usada em casos específicos. A Duimp está tomando o lugar dela.
        duimp, declaracao unica de importacao => Duimp é a Declaração Única de Importação, feita no Portal Único Siscomex. Reúne as informações da carga, dos tributos e das licenças e toma o lugar da DI.
        li, licenca de importacao, licencas de importacao, licenciamento, licenciamento de importacao => LI é a Licença de Importação, exigida para alguns produtos antes do embarque ou do despacho. No Portal Único, esse papel passa para o LPCO.
        lpco => LPCO é o módulo do Portal Único para pedir licenças, permissões, certificados e outros documentos aos órgãos do governo.
        orgao anuente, orgaos anuentes, anuente, anuentes, anuencia => Órgão anuente é o que precisa autorizar a importação de certos produtos, como Anvisa, Ibama, Ministério da Agricultura e Exército.
        catalogo de produtos do siscomex, atributos da duimp => No Portal Único, o catálogo de produtos guarda a descrição de cada mercadoria do importador, para ser usada na Duimp.
        radar, radar siscomex, habilitacao no radar, habilitacao no siscomex => Radar é o nome comum da habilitação que a Receita Federal dá à empresa para operar no comércio exterior.
        oea, operador economico autorizado => OEA é o Operador Econômico Autorizado: empresa certificada pela Receita Federal como de baixo risco, com despacho mais ágil.
        despacho aduaneiro, despacho de importacao, despacho => Despacho aduaneiro é o processo em que a alfândega confere os dados declarados, os documentos e, às vezes, a carga.
        desembaraco, desembaraco aduaneiro => Desembaraço é o fim da conferência aduaneira: a partir dele, a mercadoria está liberada.
        parametrizacao, canal de parametrizacao, canais de parametrizacao, canal de conferencia, canais de conferencia, canais da receita, canal da receita => A parametrização define a conferência de cada carga. Verde: liberação automática. Amarelo: exame dos documentos. Vermelho: documentos e carga. Cinza: também uma investigação de indícios de fraude.
        canal verde => Canal verde: a carga é liberada automaticamente, sem exame de documentos nem da mercadoria.
        canal amarelo => Canal amarelo: a Receita examina os documentos e, se estiver tudo certo, libera sem abrir a carga.
        canal vermelho => Canal vermelho: a carga só é liberada depois do exame dos documentos e da mercadoria.
        canal cinza => Canal cinza: além de documentos e mercadoria, a Receita apura indícios de fraude, inclusive no preço declarado.
        despachante, despachante aduaneiro, despachantes => Despachante aduaneiro é o profissional habilitado pela Receita Federal que cuida da liberação da carga em nome do importador.
        valor aduaneiro, valoracao aduaneira, valoracao => Valor aduaneiro é a base de cálculo do Imposto de Importação. Parte do preço da mercadoria e soma o frete e o seguro até o porto ou aeroporto de chegada.
        nacionalizacao, nacionalizar => Nacionalizar é tornar definitiva a entrada da mercadoria estrangeira no país, com o despacho para consumo.
        conta e ordem, importacao por conta e ordem, por conta e ordem => Na importação por conta e ordem, uma empresa cuida da operação como prestadora de serviço, com o dinheiro de quem é o dono da compra.
        importacao por encomenda, por encomenda, encomendante => Na importação por encomenda, uma empresa importa com recursos próprios para revender a quem já fez a encomenda.
        trading, tradings, trading company => Trading é a empresa que compra e vende no comércio exterior ou faz a importação para outras.
        recinto alfandegado, recintos alfandegados, zona alfandegada => Recinto alfandegado é o local autorizado pela Receita Federal a guardar e movimentar mercadoria sob controle da alfândega.
        porto seco, portos secos, eadi => Porto seco é um recinto alfandegado fora do porto, em geral no interior, onde a carga pode ser armazenada e liberada.
        zona primaria => Zona primária é a área dos portos, aeroportos e fronteiras alfandegados, por onde a carga entra no país.
        zona secundaria => Zona secundária é todo o restante do território, fora dos portos, aeroportos e fronteiras alfandegados. Os portos secos ficam nela.
        zona franca, zona franca de manaus => A Zona Franca de Manaus é uma área com incentivos fiscais para importar, produzir e vender.
        alfandega, aduana => Alfândega é a parte da Receita Federal que controla a entrada e a saída de mercadorias do país.

        drawback => Drawback é o regime que suspende, isenta ou devolve tributos de importação de insumos usados em produtos que serão exportados.
        entreposto, entreposto aduaneiro => Entreposto aduaneiro é o regime que permite guardar mercadoria importada em recinto alfandegado com os tributos suspensos até definir o destino dela.
        admissao temporaria => Admissão temporária é o regime para bens que entram no país por um tempo determinado e depois saem, com tributos suspensos no todo ou em parte.
        transito aduaneiro, dta => Trânsito aduaneiro é o transporte de mercadoria ainda não liberada entre dois pontos do país, sob controle da alfândega e com tributos suspensos.
        regime aduaneiro, regimes aduaneiros, regime especial, regimes especiais, regimes aduaneiros especiais => Regimes aduaneiros especiais suspendem ou reduzem tributos em situações próprias. Entre eles estão drawback, entreposto, admissão temporária e trânsito aduaneiro.

        ii, imposto de importacao => O Imposto de Importação é calculado sobre o valor aduaneiro, com a alíquota que a tarifa dá ao NCM do produto. A base não tem esse valor.
        ipi => IPI é o Imposto sobre Produtos Industrializados, que também pode incidir na importação. A base não tem esse valor.
        pis, cofins, pis cofins, pis e cofins => PIS e Cofins são contribuições federais que também incidem na importação. A reforma tributária coloca a CBS no lugar delas. A base não tem esses valores.
        icms => ICMS é o imposto estadual sobre circulação de mercadorias, cobrado também na importação. A reforma tributária coloca o IBS no lugar dele, aos poucos. A base não tem esse valor.
        cbs, ibs, reforma tributaria => A reforma tributária cria a CBS, federal, no lugar de PIS e Cofins, e o IBS, de estados e municípios, no lugar de ICMS e ISS, com uma transição. Os dois incidem na importação.
        afrmm => AFRMM é o Adicional ao Frete para Renovação da Marinha Mercante, cobrado sobre o frete das cargas que chegam por navio. A base não tem esse valor.
        taxa siscomex, taxa do siscomex => A taxa do Siscomex é cobrada pelo uso do sistema no registro da declaração de importação. A base não tem esse valor.
        antidumping, direito antidumping, anti dumping, dumping, medida antidumping => Dumping é vender para outro país abaixo do preço praticado no mercado de origem. O direito antidumping é a cobrança extra que compensa isso. A base não tem esse valor.
        tec, tarifa externa comum => TEC é a Tarifa Externa Comum do Mercosul: a tabela com a alíquota do Imposto de Importação de cada NCM.
        letec, lista de excecoes a tec, lista de excecao => LETEC é a lista em que o Brasil pode usar um Imposto de Importação diferente do da Tarifa Externa Comum do Mercosul.
        ex tarifario, extarifario => Ex-tarifário é a redução temporária do Imposto de Importação para máquinas e equipamentos de informática e telecomunicação sem produção nacional equivalente.
        tributacao na importacao, tributos na importacao, impostos na importacao, tributos de importacao, impostos de importacao => Na importação podem incidir Imposto de Importação, IPI, PIS, Cofins e ICMS, além do AFRMM e da taxa do Siscomex. A reforma tributária troca parte deles por CBS e IBS. A base não tem esses valores.

        bl, b l, bill of lading, conhecimento de embarque, conhecimento maritimo, conhecimento de transporte => BL é o conhecimento de embarque marítimo: prova o contrato de transporte e o recebimento da carga pelo navio.
        awb, air waybill, conhecimento aereo => AWB é o conhecimento de embarque aéreo, emitido pela companhia aérea ou pelo agente de carga.
        crt, conhecimento rodoviario => CRT é o conhecimento de transporte rodoviário internacional, usado em cargas por caminhão entre países vizinhos.
        fatura comercial, invoice, commercial invoice => Fatura comercial, ou invoice, é o documento da venda: o que foi vendido, a que preço e em que condições.
        proforma, fatura proforma, proforma invoice => Fatura proforma é a proposta que o vendedor envia antes do embarque, com produto, preço e condições. Não substitui a fatura comercial.
        packing list, romaneio, romaneio de carga => Packing list, ou romaneio, descreve como a carga foi embalada: volumes, marcas, pesos e medidas.
        certificado de origem => Certificado de origem comprova onde a mercadoria foi produzida. Serve para usar a redução de imposto prevista em acordos comerciais.
        coa, certificado de analise, laudo de analise => Certificado de análise, ou COA, traz os resultados dos testes de um lote, como pureza e teor de água. Quem fornece é o fabricante.
        fds, fispq, msds, sds, ficha de seguranca, ficha de dados de seguranca => FDS é a ficha com dados de segurança do produto químico: perigos, manuseio, armazenagem e emergência. Antes se chamava FISPQ, e quem fornece é o fabricante.
        numero onu, codigo onu, numero da onu => Número ONU é o código de 4 dígitos que identifica produtos perigosos no transporte.
        cas, numero cas => Número CAS é o registro internacional que identifica cada substância química. Não é o mesmo que o NCM, que classifica a mercadoria.
        carta de credito, lc => Carta de crédito é a garantia de um banco de que o vendedor receberá quando apresentar os documentos combinados.
        contrato de cambio, fechamento de cambio => Contrato de câmbio registra a troca de reais por moeda estrangeira para pagar o fornecedor de fora.
        ptax => Ptax é a taxa de câmbio de referência divulgada pelo Banco Central. A base está em dólares e não tem câmbio.
        hedge => Hedge é uma proteção contra a variação do câmbio ou do preço, feita com contratos financeiros.

        demurrage, sobreestadia, sobre estadia => Demurrage, ou sobreestadia, é a cobrança pelo uso do contêiner além do prazo livre. A base não tem esse valor.
        detention => Detention também é uma cobrança pelo uso do contêiner além do prazo. O contrato define se vale para o tempo fora ou dentro do porto, porque o uso muda conforme o armador.
        free time, freetime, tempo livre => Free time é o prazo em que o contêiner pode ser usado sem cobrança. Costuma ser negociado antes do embarque.
        thc, capatazia, capatazias => Capatazia, ou THC, é a cobrança pela movimentação da carga dentro do porto. A base não tem esse valor.
        estiva => Estiva é a movimentação da carga a bordo do navio. A feita em terra, no porto, é a capatazia.
        fcl, conteiner cheio, container cheio => FCL é o contêiner completo, com a carga de um só importador.
        lcl, carga fracionada, carga consolidada, consolidacao de carga => LCL é a carga que divide o contêiner com as de outros importadores.
        nvocc => NVOCC é a empresa que vende transporte marítimo sem ter navios próprios: reúne cargas e contrata o espaço dos armadores.
        armador, armadores => Armador é a empresa que opera o navio e faz o transporte marítimo.
        agente de carga, agente de cargas, freight forwarder, forwarder => Agente de carga é a empresa que organiza o transporte internacional em nome do importador ou do exportador.
        isotank, isotanque, iso tank => Isotank é um tanque dentro de uma estrutura do tamanho de um contêiner, usado para transportar líquidos a granel.
        flexitank, flexitanque, flexi tank => Flexitank é uma bolsa flexível instalada dentro do contêiner para transportar líquidos não perigosos.
        granel, a granel, carga a granel => Carga a granel é a transportada sem embalagem, direto no tanque ou no porão do navio.
        ibc, conteiner ibc => IBC é um recipiente reutilizável para líquidos, em geral de cerca de 1.000 litros, movimentado por empilhadeira.
        teu, teus => TEU é a medida que equivale a um contêiner de 20 pés.
        transit time, tempo de transito => Transit time é o tempo de viagem entre o embarque e a chegada. A base não tem esse prazo.
        lead time => Lead time é o tempo total entre o pedido e o recebimento da mercadoria. A base não tem esse prazo.
        eta => ETA é a data prevista de chegada. A base só tem o que já foi importado.
        etd => ETD é a data prevista de saída. A base só tem o que já foi importado.
        cubagem => Cubagem é o volume que a carga ocupa, em metros cúbicos. A base só tem o peso líquido, em quilos.
        cabotagem => Cabotagem é o transporte por navio entre portos do mesmo país.
        transbordo => Transbordo é a passagem da carga de um navio, avião ou caminhão para outro no meio do caminho.

        balanca comercial => Balança comercial é a diferença entre o que o país exporta e o que importa. A base do LIARTE tem só importações.
        superavit => Superávit comercial acontece quando o país exporta mais do que importa.
        deficit => Déficit comercial acontece quando o país importa mais do que exporta.
        commodity, commodities => Commodity é uma mercadoria padronizada, com preço formado no mercado internacional, como petróleo e soja.
        procedencia, pais de procedencia, pais de aquisicao => País de procedência é de onde a carga foi embarcada. O de origem, usado na base, é onde ela foi produzida.
        mdic => MDIC é o Ministério do Desenvolvimento, Indústria, Comércio e Serviços, que publica o Comex Stat.
        secex => Secex é a Secretaria de Comércio Exterior, do MDIC. Ela produz as estatísticas do Comex Stat.
        camex, gecex => Camex é a Câmara de Comércio Exterior, que decide as tarifas de importação e as medidas antidumping.
        receita federal, rfb => A Receita Federal cuida da alfândega e dos tributos federais, inclusive na importação.
        antaq => Antaq é a agência que regula portos e transporte por água.
        anvisa => A Anvisa autoriza a importação de produtos ligados à saúde, como remédios, cosméticos e alguns insumos.
        ibama => O Ibama autoriza a importação de produtos com risco ambiental.
        cuci => CUCI é a Classificação Uniforme do Comércio Internacional, usada para comparar estatísticas entre países.
        monomero, monomeros => Monômero é a molécula pequena que, ligada a muitas outras, forma um polímero. O estireno, por exemplo, forma o poliestireno.
        polimero, polimeros => Polímero é o material formado por moléculas pequenas ligadas em cadeia, como plásticos, resinas e borrachas.
        solvente => Solvente é o líquido que dissolve outros materiais. Entre os produtos acompanhados estão acetona, MEK, MIBK e os acetatos.
        tensoativo, surfactante => Tensoativo é a substância que ajuda água e óleo a se misturarem. É a base de detergentes e emulsões.
        plastificante => Plastificante é o aditivo que deixa um plástico mais flexível.
        """;

    /// <summary>Palavras da pergunta em volta do termo.</summary>
    private static readonly HashSet<string> Around = [.. """
        o a os as um uma uns umas de do da dos das no na nos nas em ao e ou x vs versus com sobre para pra que qual quais como por me mim voce lia oi ola bom boa dia tarde noite
        sao eh ser serve servem significa significam significado quer querem dizer diz define defina definir definicao conceito explica explique explicar explicacao ensina ensine sabe saber quero queria gostaria preciso pode poderia consegue diga fale fala falar mostre conta conte entender entende
        diferenca diferencas entre muda funciona funcionam termo sigla palavra expressao nome valor preco isso esse essa este esta tal tipo mesmo exatamente importacao importacoes comercio exterior comex brasil todos todas existe existem tem temos ha aqui la mais menos nao sei lembro duvida duvidas ajuda ajude favor obrigado obrigada
        """.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)];

    private static readonly HashSet<string> Defining = ["significa", "significam", "significado", "define", "defina", "definir", "definicao", "conceito", "explica", "explique", "explicar", "explicacao", "diferenca", "diferencas", "funciona", "funcionam", "serve", "servem", "termo", "sigla", "ensina", "ensine", "entender"];

    /// <summary>"Lia, drawback" é só o termo.</summary>
    private static readonly HashSet<string> Calling = ["lia", "oi", "ola", "ei", "bom", "boa", "dia", "tarde", "noite", "favor", "por"];

    private static readonly Dictionary<string, Term> Terms = Read();
    private static readonly int Longest = Terms.Keys.Max(said => said.Count(letter => letter == ' ')) + 1;

    /// <summary>Todos os textos, para os testes.</summary>
    public static IReadOnlyDictionary<string, string> All { get; } = Terms.ToDictionary(pair => pair.Key, pair => pair.Value.Text, StringComparer.Ordinal);

    /// <summary>"O que é drawback?", "drawback" e "qual a diferença entre CIF e CFR?".</summary>
    /// <returns>Nulo quando a frase pede mais do que o significado.</returns>
    public static string? Define(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var (words, found) = Find(text);
        var rest = words.Where(word => word.Length > 0).ToList();
        if (found.Count is 0 or > 3 || rest.Exists(word => word is "falo" or "ensino" or "digo" or "escrevo" || !Around.Contains(word) && !CommonWords.Accompanies(word, "")))
        {
            return null;
        }

        var asks = rest.Exists(Defining.Contains) || IsWhat().IsMatch(SearchText.Key(text)) || (IsThat().IsMatch(text) && !found.Exists(term => term.IsEveryday && rest.Contains("qual")));
        return asks || (rest.TrueForAll(Calling.Contains) && found.TrueForAll(term => !term.IsEveryday)) ? string.Join(' ', found.Select(term => term.Text).Distinct(StringComparer.Ordinal)) : null;
    }

    /// <summary>Um termo que a base não mede, no meio de uma pergunta que não pôde ser respondida: "quanto pago de demurrage?".</summary>
    public static string? Mentioned(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Find(text).Found.Find(term => !term.IsEveryday && term.Said.Length > 2)?.Text;
    }

    private static (List<string> Words, List<Term> Found) Find(string text)
    {
        // "Di" e "li" são siglas aqui e abreviações no resto da conversa.
        List<string> words = [.. Word().Matches(SearchText.Key(text)).Select(match => match.Value).SelectMany(word => Terms.ContainsKey(word) || Shorthand.Word(word) is not { } written ? [word] : written.Select(SearchText.Key))];
        List<Term> found = [];
        for (var index = 0; index < words.Count; index++)
        {
            for (var length = Math.Min(Longest, words.Count - index); length > 0; length--)
            {
                if (Terms.TryGetValue(string.Join(' ', words.Skip(index).Take(length)), out var term))
                {
                    found.Add(term);
                    words.RemoveRange(index, length);
                    index--;
                    break;
                }
            }
        }

        return (words, found);
    }

    private static Dictionary<string, Term> Read()
    {
        Dictionary<string, Term> terms = new(StringComparer.Ordinal);
        foreach (var line in Table.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(" => ");
            foreach (var said in parts[0].TrimStart('*').Split(", "))
            {
                terms.Add(said, new Term(said, parts[1], line[0] == '*'));
            }
        }

        return terms;
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();

    [GeneratedRegex(@"\b(o que (sao|quer dizer|significa)|oq|oque|que e isso)\b")]
    private static partial Regex IsWhat();

    [GeneratedRegex(@"\b(que|q|qual|oq|oque)\s+(é|eh|É)\b", RegexOptions.IgnoreCase)]
    private static partial Regex IsThat();

    private sealed record Term(string Said, string Text, bool IsEveryday);
}
