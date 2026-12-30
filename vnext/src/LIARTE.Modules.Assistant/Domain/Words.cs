namespace LIARTE.Modules.Assistant.Domain;

/// <summary>Palavras que o assistente conhece, sem acentos e em minúsculas.</summary>
internal static class Words
{
    public static readonly Dictionary<string, int> Months = new(StringComparer.Ordinal)
    {
        ["janeiro"] = 1,
        ["fevereiro"] = 2,
        ["marco"] = 3,
        ["abril"] = 4,
        ["maio"] = 5,
        ["junho"] = 6,
        ["julho"] = 7,
        ["agosto"] = 8,
        ["setembro"] = 9,
        ["outubro"] = 10,
        ["novembro"] = 11,
        ["dezembro"] = 12,
        ["jan"] = 1,
        ["fev"] = 2,
        ["mar"] = 3,
        ["abr"] = 4,
        ["mai"] = 5,
        ["jun"] = 6,
        ["jul"] = 7,
        ["ago"] = 8,
        ["set"] = 9,
        ["out"] = 10,
        ["nov"] = 11,
        ["dez"] = 12,
    };

    public static readonly Dictionary<string, int> Numbers = new(StringComparer.Ordinal)
    {
        ["um"] = 1,
        ["uma"] = 1,
        ["dois"] = 2,
        ["duas"] = 2,
        ["tres"] = 3,
        ["quatro"] = 4,
        ["cinco"] = 5,
        ["seis"] = 6,
        ["sete"] = 7,
        ["oito"] = 8,
        ["nove"] = 9,
        ["dez"] = 10,
        ["doze"] = 12,
        ["quinze"] = 15,
        ["dezoito"] = 18,
        ["vinte"] = 20,
    };

    public static readonly Dictionary<string, int> Ordinals = new(StringComparer.Ordinal)
    {
        ["primeiro"] = 1,
        ["1o"] = 1,
        ["segundo"] = 2,
        ["2o"] = 2,
        ["terceiro"] = 3,
        ["3o"] = 3,
        ["quarto"] = 4,
        ["4o"] = 4,
    };

    public static readonly Dictionary<string, int> Units = new(StringComparer.Ordinal)
    {
        ["mes"] = 1,
        ["meses"] = 1,
        ["trimestre"] = 3,
        ["trimestres"] = 3,
        ["semestre"] = 6,
        ["semestres"] = 6,
        ["ano"] = 12,
        ["anos"] = 12,
    };

    public static readonly Dictionary<string, Dimension> Dimensions = new(StringComparer.Ordinal)
    {
        ["pais"] = Dimension.Country,
        ["paises"] = Dimension.Country,
        ["origem"] = Dimension.Country,
        ["origens"] = Dimension.Country,
        ["procedencia"] = Dimension.Country,
        ["procedencias"] = Dimension.Country,
        ["produto"] = Dimension.Product,
        ["produtos"] = Dimension.Product,
        ["ncm"] = Dimension.Product,
        ["ncms"] = Dimension.Product,
        ["item"] = Dimension.Product,
        ["itens"] = Dimension.Product,
        ["codigo"] = Dimension.Product,
        ["codigos"] = Dimension.Product,
        ["mercadoria"] = Dimension.Product,
        ["mercadorias"] = Dimension.Product,
        ["insumo"] = Dimension.Product,
        ["insumos"] = Dimension.Product,
        ["estado"] = Dimension.State,
        ["estados"] = Dimension.State,
        ["uf"] = Dimension.State,
        ["ufs"] = Dimension.State,
        ["porto"] = Dimension.Place,
        ["portos"] = Dimension.Place,
        ["aeroporto"] = Dimension.Place,
        ["aeroportos"] = Dimension.Place,
        ["urf"] = Dimension.Place,
        ["urfs"] = Dimension.Place,
        ["alfandega"] = Dimension.Place,
        ["alfandegas"] = Dimension.Place,
        ["municipio"] = Dimension.Place,
        ["municipios"] = Dimension.Place,
        ["cidade"] = Dimension.Place,
        ["cidades"] = Dimension.Place,
        ["mes"] = Dimension.Month,
        ["meses"] = Dimension.Month,
        ["ano"] = Dimension.Year,
        ["anos"] = Dimension.Year,
        ["anual"] = Dimension.Year,
        ["anuais"] = Dimension.Year,
        ["anualmente"] = Dimension.Year,
        ["trimestre"] = Dimension.Quarter,
        ["trimestres"] = Dimension.Quarter,
        ["trimestral"] = Dimension.Quarter,
        ["trimestrais"] = Dimension.Quarter,
        ["trimestralmente"] = Dimension.Quarter,
        ["semestre"] = Dimension.Semester,
        ["semestres"] = Dimension.Semester,
        ["semestral"] = Dimension.Semester,
        ["semestrais"] = Dimension.Semester,
        ["semestralmente"] = Dimension.Semester,
        ["continente"] = Dimension.Continent,
        ["continentes"] = Dimension.Continent,
        ["regiao"] = Dimension.Region,
        ["regioes"] = Dimension.Region,
    };

    /// <summary>Abreviações correntes de produtos acompanhados.</summary>
    public static readonly Dictionary<string, string> Products = new(StringComparer.Ordinal)
    {
        ["mek"] = "29141200",
        ["mibk"] = "29141300",
        ["ipa"] = "29051220",
        ["isopropanol"] = "29051220",
        ["propanol"] = "29051210",
        ["meg"] = "29053100",
        ["mma"] = "29161410",
        ["mea"] = "29221100",
        ["tio2"] = "32061110",
    };

    public static readonly (string[] Said, string Name)[] Countries =
    [
        (["estados", "unidos", "da", "america"], "Estados Unidos"), (["eua"], "Estados Unidos"), (["usa"], "Estados Unidos"),
        (["paises", "baixos"], "Holanda"), (["formosa"], "Taiwan"), (["inglaterra"], "Reino Unido"),
    ];

    /// <summary>Continuam a conversa; sozinhas, não pedem nada.</summary>
    public static readonly HashSet<string> Continuations = ["e", "mas", "agora", "so", "somente", "apenas", "tambem", "entao"];

    /// <summary>Abrem uma frase sem dizer nada: "tá, e da China?", "ok, e em março?".</summary>
    public static readonly HashSet<string> Openers = ["ok", "okay", "certo", "beleza", "blz", "legal", "otimo", "perfeito", "entendi", "ah", "hum", "opa", "sim", "joia", "bacana", "ta"];

    /// <summary>"Quero só da China", "me mostra só acetona": o "só" continua a conversa mesmo sem abrir a frase.</summary>
    public static readonly HashSet<string> Requests = ["quero", "queria", "gostaria", "preciso", "me", "mostra", "mostre", "mostrar", "ver", "saber", "traga", "agora", "deixa", "deixe"];

    /// <summary>"Troca para estireno", "filtra por China": mudam uma parte da pergunta anterior.</summary>
    public static readonly HashSet<string> Switches = ["troca", "troque", "trocar", "muda", "mude", "filtra", "filtre", "filtrar", "considere", "considera", "considerando"];

    public static readonly HashSet<string> Municipal = ["municipio", "municipios", "cidade", "cidades", "municipal"];
    public static readonly HashSet<string> Links = ["d", "de", "do", "da", "dos", "das", "em", "e", "n", "nao"];
    public static readonly HashSet<string> Articles = ["o", "a", "os", "as", "ao", "aos", "do", "da", "dos", "das", "no", "na", "nos", "nas", "de", "em"];

    /// <summary>Não identificam um produto sozinhas.</summary>
    public static readonly HashSet<string> VagueProduct = ["outro", "forma", "primaria"];

    /// <summary>Começam o nome de muitos países; só valem com o nome completo.</summary>
    public static readonly HashSet<string> VagueCountry = ["estado", "republica", "ilha", "pais", "nova", "novo", "sao", "santa", "territorio", "porto", "serra", "costa", "cabo", "reino", "provisao", "zona"];

    /// <summary>Aparecem no nome de muitos locais e não identificam nenhum.</summary>
    public static readonly HashSet<string> VaguePlace =
        ["porto", "rio", "aeroporto", "internacional", "terminal", "aduana", "alf", "irf", "grande", "norte", "sul", "leste", "oeste", "santa", "sao", "nova", "receita", "federal", "fronteira", "posto"];

    public static readonly HashSet<string> Compare =
        ["compare", "comparar", "comparacao", "comparado", "comparada", "comparando", "comparativo", "versus", "vs", "contra", "diferenca", "diferencas", "relacao"];

    public static readonly HashSet<string> Growth =
        ["variacao", "variacoes", "variou", "variaram", "cresceu", "cresceram", "crescimento", "aumentou", "aumentaram", "aumento", "subiu", "subiram", "alta", "altas", "mudou", "mudaram", "ganhou", "ganharam", "subindo", "aumentando", "crescendo", "variando", "mudando", "crescer", "aumentar", "subir", "encareceu", "encareceram"];

    /// <summary>Mudança sem lado: "variou" não diz se subiu.</summary>
    public static readonly HashSet<string> Neither = ["variacao", "variacoes", "variou", "variaram", "variando", "mudou", "mudaram", "mudando"];

    public static readonly HashSet<string> Decline =
        ["caiu", "cairam", "baixou", "baixaram", "baixar", "baixando", "queda", "quedas", "reduziu", "reduziram", "reducao", "diminuiu", "diminuiram", "diminuicao", "perdeu", "perderam", "recuou", "recuaram", "caindo", "diminuindo", "reduzindo", "recuando", "cair", "diminuir", "barateou", "baratearam"];

    public static readonly HashSet<string> Evolution =
        ["evolucao", "evoluiu", "evoluiram", "evoluindo", "historico", "historicos", "historica", "historicas", "serie", "tendencia", "mensal", "mensais", "mensalmente", "grafico", "comportamento"];

    public static readonly HashSet<string> Share = ["proporcao", "participacao", "participacoes", "percentual", "porcentagem", "fatia", "share", "representa", "representam", "representou", "%", "cento", "depende", "dependemos", "dependente", "dependentes", "dependencia"];

    /// <summary>"Cruze país com porto".</summary>
    public static readonly HashSet<string> Crosses = ["cruze", "cruzar", "cruza", "cruzando", "cruzado", "cruzada", "cruzados", "cruzadas", "cruzamento"];

    public static readonly HashSet<string> Least = ["menor", "menores", "menos", "minimo", "minima", "barato", "barata", "baratos", "baratas", "baixo", "baixa", "baixos", "fraco", "fracos"];
    public static readonly HashSet<string> Most = ["maior", "maiores", "mais", "maximo", "maxima", "caro", "cara", "caros", "caras", "alto", "altos", "principal", "principais", "top", "ranking", "pior", "piores", "pico", "campeao", "campea", "campeoes", "forte", "fortes"];
    public static readonly HashSet<string> Best = ["melhor", "melhores"];
    public static readonly HashSet<string> Listing = ["qual", "quais", "que", "por", "cada", "quem", "liste", "listar", "lista", "quantos", "quantas", "onde"];

    public static readonly HashSet<string> Price = ["preco", "precos", "cotacao", "cotacoes", "caro", "cara", "caros", "caras", "barato", "barata", "baratos", "baratas", "encareceu", "encareceram", "barateou", "baratearam"];
    public static readonly HashSet<string> Expensive = ["caro", "cara", "caros", "caras"];
    public static readonly HashSet<string> Cheap = ["barato", "barata", "baratos", "baratas"];

    /// <summary>"Quanto custa a acetona" pede o preço; "quanto custaram as importações" pede o valor.</summary>
    public static readonly HashSet<string> Cost = ["custo", "custos", "custa", "custam", "custou", "custaram", "custando", "custar", "vale", "valem", "valendo"];
    public static readonly HashSet<string> Weight = ["peso", "pesos", "quilo", "quilos", "kg", "quilograma", "quilogramas", "tonelada", "toneladas", "volume", "volumes", "quantidade", "quantidades", "pesada", "pesadas", "pesado", "pesados"];
    public static readonly HashSet<string> Value = ["valor", "valores", "cif", "dolar", "dolares", "usd", "gasto", "gastos", "gastou", "gastaram"];
    public static readonly HashSet<string> Records = ["importacao", "importacoes", "compra", "compras", "registro", "registros", "operacao", "operacoes", "carga", "cargas", "lote", "lotes"];

    /// <summary>O usuário fala da própria empresa; a fonte é nacional.</summary>
    public static readonly HashSet<string> Company = ["importamos", "compramos", "trazemos", "dependemos", "gastamos", "pagamos", "trouxemos", "recebemos", "gente", "nosso", "nossa", "nossos", "nossas"];

    public static readonly HashSet<string> OtherSubjects = ["estoque", "estoques", "saldo", "saldos", "giro", "armazem", "armazens", "credito", "creditos", "cliente", "clientes", "inadimplencia", "titulo", "titulos"];
    public static readonly HashSet<string> Firms = ["empresa", "empresas", "transportadora", "transportadoras", "despachante", "despachantes", "importador", "importadores", "importadora", "importadoras", "comprador", "compradores", "fabricante", "fabricantes", "marca", "marcas", "concorrente", "concorrentes"];

    /// <summary>A fonte só conhece o país de quem vendeu; a resposta diz isso.</summary>
    public static readonly HashSet<string> Sellers = ["exportador", "exportadores", "fornecedor", "fornecedores", "vendedor", "vendedores"];

    public static readonly HashSet<string> Overtakes = ["ultrapassou", "ultrapassaram", "superou", "superaram", "venceu", "ganha", "perde"];

    public static readonly HashSet<string> Sales = ["vendemos", "vendi", "vendo", "vendido", "vendida", "vendidos", "vendidas", "faturamento", "faturamos"];
    public static readonly HashSet<string> Sells = ["vendeu", "vende", "vendem", "venderam", "venda", "vendas"];

    /// <summary>"As importações mais realizadas" são as que mais se repetem.</summary>
    public static readonly HashSet<string> Frequent = ["realizada", "realizadas", "realizado", "realizados", "feita", "feitas", "frequente", "frequentes", "comum", "comuns", "recorrente", "recorrentes"];

    public static readonly HashSet<string> Standing = ["posicao", "colocacao", "lugar", "lidera", "lideram", "liderou", "lider", "lideres"];

    /// <summary>Conhecidas só para não serem confundidas com outra palavra: "abrir" não é "abril".</summary>
    public static readonly HashSet<string> Commands = ["abrir", "abra", "abre", "mudar", "mude", "ativar", "ative", "fechar"];

    /// <summary>No plural, ou "origem", já pedem uma lista: "origens da acetona".</summary>
    public static readonly HashSet<string> ListedDimensions =
        ["paises", "origem", "origens", "procedencia", "procedencias", "produtos", "mercadorias", "estados", "ufs", "portos", "aeroportos", "urfs", "alfandegas", "municipios", "cidades",
        "continentes", "regioes", "trimestres", "semestres", "anual", "anuais", "anualmente", "trimestral", "trimestrais", "trimestralmente", "semestral", "semestrais", "semestralmente"];

    /// <summary>Retiram do total o filtro que vem depois: "sem a China". "Menos", "fora" e "não" têm regra própria.</summary>
    public static readonly HashSet<string> Without =
        ["sem", "exceto", "excluindo", "excluido", "excluida", "excluidos", "excluidas", "tirando", "descontando", "salvo", "desconsiderando", "desconsidere", "desconsidera", "ignorando", "ignore", "ignora", "removendo", "retirando", "retire", "retira", "tire", "tira", "esquece", "esqueca", "esquecendo", "exclui", "exclua", "excluir", "remova", "remove", "remover"];

    /// <summary>Entre a exclusão e o nome: "sem contar os que vieram da China".</summary>
    public static readonly HashSet<string> WithoutFillers =
        ["o", "a", "os", "as", "de", "do", "da", "dos", "das", "ser", "serem", "seja", "sejam", "sao", "for", "forem", "foi", "foram", "veio", "vieram", "vem", "venha", "venham", "vindo", "vinda", "vindos", "vindas", "contar", "considerar", "incluir", "que", "importacao", "importacoes", "compra", "compras", "dados",
        "origem", "origens", "pais", "paises", "produto", "produtos", "ncm", "estado", "estados", "uf", "por", "pelo", "pela", "para", "pra", "entrou", "entraram", "passou", "passaram", "chegou", "chegaram", "no", "na", "nos", "nas", "em"];

    /// <summary>Sem um nome depois, estas palavras não podem ser ignoradas: a resposta sairia invertida.</summary>
    public static readonly HashSet<string> Exclusions = ["sem", "exceto", "excluindo", "tirando", "descontando", "salvo", "nao", "outros", "outras", "demais", "alem"];

    public static readonly HashSet<string> Causes = ["porque", "motivo", "motivos", "causa", "causas", "razao", "razoes"];

    /// <summary>Mostram que a frase é uma pergunta sobre a base, mesmo sem filtro nem medida.</summary>
    public static readonly HashSet<string> Subject =
        ["importacao", "importacoes", "importado", "importada", "importados", "importadas", "importar", "importou", "importaram", "importa", "importam", "compra", "compram", "compras", "comprou", "compraram", "entrou", "entraram", "chegou", "chegaram"];

    public static readonly HashSet<string> Average = ["medio", "media", "medios", "medias"];
    public static readonly HashSet<string> Show = ["liste", "listar", "lista", "mostre", "mostra", "mostrar", "veja", "ver", "traga", "quais"];
    public static readonly HashSet<string> Exports = ["exportacao", "exportacoes", "exportamos"];
    public static readonly HashSet<string> Writes = ["apague", "apagar", "exclua", "excluir", "altere", "alterar", "atualize", "atualizar", "delete", "remova", "remover", "envie", "enviar", "grave", "gravar", "cadastre", "cadastrar"];

    /// <summary>Não mudam o que está sendo pedido.</summary>
    public static readonly HashSet<string> Neutral =
    [
        "conta", "usado", "usada", "usados", "usadas", "a", "o", "as", "os", "um", "uma", "e", "ou", "de", "do", "da", "dos", "das", "em", "no", "na", "nos", "nas", "ao", "aos", "para", "pra", "pro", "pelo", "pela", "pelos", "pelas",
        "com", "entre", "ate", "desde", "partir", "durante", "dentro", "sobre", "x", "que", "se", "como", "quando", "qual", "quais", "quanto", "quanta", "quantos", "quantas",
        "quem", "onde", "por", "cada", "foi", "foram", "e", "eh", "sao", "era", "eram", "esta", "estao", "estava", "ser", "tem", "teve", "tiveram", "ter", "houve", "ha", "fica", "ficou", "veio", "vieram", "vem", "vinda", "vindas", "vindo",
        "este", "esta", "esse", "essa", "neste", "nesta", "nesse", "nessa", "deste", "desta", "desse", "dessa", "isso", "isto", "aquele", "aquela", "ultimo", "ultima", "ultimos", "ultimas",
        "me", "eu", "voce", "voces", "te", "mim", "diga", "diz", "dizer", "mostre", "mostra", "mostrar", "informe", "informar", "fale", "falar", "conte", "veja", "ver", "traga", "quero", "queria", "gostaria", "preciso", "pode", "poderia", "saber", "consulte", "consultar", "consulta", "busque", "calcule",
        "favor", "obrigado", "obrigada", "oi", "ola", "bom", "boa", "dia", "tarde", "noite", "liarte", "assistente", "lia", "tabela", "tudo", "total", "totais", "totalizou", "soma", "geral", "ali", "la", "aqui", "ja", "ainda", "so", "somente", "apenas", "tambem", "entao", "mas", "agora", "hoje", "atual", "atualmente", "atuais", "recente", "recentes",
        "importacao", "importacoes", "importado", "importada", "importados", "importadas", "importar", "importou", "importaram", "importa", "importam", "compra", "compram", "compras", "comprou", "compraram", "comprar", "comprado", "comprados", "entrou", "entraram", "entra", "entram", "entrada", "entradas", "chegou", "chegaram", "chegada", "trouxe", "trouxeram",
        "exportou", "exporta", "exportam", "exportaram", "vendeu", "vende", "vendem", "venderam", "fornece", "fornecem", "forneceu", "forneceram", "enviou", "enviaram", "origina",
        "brasil", "brasileiro", "brasileira", "brasileiros", "brasileiras", "mercado", "comex", "stat", "dados", "informacao", "informacoes", "numeros", "resultado", "resultados", "resumo", "analise", "relatorio", "situacao",
        "produto", "produtos", "ncm", "ncms", "codigo", "sh4", "posicao", "pais", "paises", "origem", "origens", "estado", "estados", "uf", "porto", "aeroporto", "urf", "mes", "meses", "ano", "anos", "periodo", "vez", "vezes", "data",
        "medio", "media", "medios", "medias", "unitario", "unitarios", "pago", "paga", "pagos", "pagou", "pagaram", "cobrado", "nivel", "longo", "tempo", "passar", "lista", "listar", "liste", "ranking", "top", "cento", "us", "r", "materia", "materias", "prima", "primas", "quimico", "quimicos", "tipo", "tipos", "todo", "toda", "todos", "todas", "inteiro", "inteira", "base", "mundo", "exterior", "minha", "meu", "ta", "to", "movimentou", "movimentaram", "recebeu", "receberam", "recebe", "recebem", "gente", "bem", "sabe", "fazer", "faz", "consegue", "ajuda", "ajudar",
        "chega", "chegam", "chegar", "chegando", "entrando", "importando", "comprando", "vindos", "vai", "vao", "traz", "trazem", "trazer", "mandou", "mandaram", "manda", "mandam", "passou", "passaram", "passa", "passam",
        "desembarca", "desembarcam", "desembarcou", "desembarcaram", "esteve", "estiveram", "sai", "saem", "saiu", "saindo", "ficaram", "ficam", "continua", "continuam", "existe", "existem", "existiu", "venda", "vendas", "somos", "tivemos", "tinha", "tinham", "havia", "diferente", "diferentes", "seria", "seriam", "estamos", "pfv", "pf", "dolares", "ai", "fala", "responde", "responda", "responder", "estou", "estava", "querendo", "tenho", "duvida", "duvidas", "pergunta", "gentileza", "gentilmente", "valeu", "caso", "passe", "deixa", "deixe", "ne", "hein",
        "distinto", "distintos", "distinta", "distintas",
        "faca", "exclusivamente", "unicamente", "temos", "disso", "nisso", "ele", "ela", "eles", "elas", "dele", "dela", "deles", "delas", "perguntar", "posso", "market", "acumulado", "acumulados", "acumulada", "acumuladas", "muito", "muita", "muitos", "muitas", "bastante", "parte",
    ];

    /// <summary>Termos do assunto que muita gente escreve como fala: "evolussão", "pezo".</summary>
    public static readonly HashSet<string> Spoken =
    [
        "preco", "precos", "peso", "pesos", "valor", "valores", "paises", "produto", "produtos", "origem", "origens", "quantidade", "quilos", "toneladas", "importacao", "importacoes", "importamos", "compramos", "gastamos", "evolucao", "variacao",
        "participacao", "cotacao", "comparacao", "compare", "fornecedor", "fornecedores", "principais", "preciso", "trimestre", "semestre", "ultimos", "passado", "quanto", "quais", "onde", "mes", "meses", "fornece", "fornecem", "grafico", "percentual", "media", "estados", "portos",
        "janeiro", "fevereiro", "marco", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro", "oleo", "sul", "ano", "anos", "vem",
    ];

    /// <summary>
    /// Palavras certas que ficam a uma letra de outra do vocabulário: "preto" não é "preço" e "tanto" não é "Santos".
    /// Não são corrigidas; se não disserem nada, a pergunta é recusada.
    /// </summary>
    public static readonly HashSet<string> Common =
    [
        "abaixo", "alvos", "caibam", "clara", "claras", "claros", "conexoes", "curta", "curtas", "curto", "curtos", "estudo", "estudos", "faixa", "faixas", "faria", "force", "guia", "guias", "idade", "indica", "libera", "medida", "medidas", "medido", "melhora", "menus", "refina", "secoes", "serve", "suave", "testado", "testados", "aquilo", "caixa", "caixas", "comigo", "contar", "contas", "costa", "costas", "lento", "ligar", "mesas", "ponto", "pontos", "portas", "portao", "posto", "postos", "produtor", "produtores", "traco", "tracos", "corte", "cortes", "frente", "frentes", "junto", "juntos", "justo", "justos", "segura", "variado", "variados", "fonte", "fontes", "feira", "prego", "pregos", "presos", "preto", "pretos",
        "tanto", "tantos", "tanta", "tantas", "varios", "varias",
        "primeira", "comecou", "comecaram", "comecamos", "comeca", "comecam", "termina", "terminam", "passou", "passaram", "passamos", "deixou", "deixaram", "deixamos", "pararam", "paramos", "novo", "novos", "nova", "novas",
        "calcula", "calculam", "calculado", "calculada", "calcular", "calculo", "formula", "dados", "disponivel", "disponiveis", "acompanha", "acompanham", "acompanhamos", "acompanhados", "monitora", "cobre", "cobertura", "atualizada", "atualizado", "significado",
        "definicao", "codigo", "classificacao", "existe", "existem", "catalogo", "participar", "manda", "mandam", "mandou", "envia",
        "pasta", "cadastro", "pause", "pausas", "processo", "disco", "temas", "selecione", "conter", "marcado", "fundo", "reduzido", "prazer", "salvou", "largas", "alteram", "otima", "sol", "esquema", "pagar",
        "ponta", "alternar", "vista", "salve", "baixado", "alias", "trava", "sobra", "geram", "integra", "parou", "massa", "lados", "remota", "restrito", "ponte", "amostra", "abriu", "feitos", "acento",
        "ativas", "manuais", "quadro", "descrito", "discreto", "canto", "modos", "monta", "longe", "amo", "retida", "partem", "rolar", "informal", "pedia", "finas", "bateria", "troco", "fraca", "mente",
        "motivou", "vencidos", "fator", "unindo", "acumulador", "tetos", "rodas", "alterne", "densa", "aproxima", "mestre", "tocar", "acerto", "somou", "esquecia", "testou", "acusa", "gestos", "marcar", "marcou",
        "possam", "sumir", "sinto", "colar", "semente", "recusando", "pisou", "primo", "festas", "querida", "apaguei", "tente", "solvente", "solventes", "incluindo", "imposto", "impostos", "exportada", "exportadas", "exportado",
        "exportados", "autoriza", "porta", "melhoria", "melhorias", "cambial", "urgente", "ouve", "houver",
    ];

    public static readonly HashSet<string> Known =
    [
        .. Months.Keys, .. Numbers.Keys, .. Ordinals.Keys, .. Units.Keys, .. Dimensions.Keys, .. Products.Keys, .. Countries.SelectMany(item => item.Said),
        .. Municipal, .. Links, .. Articles, .. Compare, .. Growth, .. Decline, .. Crosses, .. Evolution, .. Share, .. Least, .. Most, .. Best, .. Listing, .. Price, .. Weight, .. Value, .. Records,
        .. Company, .. OtherSubjects, .. Exclusions, .. Causes, .. Average, .. Show, .. Firms, .. Exports, .. Writes, .. Neutral,
        .. Cost, .. Overtakes, .. Sellers, .. Sales, .. Sells, .. Frequent, .. Standing, .. Commands, .. Openers, .. Switches, .. ListedDimensions, "numero", "retrasado", "proximo", "proxima", "proximos", "cambio", "significa", "frete", "fretes", "seguro", "seguros", "fob", "passado", "passada", "anterior", "mesmo", "inicio", "comeco", "sempre", "historia",
        .. Without, .. Regions.Phrases.SelectMany(phrase => phrase.Said), "bloco", "nem", "fora", "anteriores",
    ];
}
