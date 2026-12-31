using System.Text.RegularExpressions;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// O que cada assunto do dia a dia tem a ver com importações. Vale quando a pergunta não pôde ser respondida: em vez de
/// pedir que alguém ensine "prazo" ou "imposto", a Lia diz o que a base tem de mais próximo.
/// </summary>
public static partial class Associations
{
    /// <summary>
    /// Um assunto por parágrafo: o texto, "=>" e as palavras; vírgulas separam as expressões. Vence o mais citado e, no empate, o que vem antes.
    /// "!" vale mesmo quando o resto da frase daria um número, que não seria a resposta; "~" não tem relação com importações.
    /// </summary>
    private const string Table = """
        ! A licença depende do NCM. A consulta oficial é o Tratamento Administrativo, no Portal Único Siscomex, e o despachante aduaneiro confirma. A base não tem essa informação. =>
        precisa de licenca, preciso de licenca, precisam de licenca, precisa licenca, exige licenca, exigem licenca, tem que ter licenca, precisa de autorizacao, preciso de autorizacao, preciso de anvisa, preciso de ibama, exige autorizacao, precisa de anvisa, precisa de ibama, precisa de registro na anvisa, e controlada, e controlado, sao controlados, sao controladas, produto controlado, produtos controlados, e proibida, e proibido, e permitida, e permitido, pode ser importada, pode ser importado, posso importar, podemos importar, e legal importar

        ! Para importar, a empresa precisa da habilitação no Radar, do NCM do produto, das licenças exigidas e da declaração no Portal Único Siscomex. Um despachante aduaneiro cuida do processo. Aqui eu mostro preços e origens, como “preço da acetona por país”. =>
        como importar, como importo, como se importa, como faco para importar, como faco pra importar, como fazer para importar, como fazer pra importar, quero importar, quero comecar a importar, quero aprender a importar, como comecar a importar, o que preciso para importar, o que e preciso para importar, passo a passo para importar, passo a passo da importacao, como funciona a importacao, como funciona uma importacao, etapas da importacao, processo de importacao, documentos para importar, documentos da importacao, documentos necessarios, quais documentos

        ! Não separo o que vem de um lugar só. A participação de cada um mostra isso: “qual a participação da China na acetona?”. =>
        so vem da, so vem do, so vem dos, so vem das, so vem de, vem so da, vem so do, vem so dos, vem so de, vem somente da, vem somente do, vem apenas da, vem apenas do, so compram da, so compram do, so compra da, so compra do, so compramos da, so compramos do, so chega da, so chega do, so chega por, so entra por, so entra pelo

        ! Não dou conselho de compra, mas ajudo a comparar: “preço da acetona por país”, “qual o mês mais barato para comprar acetona?” ou “preço da acetona mês a mês”. =>
        na hora de comprar, hora de comprar, momento de comprar, bom momento para comprar, bom momento pra comprar, boa hora para comprar, boa hora pra comprar, vale a pena, vale apena, compensa, compensaria, esta compensando, ta compensando, devo comprar, devemos comprar, devo importar, devemos importar, deveriamos comprar, deveriamos importar, voce recomenda, voce aconselha, voce sugere, voce indicaria, e boa, e bom, e ruim, sao boas, sao bons, presta, prestam, me recomenda, me aconselha, qual sua opiniao, qual a sua opiniao, o que voce acha, e um bom negocio, e bom negocio, bom investimento, e confiavel comprar, posso confiar na china

        ! Cultura geral não é o meu forte. Das importações eu entendo bem: “de onde vem a acetona?”. =>
        descobrimento do brasil, descobrimento da america, independencia do brasil, historia do brasil, historia do mundo, historia da humanidade, proclamacao da republica, abolicao da escravatura, revolucao francesa, revolucao industrial, guerra mundial, guerra fria, imperio romano, idade media, pedro alvares cabral, cristovao colombo, dom pedro, tiradentes, napoleao, getulio vargas, aconteceu em 1500, quantas pessoas moram, quantas pessoas vivem, quantas pessoas tem, quantos paises existem, quantos estados existem, quantos estados tem o brasil, qual a moeda do, qual a moeda da, qual e a moeda do, qual e a moeda da, qual a lingua, que lingua, qual a capital, qual e a capital, a capital do, a capital da, capital de qual, quem descobriu, quem inventou, quem escreveu, quem pintou, quem ganhou o jogo, quem ganhou a copa, quem ganhou ontem, quem foi campeao, quantos habitantes, qual a populacao, qual o maior rio, quantos planetas, quem foi o primeiro presidente, em que ano nasceu, quando nasceu, quando morreu

        ! Como cada produto é feito eu não sei. Sei quanto dele chega e de onde: “de onde vem a acetona?”. =>
        como se fabrica, como fabrica, como fabricar, como fabricam, como e fabricado, como e fabricada, como se produz, como produzir, como produzem, como e produzido, como e produzida, de que e feito, de que e feita, do que e feito, do que e feita, formula quimica, formula molecular

        ! O LIARTE não tem mapas. Posso mostrar o que passou por ali, como “importações pelo porto de Santos”, ou “qual estado mais importa?”. =>
        onde fica, onde ficam, o que e o porto de, o que e o porto do, o que e o aeroporto de, em que estado fica, em que cidade fica, como chego, qual o endereco, em que pais fica, que distancia, qual a distancia, a que distancia

        A base não tem impostos nem alíquotas. Eles dependem do NCM e do estado; confira na Tarifa Externa Comum e com a área fiscal. Tenho o valor, o frete e o seguro: “valor, frete e seguro da acetona em 2025”. =>
        ii ipi icms pis cofins imposto impostos tributo tributos tributacao tributario tributaria tributarios aliquota aliquotas taxa taxas taxado taxada taxar taxacao tarifa tarifas tarifaco sobretaxa isento isenta isencao desoneracao subsidio subsidios incentivo incentivos fiscal fiscais fisco sonegar sonegacao tributar encargo encargos creditos, credito tributario, quanto pago de imposto, carga tributaria

        Para negociar, ajuda comparar com o que o mercado pagou: “preço da acetona por país”, “preço da acetona mês a mês” e “qual o mês mais barato para comprar acetona?”. =>
        negociar negociacao negociacoes negociou barganhar barganha pechinchar argumento argumentos economizar economizamos economizou economizando economia economias reduzir cortar enxugar proposta propostas, e justo, e justa, preco justo, uma cotacao minha

        A base não tem tarifas de porto, armazenagem ou transporte no Brasil. Tenho o frete e o seguro internacionais: “frete da acetona por porto”. =>
        cobra cobram cobrado cobrada cobrar cobranca armazenagem pedagio tarifario, custo portuario, custos portuarios, despesas portuarias, frete interno, frete nacional, frete rodoviario

        A base não tem prazos nem datas de viagem. Tenho o mês em que cada carga foi liberada: “última importação de acetona da China”. =>
        prazo prazos demora demorou demoram atraso atrasos atrasou atrasado atrasada atrasar adiantar adiantado pontual pontualidade entrega entregas entregar entregue entregues chegada chegadas previsto prevista agendamento agendar agenda cronograma calendario viagem viagens trajeto rota rotas caminho percurso itinerario distancia velocidade urgencia espera

        A base não diz como a carga viajou nem em quantos volumes. Tenho o peso em quilos e o local de entrada: “peso da acetona por porto”. =>
        conteiner conteineres container containers navio navios aviao avioes caminhao caminhoes trem trens barco barcos balsa carreta carretas frota veiculo veiculos rodoviario rodoviaria maritimo maritima aereo aerea ferroviario ferroviaria modal modais transporte transportes transportar transportadora transportadoras logistica logistico tambor tambores bombona bombonas saco sacos sacaria bag bags pallet pallets palete paletes caixa caixas embalagem embalagens balde baldes galao galoes garrafa garrafas frasco frascos lata latas tanque tanques cisterna volumes unidade unidades peca pecas embarque embarques embarcado embarcada embarcar embarcacao descarga descarregar atracar atracacao cais pier doca docas berco escala guindaste empilhadeira

        A base mede em quilos e toneladas, não em litros. Para converter, use a densidade da FDS do produto. Tenho, por exemplo, “peso da acetona em 2025”. =>
        litro litros mililitro mililitros metro metros cubico cubicos m3 barril barris libra libras onca densidade tamanho dimensao dimensoes comprimento largura altura

        A base separa por NCM, não por pureza, grau ou marca. Essa informação vem do certificado de análise do fabricante. Aqui dá para comparar o preço médio: “preço da acetona por país”. =>
        pureza puro pura puros puras impuro impura grau graus qualidade qualidades teor concentracao concentrado concentrada concentracoes diluido diluida mistura misturas misturado misturada especificacao especificacoes tecnico tecnica farmaceutico farmaceutica alimenticio alimenticia cosmetico reagente laboratorio lote lotes validade vencimento certificado certificados certificacao certificada iso marca marcas modelo modelos original falsificado falsificada pirata amostra amostras

        Isso está na FDS, a ficha de segurança que o fabricante fornece. A base tem só os números da importação. =>
        perigosa perigoso perigosas perigosos perigo perigos inflamavel inflamaveis toxica toxico toxicas toxicos toxicidade veneno venenoso venenosa explosivo explosiva explosao explode corrosivo corrosiva cancerigeno cancerigena manusear manuseio luva luvas mascara oculos epi epis cheiro cheira odor vazamento vazou incendio fogo queima queimar queimadura ebulicao fusao evapora evaporar evaporacao congela congelar temperatura viscosidade solubilidade soluvel transparente liquido solido gasoso gas molecula atomo composicao reacao reage validade armazenar armazenamento descarte descartar residuo residuos ambiental poluicao poluente sustentavel sustentabilidade reciclar reciclagem, faz mal, ponto de fulgor, ponto de ebulicao, ponto de fusao, formula quimica, meio ambiente

        A base tem o valor importado, não a venda. Lucro, margem e faturamento vêm dos sistemas da empresa. Posso mostrar o que foi pago por quilo: “preço da acetona mês a mês”. =>
        lucro lucros lucrar lucratividade margem margens prejuizo prejuizos faturamento faturar rentabilidade rentavel retorno roi ebitda dre balancete contabil contabilidade markup revenda revender desconto descontos juros multa multas boleto boletos parcela parcelas parcelado parcelamento prestacao divida dividas emprestimo emprestimos financiamento financiar financiado credito debito pagamento pagamentos vencimentos inadimplencia salario salarios comissao comissoes orcamento orcamentos orcado verba verbas meta metas

        Pedidos, contratos e notas ficam nos sistemas da empresa. A base tem os totais publicados por mês: “acetona por país em 2025”. =>
        contrato contratos contratual clausula nota notas nf nfe danfe fatura faturas recibo recibos comprovante comprovantes documento documentos papelada assinatura assinar cadastro cadastrar licitacao licitacoes edital acordo acordos processo processos protocolo, ordem de compra, pedido de compra

        O Comex Stat não identifica empresas. Posso mostrar os países que mais vendem e os estados que mais compram: “quais os principais países da acetona?”. =>
        cliente clientes clientela concorrente concorrentes concorrencia competidor competidores rival rivais fabricante fabricantes fabrica fabricas industria industrias distribuidor distribuidora distribuidores distribuidoras representante representantes parceiro parceiros parceria empresario empresarios cnpj cpf matriz filial filiais multinacional multinacionais basf dow braskem unipar rhodia oxiteno, telefone do fornecedor, contato do fornecedor, email do fornecedor, telefone da empresa, contato da empresa, nossos concorrentes, meus concorrentes

        A base tem só o que foi importado. Produção nacional, consumo e venda interna não estão nela. Posso mostrar “importações por estado em 2025”. =>
        producao produzir produz produzem produziu produzida produzido fabricar fabricado fabricada fabricacao consumo consumir consumidor consumidores demanda oferta escassez excesso abastecimento desabastecimento varejo atacado nacional nacionais domestico domestica pib agronegocio safra colheita plantio reserva reservas jazida refinaria refinarias usinas capacidade

        A base mostra o que já foi importado. Não faço previsões. Para ver a direção até aqui: “preço da acetona mês a mês”. =>
        faltar subira caira aumentara diminuira futuro futura futuros futuras futuramente previsao previsoes prever projecao projecoes projetado projetada tendencia tendencias expectativa expectativas esperado esperada perspectiva perspectivas prognostico planejar planejamento planejado estimar estimativa estimativas estimado cenarios simular simulacao hipotese aposta apostar advinhar adivinhar adivinha, daqui a um, daqui a dois, daqui a tres, daqui a alguns, daqui a pouco, no futuro

        A base mostra os números, não os motivos. Posso mostrar quando mudou e de onde vinha: “em quais meses o preço da acetona caiu?”. =>
        motivo motivos causa causas causou causado culpa culpado consequencia consequencias efeito efeitos impacto impactos influencia influenciou guerra guerras conflito conflitos ataque crise crises recessao pandemia covid greve greves bloqueio embargo sancao sancoes geopolitica geopolitico tensao politica politicas politico politicos governo governos lei leis legislacao decreto norma normas portaria resolucao regulamento regra regras noticia noticias novidade novidades jornal reportagem manchete fofoca

        Para isso eu precisaria de outra fonte: a base tem dólares, sem câmbio, inflação ou bolsa. Os valores que mostro já estão em dólares. =>
        inflacao ipca igpm selic cdi bolsa acoes investir investimento investimentos investidor banco bancos bancario bancaria bitcoin criptomoeda criptomoedas moedas euro euros iuan yuan iene rublo poupanca pix cartao rico rica pobre pobreza riqueza fortuna

        Faço contas com as importações, como somas, médias e comparações: “compare 2024 com 2025”. Conta solta, a calculadora do Windows resolve. =>
        calculadora tabuada raiz quadrada potencia equacao algebra geometria matematica fracao fracoes porcento multiplicar multiplicado multiplicacao dividir dividido divisao subtrair subtracao mediana desvio variancia correlacao regressao estatistica percentil quartil, quanto e uma conta

        Escrever e traduzir textos não é comigo. Trago os números prontos para você usar: “valor e peso por país em 2025”. =>
        traduzir traduza traducao traduz ingles espanhol mandarim frances idioma idiomas lingua redacao redigir redija mail mails email emails carta cartas texto textos poema poemas poesia poesias verso versos rima rimas discurso curriculo tcc programar script macro

        ~ Do tempo lá fora eu não sei. Do tempo das importações, sim: “acetona mês a mês em 2025”. =>
        clima chuva chuvas chover chove choveu chovendo sol ensolarado nublado nuvem nuvens vento ventos ventania tempestade temporal raio raios trovao neve nevar frio fria calor quente umidade verao inverno outono primavera estacoes enchente furacao terremoto estrelas ceu planeta planetas mar oceano praia praias lagoa montanha montanhas floresta florestas natureza, como esta o tempo, como ta o tempo, como vai estar o tempo, previsao do tempo

        ~ De jogo eu não entendo, mas de placar de importação, sim: “quais os 5 maiores países em 2025?”. =>
        futebol jogo jogos jogar jogou jogador jogadores time times gol gols campeonato campeonatos copa libertadores olimpiada olimpiadas torcida torcedor torcer flamengo corinthians palmeiras vasco gremio cruzeiro botafogo fluminense basquete volei tenis natacao corrida corridas correr atleta atletas academia treino treinar treinador esporte esportes esportivo ginastica musculacao bicicleta skate surfe luta lutas lutar boxe xadrez baralho poquer loteria videogame

        ~ Comida não está entre os produtos que acompanho. São químicos, como acetona, estireno e soda cáustica: “quais produtos vocês acompanham?”. =>
        comida comidas comer comeu almoco almocar jantar janta lanche lanches refeicao refeicoes restaurante restaurantes cozinha cozinhar cozinheiro fome fominha bolo bolos torta doce doces salgado salgadinho sobremesa sorvete pizza pizzas hamburguer sanduiche pao paes churrasco feijoada macarrao massa sopa salada tempero temperos pimenta ovo ovos legumes verdura verduras bebida bebidas beber bebeu cachaca vodka uisque refrigerante

        ~ Sobre saúde, quem ajuda é um profissional. Eu cuido dos números de importação. =>
        saude doenca doencas doente doentes doer dores febre gripe tosse virus bacteria cancer diabetes hospital hospitais medico medica medicos medicas enfermeiro enfermeira dentista psicologo psicologa terapia terapeuta cirurgia exame exames sintoma sintomas tratamento tratamentos vacina vacinas dieta dietas emagrecer engordar gravida gravidez cansaco cansado cansada sono dormir dormiu insonia ansiedade ansioso ansiosa depressao deprimido deprimida estresse estressado estressada

        ~ Isso é bonito, mas foge do que eu sei. Se quiser distrair com números: “qual o produto mais caro?”. =>
        amor amores amar amo paixao apaixonado apaixonada apaixonar namorar namorado namorada namoro casamento casar casado casada noivo noiva beijo beijos abraco abracos saudade saudades felicidade feliz felizes alegre alegria triste tristeza chorar choro raiva odio medo coragem esperanca sonho sonhos sonhar solidao sozinho sozinha amizade ciume inveja orgulho vergonha perdao alma espirito vida viver aniversario festa festas

        ~ Para isso, o relógio e o calendário do Windows, no canto da tela, são mais certeiros. Eu conto por mês: “importações do último mês”. =>
        ponteiro feriado feriados natal carnaval pascoa reveillon ferias, que horas sao, que hora e, que horas, qual a hora, que dia e hoje, que dia e amanha, que dia foi ontem, qual a data de hoje, qual a data hoje, que data e hoje, em que ano estamos, em que mes estamos, que ano e esse

        ~ Isso está fora do que eu conheço. Eu respondo sobre importações: “quanto importamos em 2025?”. =>
        presidente presidentes ministro ministros deputado senador prefeito governador eleicao eleicoes partido congresso
        filme filmes cinema serie series novela novelas ator atriz atores famoso famosos famosa artista artistas cantor cantora cantar canta canto musica musicas cancao banda bandas show shows samba rock sertanejo funk pagode violao guitarra piano danca dancar teatro museu museus romance personagem personagens heroi herois desenho desenhos desenhar pintar pintura foto fotos fotografia video videos youtube instagram facebook tiktok twitter whatsapp telegram internet site sites blog influenciador piada piadas charada charadas adivinhacao magica magico
        deus jesus igreja igrejas biblia religiao religioso religiosa rezar oracao padre pastor missa culto pecado inferno paraiso anjo anjos diabo horoscopo signo signos astrologia taro
        escola escolas faculdade universidade colegio aula aulas aluno aluna alunos vestibular enem curso cursos estudante estudantes lapis caneta canetas caderno cadernos mochila lousa geografia fisica biologia filosofia sociologia
        cachorro cachorros cao caes gato gatos passaro passaros peixinho cavalo cavalos vaca vacas boi bois porco porcos galinha galinhas pato ovelha cabra leao tigre elefante macaco cobras rato ratos coelho tartaruga abelha formiga mosca mosquito aranha borboleta bicho bichos animal animais pet pets
        flor flores girassol girassois margarida planta plantas arvore arvores jardim jardins grama mato galho fruto horta
        apartamento sala banheiro quintal garagem telhado parede paredes janela janelas porta portas chao piso escada sofa cama mesa cadeira cadeiras armario gaveta geladeira fogao panela panelas prato pratos copo copos garfo faca colher xicara toalha lencol travesseiro cobertor tapete cortina espelho lampada vassoura chave chaves relogio
        roupa roupas camisa camisas camiseta calca calcas saia vestido vestidos blusa casaco jaqueta sapato sapatos meia meias bone chapeu cinto anel brinco perfume maquiagem batom esmalte cabelo cabelos barba unha unhas
        corpo cabeca cabecas rosto olho olhos nariz boca orelha dente dentes pescoco ombro braco bracos cotovelo dedo dedos peito barriga costas perna pernas joelho coracao cerebro sangue osso ossos pele musculo musculos
        rua ruas avenida bairro bairros praca parque parques shopping loja lojas padaria farmacia delegacia policia policial policiais bombeiro bombeiros ladrao ladroes roubo roubar crime crimes prisao cadeia advogado advogados juiz juiza justica
        carro carros moto motos onibus taxi uber motorista motoristas viajar turismo turista hotel hoteis passagem passagens passaporte mala malas

        Mostro a lista em ordem, e a posição de cada um aparece nela: “maiores fornecedores de acetona em 2025”. =>
        segundo segunda terceiro terceira quarto quinto sexto setimo oitavo nono decimo penultimo penultima, em segundo, em terceiro, vem depois

        Não filtro por um valor mínimo ou máximo. Mostro do maior para o menor: “importações de acetona por mês em 2025”. =>
        acima abaixo limite minimamente superiores inferiores ultrapassa ultrapassou ultrapassam ultrapassaram excede excedeu supera quase aproximadamente beirando, mais de, menos de, maior que, menor que, acima de, abaixo de

        Diga o começo e o fim do período: “importações de janeiro a março de 2025”. =>
        antes depois durante inicio comeco meados final fim posterior posteriores previo, antes de, depois de, no verao, no inverno, no outono, na primavera, na pascoa, no natal, no carnaval, no reveillon, no ano novo, nas ferias, durante a pandemia, na pandemia, na epoca da pandemia, antes da pandemia, depois da pandemia, no fim do ano, no comeco do ano, decada passada, seculo passado, na decada, no seculo

        Comparo dois períodos e mostro a diferença: “compare 2024 com 2025”. =>
        metade dobro triplo dobrou dobraram triplicou triplicaram falta faltam faltou sobrou sobra bater bateu recorde recordes, ja passamos, ja superamos, ja batemos, ja ultrapassamos, passamos do ano passado

        Para ver tudo, sem escolher, pergunte pela lista: “países que vendem acetona em 2025”. =>
        qualquer quaisquer alguns algumas algum alguma nenhum nenhuma ninguem alguem poucos poucas varios varias outro outra outros outras resto restante demais nada nunca

        O preço de costume é a média: “preço médio da acetona em 2025”. =>
        normal normais padrao comum tipico tipica tipicos habitual costumeiro razoavel ideal aceitavel

        Para os estados, diga a região: “importações da região Norte em 2025”. =>
        norte

        Mostro quem começou e quem parou de vender: “quais países começaram a vender acetona em 2025?”. =>
        novo nova novos novas novato novatos estreante estreantes inedito inedita recente recentes

        Separo por produto, país, estado, local de entrada e mês: “importações de acetona por estado em 2025”. =>
        projeto projetos departamento departamentos setor setores area areas segmento segmentos categoria categorias grupo grupos linha linhas tipo tipos classe classes colecao numero numeros usa usam utiliza usado usada finalidade aplicacao

        A base é mensal. Não separa dia, semana nem hora. Posso mostrar mês a mês, como “acetona mês a mês em 2025”. =>
        dia dias diario diaria diarios diarias diariamente semana semanas semanal semanais semanalmente quinzena quinzenas quinzenal quinzenalmente hora horas horario horarios minuto minutos ontem anteontem amanha madrugada domingo sabado, fim de semana
        """;

    /// <summary>Quem costuma pedir ou receber a informação: "minha avó quer saber" e "para o meu primo" não mudam a pergunta.</summary>
    private const string PeopleTable = """
        pai mae papai mamae filho filha filhos filhas irmao irma irmaos irmas avo avos vovo vovos tio tia tios tias primo prima primos primas sobrinho sobrinha neto neta marido esposa esposo mulher homem namorado namorada noivo noiva sogro sogra cunhado cunhada genro nora padrinho madrinha afilhado familia
        amigo amiga amigos amigas colega colegas vizinho vizinha vizinhos chefe chefes chefinho patrao patroa gerente gerentes diretor diretora diretores coordenador coordenadora supervisor supervisora gestor gestora encarregado encarregada funcionario funcionaria funcionarios estagiario estagiaria secretaria secretario analista analistas comprador compradora compradores consultor consultora auditor auditora contador contadora advogado advogada engenheiro engenheira professor professora orientador orientadora aluno aluna cliente clientes socio socia socios
        pessoal galera turma equipe time comercial financeiro diretoria presidencia gerencia controladoria contabilidade marketing juridico
        """;

    private static readonly Subject[] Subjects = Read();
    private static readonly HashSet<string> Asides = [.. Subjects.Where(subject => subject.IsAside).SelectMany(subject => subject.Words)];
    private static readonly HashSet<string> Work = [.. Subjects.Where(subject => !subject.IsAside).SelectMany(subject => subject.Words)];

    /// <summary>Pessoas e áreas da empresa.</summary>
    public static readonly HashSet<string> People = [.. PeopleTable.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>Uma palavra comum, de qualquer assunto: não é nome de produto escrito errado nem precisa ser ensinada.</summary>
    public static bool Knows(string word) => Work.Contains(word) || Asides.Contains(word) || People.Contains(word);

    /// <summary>O texto fala de um assunto sem relação com importações.</summary>
    public static bool IsElsewhere(string message) => Subjects.Any(subject => subject.IsAside && subject.Message == message);

    /// <summary>Todas as palavras, para os testes.</summary>
    public static IEnumerable<string> All => [.. Work, .. Asides, .. People];

    /// <summary>Todos os textos, para os testes.</summary>
    public static IReadOnlyList<string> Messages { get; } = [.. Subjects.Select(subject => subject.Message)];

    /// <param name="text">O que foi escrito.</param>
    /// <param name="comesFirst">Só os assuntos em que um número não seria a resposta.</param>
    /// <returns>Nulo quando nenhuma palavra lembra um assunto conhecido.</returns>
    public static string? Find(string text, bool comesFirst = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        string[] words = [.. Word().Matches(Greeting().Replace(SearchText.Key(text), "")).Select(match => match.Value).SelectMany(word => Shorthand.Word(word) is { } written ? written.Select(SearchText.Key) : [word])];
        var said = $" {string.Join(' ', words)} ";
        if (comesFirst && Choice().IsMatch(said))
        {
            return null;
        }

        if (!comesFirst && Sum().IsMatch(text))
        {
            said += "quanto e uma conta ";
        }

        // "Estão me cobrando 900 dólares a tonelada."
        if (!comesFirst && Quote().IsMatch(SearchText.Key(text)))
        {
            said += "uma cotacao minha uma cotacao minha ";
        }

        return Subjects.Where(subject => subject.ComesFirst == comesFirst)
            .Select(subject => (subject.Message, Matches: words.Count(subject.Words.Contains) + (2 * subject.Phrases.Count(phrase => said.Contains(phrase, StringComparison.Ordinal)))))
            .Where(subject => subject.Matches > 0).OrderByDescending(subject => subject.Matches).Select(subject => subject.Message).FirstOrDefault();
    }

    /// <summary>"Avó", "futebol", "girassol": sem elas, o resto da pergunta continua de pé.</summary>
    public static bool IsAside(string word) => People.Contains(word) || (Asides.Contains(word) && !Work.Contains(word));

    private static Subject[] Read()
    {
        List<Subject> subjects = [];
        foreach (var block in Table.ReplaceLineEndings("\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = block.Split(" =>\n");
            var mark = parts[0][0];
            string[][] lines = [.. parts[1].Split('\n').Select(line => line.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))];
            subjects.Add(new Subject(
                parts[0].TrimStart('!', '~', ' '),
                mark == '!',
                mark == '~',
                mark == '!' ? [] : [.. lines.SelectMany(line => line[0].Split(' '))],
                [.. lines.SelectMany(line => line.Skip(mark == '!' ? 0 : 1)).Select(phrase => $" {phrase} ")]));
        }

        return [.. subjects];
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();

    /// <summary>"Quando devo comprar?" e "de que país devo comprar?" têm resposta na base.</summary>
    [GeneratedRegex(@"\b(quando|que mes|qual mes|qual o mes|melhor mes|melhor epoca|que epoca|de quem|de onde|que pais|qual pais|quais paises|qual fornecedor|que fornecedor|quanto)\b")]
    private static partial Regex Choice();

    /// <summary>"Quanto é 2 + 2?", mas não "2024 + 2025".</summary>
    [GeneratedRegex(@"\bquanto\s+(é|e|eh|da|dá)\s+\d+([.,]\d+)?\s*(\+|-|\*|/|x|÷|%|mais|menos|vezes|dividido|por)", RegexOptions.IgnoreCase)]
    private static partial Regex Sum();

    [GeneratedRegex(@"\d\s*(mil\s+)?(dolar|dolares|usd|reais|real|euros?)\b|(us\$|usd|r\$)\s*\d")]
    private static partial Regex Quote();

    [GeneratedRegex(@"\b(bom dia|boa tarde|boa noite)\b")]
    private static partial Regex Greeting();

    private sealed record Subject(string Message, bool ComesFirst, bool IsAside, HashSet<string> Words, string[] Phrases);
}
