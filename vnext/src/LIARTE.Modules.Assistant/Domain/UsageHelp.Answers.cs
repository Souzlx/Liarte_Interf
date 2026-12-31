namespace LIARTE.Modules.Assistant.Domain;

/// <summary>O vocabulário e os textos. Mudou um botão ou um limite na tela, muda aqui: os testes comparam os dois.</summary>
public static partial class UsageHelp
{
    private const string IdeaTable = """
        tela: tela telas
        semgiro: semgiro, sem giro, sem movimento, sem venda, sem vendas, sem saida
        ncm: ncm ncms
        fornecedor: fornece fornecem, quem publica, quem produz
        zero: zero zerado zerada zerados
        chatgpt: chatgpt gpt openai gemini copilot claude modelo ia robo, inteligencia artificial, chat gpt
        desligar: desativar desativo desligar desligo desabilitar
        emdia: atualizada atualizado
        desligado: desligado desabilitado desativado cinza, ta apagado, esta apagado, fica apagado
        link: link endereco
        reiniciar: reiniciar reinicio reinicia
        enxergar: enxergar enxergo ler miuda miudas miudo miudos minuscula minusculas enorme enormes
        ofusca: ofusca ofuscando, muito claro, muito clara, muito escuro, muito escura, doi a vista, doi os olhos, arde os olhos
        alguem: alguem ninguem
        falar: falar falo falando
        exemplo: exemplo exemplos
        acabar: acabando acabar faltando falta ruptura acabou
        erp: erp totvs protheus sap sql datasul oracle
        acompanhar: acompanhar acompanho monitorar monitoro
        lista: lista listas
        colocar: colocar coloco coloca botar ponho
        embarque: embarque embarques navio navios
        semresultado: semresultado, nenhuma importacao, nenhuma importacao encontrada, nenhum resultado, nao encontrou nada, nada encontrado, nenhum registro, nenhum registro encontrado
        diferenca: diferenca diferencas diferente diferentes
        manual: manual tutorial instrucao instrucoes guia, video, passo a passo de uso
        como: como jeito maneira forma aprender, passo a passo, me ensina, me ensine, qual o caminho, o que faco, o que devo fazer, o que fazer
        onde: onde cade lugar encontrar encontro acho achar localizar localizo procurar procuro caminho, em que, em qual
        pode: posso podemos consigo conseguimos consegue conseguir possivel permite permitido aceita suporta, da para, da pra, tem como, tem jeito, tem possibilidade, e possivel, consigo eu, deixa eu
        oque: significa significam serve servem, o que e, o que sao, o que significa, para que serve, pra que serve, para que servem, pra que servem, o que faz, o que fazem, o que tem, o que mostra, o que quer dizer, quer dizer, que e isso, o que aparece, o que acontece, o que da para fazer, o que da pra fazer, o que posso fazer, para que e, pra que e, faz o que, serve para que, serve pra que, e o que, o que sera
        porque: porque, por que, qual o motivo, por qual motivo, por que motivo, qual a razao
        nao: nao nunca nenhum nenhuma nada
        erro: erro erros vermelho vermelha problema problemas falha falhas falhou falhando trava travou travando travado congelou congelando bug bugou bugado quebrou estragou corrompeu corrompida corrompido parou, deu errado, deu ruim, deu pau, deu erro, deu problema, fecha sozinho, fechou sozinho, fechando sozinho, nao funciona, nao funcionou, nao esta funcionando, fechou do nada, fecha do nada, nao abre, nao abriu, nao carrega, nao carregou, ficou branca, ficou branco, tela branca, nao liga
        sumiu: perco sumiu sumiram desapareceu desapareceram perdi perdeu perderam perder perde some somem sumir
        existe: tem existe existem ha possui temos teria, vai ter, voces tem
        quando: quando frequencia demora demorando demorar tempo, quanto tempo, quantas vezes, de quanto em quanto tempo, com que frequencia, a cada quanto tempo, que horas, que dia
        qual: qual quais
        quantos: quantos quantas quanto quanta limite maximo maxima
        ajuda: ajuda ajude ajudar duvida duvidas dificuldade explica explique explicar explicacao confuso perdido
        quero: quero queria preciso gostaria saber sei

        exportar: exportar exporto exporta exporte exportando exportacao extrair extraio gerar gero gera gere, tirar um relatorio, tirar relatorio, tiro um relatorio
        exportado: exportei exportado exportada exportados exportou salvei baixei gerei gerado gerada
        baixar: baixar baixo baixa baixe baixando baixou download downloads
        salvar: salvar salvo salva salve salvando salvas salvos salvou guardar guardo guarda guardada guardadas guardado guardados gravar gravo favoritar favorito favoritos favorita favoritas, deixar salvo, deixar salva
        abrir: abrir abro abre abra
        excel: excel planilha planilhas xls xlsx csv, google sheets
        pdf: pdf pdfs
        arquivo: arquivo arquivos relatorio relatorios documento documentos
        imprimir: imprimir imprimo imprime impressao impressora print
        enviar: enviar envio envia enviado enviados enviada enviadas enviam mandam mandar mandou manda compartilhar compartilho compartilha email e-mail whatsapp whats zap outlook teams, e mail
        copiar: copiar copio copia colar colo cola powerpoint apresentacao slide slides word
        grafico: grafico graficos
        ampliar: ampliar amplio aumentar aumento aumentando maior maiores expandir grande grandes
        diminuir: diminuir diminuo reduzir reduzo menor menores encolher pequeno pequena pequenos pequenas
        tabela: tabela tabelas
        numeros: valores numeros valor numero

        cancelar: cancelar cancelo cancela interromper interrompo parar
        filtro: filtro filtros filtrar filtra filtre filtrei filtrando filtragem recorte recortes selecionar seleciono selecao escolher escolho selecionei marcar marquei, marco varios, marco varias, marco mais de
        periodo: periodo periodos data datas mes meses ano anos intervalo mensal mensais
        produto: produto produtos mercadoria mercadorias item itens
        origem: pais paises origem origens
        lugar: uf ufs estado estados urf urfs porto portos aeroporto aeroportos
        municipio: municipio municipios cidade cidades
        municipal: municipal municipais
        geral: geral gerais
        base: base bases banco
        aplicar: aplicar aplico aplica aplique
        limpar: limpar limpo limpa tirar tiro tira desfazer desfaco remover removo resetar reseto zerar
        mudar: mudar mudo muda mudou mudei trocar troco troca alterar altero altera alternar escurecer clarear modificar configurar configuro ajustar ajusto personalizar definir defino
        apagar: apagar apago apaga excluir excluo exclui deletar deleto deleta
        renomear: renomear renomeio renomeia nome nomes
        consulta: consulta consultas pesquisa pesquisas
        buscar: buscar busco pesquisar pesquiso achando busca buscas
        esconder: esconder escondo esconde ocultar oculto oculta
        ordenar: ordenar ordeno ordena ordem ordenacao classificar classifico coluna colunas organizar organizo organiza, do maior pro menor, do maior para o menor, do menor pro maior, do menor para o maior, maior para menor, ordem alfabetica, em ordem
        pagina: pagina paginas linha linhas
        comparar: comparar comparo compara comparacao comparacoes comparativo
        anterior: anterior anteriores passado passada antiga antigas antigo antigos, de volta
        todas: todas todos completa completo inteira inteiro
        demais: demais restante restantes outras outros resto
        preco: preco precos custo custos barato barata
        resumo: resumo
        compras: compras
        registros: registro registros
        importacoes: importacao importacoes
        inicio: inicio inicial home
        menu: menu menus aba abas botao botoes icone icones secao janela modulo modulos lateral
        estrela: estrela estrelinha

        atualizar: atualizar atualizo atualiza atualize atualizacao atualizacoes   atualizados atualizam atualizando sincronizar sincronizo sincroniza sincronizacao recarregar
        dados: dados dado informacao informacoes
        comex: comex, comex stat
        recente: novo novos nova novas recente recentes ultimo ultima ultimos ultimas
        velho: desatualizado desatualizada desatualizados velho velha velhos atrasado atrasada atrasados defasado defasada, sao de hoje, so vai ate, vai so ate, so ate, so tem ate
        novamente: novamente refazer refaz, de novo, outra vez, do zero
        pausa: pausa pausou, http 429
        internet: internet offline wifi rede conexao conexoes
        copias: copias backup backups, uma copia, a copia, as copias, copia de seguranca, copias de seguranca, uma copia de seguranca, a copia de seguranca, as copias de seguranca, copia de recuperacao, ponto de restauracao
        restaurar: restaurar restauro restaura recuperar recupero recupera voltar volto reverter
        vazio: vazio vazia vazios branco, sem dados, sem base, nao tem nada, nao aparece nada, nao mostra nada, nada aparece
        primeira: primeira primeiro abertura carga

        estoque: estoque estoques
        liarte5: liarte5, liarte 5, liarte 6, liarte6, versao antiga, versao anterior, programa antigo, versao 5, versao 6, 5 para o 6, 6 para o 5, 5 e o 6, liarte 5 para o 6, liarte 5 e o 6, liarte 5 e 6, liarte antigo, liarte velho, liarte anterior
        powerbi: pbix bi powerbi, power bi, importo a planilha, importar a planilha, importo planilha, importar planilha, importo o excel, importar o excel, importar excel, importo excel
        ponto: pontoliarte, arquivo liarte, arquivos liarte, base liarte, bases liarte
        posicoes: posicao posicoes saldo saldos
        alerta: alerta alertas aviso avisos
        cobertura: cobertura
        giro: giro giros
        abc: abc, curva abc, classe a, classe abc, curva a b c, a b c
        parado: parado parados parada paradas encalhado encalhados
        dias: dia dias
        filial: filial filiais armazem armazens grupo grupos
        historia: historia historico historicos
        unidade: unidade unidades

        aolado: ao lado, do lado, lado a lado, junto da tela
        painel: painel, painel da direita, painel a direita, painel do lado direito, grafico do lado, graficos do lado, graficos ao lado, coluna da direita, lado direito
        lia: lia assistente chat
        ensino: ensino ensina ensine ensinar ensinou ensinei ensinado significado vocabulario
        corrigir: corrigir corrijo corrige corrigi errada errou errado erra polegar joinha dedo
        aprendido: aprendido aprendeu aprende aprendidos memoria lembranca lembrancas lembra esquecer esqueca esquece, sabe de mim, sabe sobre mim
        conversa: conversa conversas mensagem mensagens
        pergunta: pergunta perguntas perguntar pergunto perguntei resposta respostas responde respondeu responder escrever escrevo digitar digito digitei
        palavra: palavra palavras termo sigla
        entender: entende entendeu entender entendi reconhece reconheceu reconhecer
        confiar: confiar confiavel confiaveis confio certeza corretos corretas correto correta certos certas certo certa verdadeiros confere conferir inventa inventar inventou chuta chutar chute palpite mentira
        privacidade: privacidade sigilo sigiloso confidencial expostos vazam vaza seguranca, e seguro, esta seguro, estao seguros, ficam seguros, guarda o que eu falo, guarda o que eu digo, guarda o que eu escrevo, guarda o que eu pergunto, ve o que eu pergunto, ve o que eu escrevo, ve o que eu falo, le o que eu escrevo, ver o que eu pergunto, ver o que eu escrevo, ver o que eu falo, ler o que eu escrevo, ler o que eu pergunto, gravado o que eu escrevo, gravado o que eu falo, gravado o que eu pergunto, gravado o que eu digito, salvo o que eu escrevo
        fora: fora nuvem online servidor servidores terceiros
        voz: voz audio microfone

        tema: tema temas modo aparencia cor cores
        escuro: escuro escura noturno dark
        claro: claro clara light
        letra: letra letras fonte tamanho zoom texto textos
        interface: interface visual
        atalho: atalho atalhos teclado tecla teclas ctrl f1, comandos do teclado, comando do teclado
        irpara: irpara, ctrl k, ir para
        mudouorigem: mudouorigem, mudou a origem, aviso de origem, aviso de mudanca de origem
        telacheia:  f11 bordas borda, tela cheia, tela inteira, sem bordas, sem borda, barra de cima, barra do titulo, barra de titulo, barra do windows, janela cheia
        esc: esc
        f5: f5
        versao: versao versoes
        aplicativo: aplicativo app programa software sistema liarte aplicacao ferramenta executavel
        instalar: instalar instalo instala instalacao instalador setup reinstalar portatil
        desinstalar: desinstalar desinstalo desinstala
        windows: windows
        assinatura: smartscreen assinatura protegeu bloqueou bloqueia bloqueado desconhecido virus antivirus, editor desconhecido
        administrador: administrador admin permissao permissoes
        outropc: roda rodar mac macos linux celular android iphone ios tablet ipad site navegador web
        computador: computador computadores pc maquina notebook formatar formatei
        pasta: pasta pastas diretorio disco
        lento: lerdo lerda lento lenta lentidao lentos devagar, demorando para carregar, demorando pra carregar, demora para carregar, demora pra carregar, demorando para abrir, demorando pra abrir, demora para abrir, demora pra abrir, demorando muito, ficou pesado, esta pesado, muito pesado
        dequem: dadosdequem, so da nossa empresa, so da empresa, so da minha empresa, da empresa ou do brasil, da nossa empresa ou do brasil, da empresa ou do pais, do brasil todo, do brasil inteiro, do pais todo, do pais inteiro
        ponto-cor: bolinha bolinhas pontinho pontinhos, ponto colorido, ponto laranja, ponto azul, bolinha colorida, bolinha laranja, bolinha azul, pontinho colorido
        buraco: buraco buracos quebrada quebrado interrompida interrompido falhada, linha do grafico cortada, linha cortada, faltando pedaco
        media: media medias
        sinal: negativo negativos tracinho, sinal de menos, menos no preco, menos na variacao, menos no percentual, menos na frente, o sinal
        sair: saio, como sair, como fecho, fechar o programa, fecho o programa, fechar a lia, fecho a lia, fecho voce
        detalhe: detalhe detalhes
        gigas: gb gigas ram ocupa ocupar ocupando, espaco em disco, espaco no disco, espaco no computador, quanto espaco, muito espaco, ocupa espaco, memoria usa, memoria ocupa, memoria gasta, memoria ram, usa de memoria, ocupa de memoria
        senha: senha senhas login logar usuario usuarios acesso acessos perfil perfis, minha conta, criar conta, criar uma conta, ter conta, ter uma conta
        colega: colega colegas equipe time chefe pessoas empresa vendedor vendedores gerente diretor diretoria chefia coordenador pessoal comercial cliente clientes, para eles, pra eles, outra pessoa, outras pessoas
        idioma: idioma idiomas ingles espanhol lingua
        suporte: desenvolvedor criador suporte relatar relato reportar reporto reclamar sugerir sugestao sugestoes melhoria melhorias issue issues contato ideia ideias melhorar atendente, falar com alguem, falar com uma pessoa, falar com um humano, com quem eu falo, com quem falo
        usar: navegar navego usar uso usa usando utilizar utilizo funciona funcionam funcionamento mexer mexo operar comecar comeco
        editar: editar edito edita lancar lanco cadastrar cadastro incluir incluo inserir insiro adicionar adiciono acrescentar acrescento criar crio cria
        credito: credito creditos cobranca inadimplencia
        notificar: notificar notificacao notificacoes avisa avisar avise lembrete lembretes agendar agendamento automatico automatica automaticamente sozinho sozinha
        """;

    private const string FillerTable = """
        der deu antes toda duas dois abri abriram clico normal junto achei quem recebo receber cinco primeiros aquela aperte clicando so sair saio saiu 
        a o as os um uma uns umas e ou de do da dos das em no na nos nas ao aos para pra pro por pelo pela pelos pelas com sem que se eu me mim meu minha meus minhas voce voces te seu sua seus suas
        ele ela eles elas dele dela isso isto esse essa esses essas este esta estes estas aquele aquela nesse nessa neste nesta desse dessa deste desta aqui ai la ali so ja ainda tambem entao agora hoje mais menos
        muito muita bem mal favor pfv pf porfavor gentileza obrigado obrigada oi ola ei bom boa tarde noite tudo ser sou sao foi era esta estao estou estava fica ficam ficar ficou vai vao vou ir fazer faco faz fazem feito
        ver vejo veja ve mostrar mostra mostre aparece aparecem aparecer apareceu abriu abrindo por deixar deixo deixa pegar pego pega tenho ter teve parte dentro sobre
        mesmo mesma cada entre numa num veio vem proxima proximo so ali outro outra vez vezes algum alguma alguns algumas coisa coisas gente nos sempre depois quer dizer diz pode poderia podia poder consegui ta to ne hein ah opa pois
        meio rapido facil melhor clicar clico clique aperto apertar apertei entrar entro acessar devo deve tipo passo pronto proprio propria feita atual atuais
        """;

    private static Entry[] Write() =>
    [
        new("dados-de-quem", AssistantCommand.None,
            "São as importações do Brasil inteiro, publicadas pelo Comex Stat, só dos produtos que o LIARTE acompanha. Elas não mostram qual empresa comprou, então não dá para separar as da sua.",
            "dequem!!"),

        // Importações: escolher o que ver
        new("filtrar", AssistantCommand.OpenImports,
            "Em Importações, clique em “Filtros”, ao lado do período, e abra a base, produtos, origens, estados ou portos e aeroportos. Marque o que quer e clique em “Aplicar”. No “Resumo”, um clique em uma origem ou em um mês do gráfico também filtra. O que está em uso aparece ao lado, e o X retira.",
            "filtro sumiu", "filtro", "?~ produto", "?~ origem", "?~ importacoes", "aplicar filtro", "filtro mudar nao", "filtro produto", "filtro origem", "filtro lugar", "filtro importacoes", "filtro aplicar", "mudar produto", "mudar origem", "aplicar", "filtro nao", "buscar produto", "buscar origem"),
        new("periodo", AssistantCommand.OpenImports,
            "Em Importações, clique no período, ao lado das abas. Use “Último mês”, “12 meses”, “Ano atual” ou “Tudo”, ou escolha o mês inicial e o final, e clique em “Aplicar”.",
            "~ periodo todas", "mudar periodo", "?~ periodo", "filtro periodo", "buscar periodo", "periodo aplicar"),
        new("limpar-filtros", AssistantCommand.OpenImports,
            "Clique em “Limpar filtros”, ao lado dos filtros. Ele tira o mês escolhido, produtos, origens, estados e portos; o período e a base continuam os mesmos. Para tirar um só, clique no X ao lado do nome.",
            "zero filtro", "restaurar filtro", "limpar todas filtro", "?~ limpar", "limpar filtro!", "apagar filtro", "limpar produto", "limpar origem"),
        new("bases", AssistantCommand.OpenImports,
            "A base geral traz NCM, URF e valor CIF. A municipal traz SH4, município e valor FOB. São publicações separadas e nunca são somadas. Para trocar, clique em “Filtros”: a base é o último deles.",
            "geral mudar municipal base", "geral municipal base", "geral municipal", "municipio nao base geral", "municipio base geral", "base diferenca", "base diferenca geral municipal", "base usar", "qual base", "qual base usar", "base mudar tabela", "base mudar numeros", "porque base mudar", "base geral", "base municipal", "geral municipal", "mudar base", "base geral municipal", "base municipal oque", "importacoes municipal", "filtro municipal"),
        new("municipio", AssistantCommand.OpenImports,
            "Clique em “Filtros” e troque a base para “Municipal”. O filtro de portos passa a listar municípios. Essa base usa SH4 e valor FOB, sem frete nem seguro.",
            "municipal lugar", "~ importacoes municipio", "filtro municipio", "~ municipio"),
        new("sem-resultado", AssistantCommand.OpenImports,
            "“Nenhuma importação encontrada” quer dizer que não há registro com aquela combinação. Clique em “Limpar filtros” ou aumente o período.",
            "zero!!", "zero porque!!", "semresultado!!", "filtro semresultado!!", "vazio importacoes", "vazio filtro", "porque nao importacoes", "vazio registros"),

        // Importações: ler
        new("importacoes", AssistantCommand.OpenImports,
            "Importações mostra os dados públicos do Comex Stat em três partes: “Resumo”, com totais, gráfico e comparação; “Compras”, com o preço de cada origem; e “Registros”, com cada linha publicada.",
            "importacoes oque", "importacoes menu", "importacoes usar", "importacoes ajuda", "resumo compras registros", "importacoes menu oque"),
        new("resumo", AssistantCommand.OpenImports,
            "“Resumo” mostra os totais, o gráfico mensal, as origens e os produtos. Mais abaixo, compara com o mesmo período do ano anterior.",
            "resumo oque", "~ resumo", "resumo menu", "resumo ajuda"),
        new("compras", AssistantCommand.OpenImports,
            "“Compras” compara o preço por quilo de cada origem. A lista pode ser ordenada por “Maior peso”, “Menor preço por kg” ou “Maior valor”, e “A partir de 1.000 kg” esconde as compras muito pequenas.",
            "compras oque", "compras menu", "~ preco origem comparar", "~ preco origem", "compras ordenar", "compras usar", "compras ajuda"),
        new("registros", AssistantCommand.OpenImports,
            "“Registros” lista cada linha publicada pelo Comex Stat. Uma linha soma o mês por produto, origem, estado e porto; não é um embarque.",
            "~ detalhe importacoes", "~ detalhe registros", "registros pagina oque", "registros embarque!!", "embarque", "registros oque", "~ registros", "registros menu", "registros ajuda"),
        new("buscar-registros", AssistantCommand.OpenImports,
            "Em “Registros”, digite produto, NCM, origem, estado, porto ou mês no campo de busca e clique em “Buscar”.",
            "~ buscar importacoes", "onde importacoes", "buscar", "existe buscar", "buscar registros", "consulta registros", "buscar pagina"),
        new("ordenar", AssistantCommand.OpenImports,
            "Clique no título da coluna. Outro clique inverte a ordem. Vale em “Registros” e nas listas de Estoque.",
            "ordenar", "ordenar tabela", "ordenar registros", "ordenar estoque", "ordenar preco", "mudar ordenar"),
        new("colunas", AssistantCommand.OpenImports,
            "Em “Registros”, e em “Posições” de Estoque, o botão com três colunas, no alto à direita da tabela, mostra ou esconde cada uma. “Mostrar todas” traz de volta. A escolha fica guardada.",
            "esconder ordenar!", "limpar ordenar", "apagar ordenar", "ordenar sumiu", "ordenar registros sumiu", "esconder ordenar tabela", "limpar ordenar tabela", "filtro ordenar"),
        new("paginas", AssistantCommand.OpenImports,
            "Em “Registros”, use “Anterior” e “Próxima”. Em “Linhas”, escolha 25, 50, 100 ou 200 por página.",
            "pagina!!", "pagina", "mudar pagina", "pagina registros", "quantos pagina registros", "ampliar pagina", "quantos pagina"),
        new("grafico", AssistantCommand.OpenImports,
            "Em “Resumo”, os botões acima do gráfico trocam entre valor, peso e preço por quilo. Os três pontos trazem o preço FOB, o frete, a variação mensal e a média de 3 meses. Um clique em um mês mostra os números só dele; outro clique volta ao período.",
            "grafico", "mudar grafico", "grafico preco", "grafico usar", "grafico resumo", "grafico importacoes"),
        new("buraco-grafico", AssistantCommand.OpenImports,
            "Quando não há importação em um mês, não há preço por quilo, e a linha fica interrompida ali. Confira o recorte: menos filtros costumam preencher mais meses.",
            "buraco!!", "buraco grafico!!", "buraco grafico porque!!", "buraco pagina!!", "buraco grafico pagina!!", "buraco pagina grafico porque!!"),
        new("media-grafico", AssistantCommand.OpenImports,
            "É a média do mês com os dois anteriores. Ela suaviza os altos e baixos do gráfico. Para ligar, abra os três pontos acima dele, em “Resumo”, e marque “Média de 3 meses”.",
            "media periodo oque", "media grafico", "media grafico periodo", "media periodo grafico oque", "~ media periodo"),
        new("sinal-menos", AssistantCommand.None,
            "O sinal de menos mostra uma queda em relação ao período comparado. Sem ele, houve alta.",
            "sinal", "sinal oque", "sinal preco", "sinal preco oque", "sinal numeros", "sinal numeros oque", "sinal!"),
        new("mes-grafico", AssistantCommand.OpenImports,
            "Em “Resumo”, clique no mês no gráfico: os números, as origens e os produtos passam a ser só dele, comparados ao mês anterior. Outro clique volta ao período.",
            "filtro grafico", "periodo grafico", "grafico filtro periodo"),
        new("ampliar-grafico", AssistantCommand.OpenImports,
            "Em “Resumo”, abra os três pontos acima do gráfico e clique em “Ampliar”. “Reduzir” volta ao tamanho de antes.",
            "diminuir grafico!", "enxergar grafico!", "ampliar grafico", "diminuir grafico", "grafico letra"),
        new("valores-grafico", AssistantCommand.OpenImports,
            "Em “Resumo”, abra os três pontos acima do gráfico e clique em “Ver valores”: o desenho dá lugar à tabela mês a mês.",
            "grafico tabela", "~ tabela periodo", "grafico numeros"),
        new("copiar-grafico", AssistantCommand.OpenImports,
            "Em “Resumo”, abra os três pontos acima do gráfico e clique em “Copiar”. Os valores mensais vão para a área de transferência, prontos para colar no Excel. Para levar a imagem, use a captura de tela do Windows: Windows + Shift + S.",
            "copiar grafico", "copiar tabela", "copiar numeros", "salvar grafico", "exportar grafico", "enviar grafico", "baixar grafico", "copiar tabela excel", "copiar numeros excel", "copiar grafico enviar"),
        new("todas-origens", AssistantCommand.OpenImports,
            "Em “Resumo”, a lista Origens já traz todas, da maior para a menor: role para ver o resto. Um clique em uma delas filtra por ela, e outro clique desfaz.",
            "~ todas origem", "~ demais origem", "~ todas origem importacoes"),
        new("pagina-produto", AssistantCommand.OpenImports,
            "Clique em um produto no Início ou em “Resumo”, ou procure por ele com Ctrl+K. A página dele traz o preço mês a mês, a comparação com o ano anterior, as origens e os portos. A seta ao lado do nome volta.",
            "pagina produto", "abrir produto", "tela produto", "produto preco tela", "abrir produto importacoes"),
        new("acompanhar-produto", AssistantCommand.OpenImports,
            "Abra a página do produto, com um clique no nome dele ou pela busca, e clique em “Acompanhar”. Ele fica entre as consultas salvas; outro clique o retira.",
            "acompanhar produto tela", "~ acompanhar preco", "acompanhar preco produto", "salvar produto preco", "estrela produto"),
        new("comparar", AssistantCommand.OpenImports,
            "“Resumo” compara o período escolhido com os mesmos meses do ano anterior. Para outros períodos, pergunte aqui: “importações de 2025 contra 2024”.",
            "?comparar", "~ comparar", "~ comparar periodo", "~ comparar anterior", "~ comparar importacoes", "~ comparar periodo anterior", "~ comparar importacoes periodo", "comparar resumo", "~ comparar origem"),
        new("comparar-produtos", AssistantCommand.None,
            "Pergunte aqui: “acetona x MEK em 2025”. Mostro os dois lado a lado. Também vale para países, estados e portos.",
            "~ comparar produto", "comparar produto pode", "~ comparar produto periodo", "~ comparar lugar"),
        new("sem-comparacao", AssistantCommand.OpenImports,
            "A comparação só aparece quando a base tem todos os meses do ano anterior. Escolha um período mais recente.",
            "comparar sumiu!", "comparar nao", "comparar porque nao", "comparar periodo nao", "comparar anterior nao"),

        // Exportar
        new("exportar", AssistantCommand.OpenImports,
            "Em Importações, clique em “Exportar”, no alto à direita, ou use Ctrl+E. Escolha “Excel do período completo”, com as bases geral e municipal; “Excel com os filtros atuais”; ou “PDF com os filtros atuais”. Depois, diga onde salvar.",
            "~ baixar", "baixar quero", "salvar computador", "salvar computador colocar", "~ colocar excel", "exportar!", "exportar pode", "exportar enviar excel", "exportar arquivo enviar", "exportar enviar", "excel enviar colega", "excel quero enviar colega!", "excel enviar!", "excel!!", "exportar excel!!", "baixar excel!!", "salvar excel!!", "exportar importacoes!", "exportar arquivo!", "baixar arquivo!", "salvar arquivo", "exportar dados!", "exportar tabela!", "exportar registros!", "baixar tabela", "baixar importacoes",
            "exportar consulta!", "exportar consulta salvar", "exportar filtro!", "exportar periodo", "exportar produto", "exportar origem", "exportar resumo", "baixar registros", "exportar importacoes excel!!", "excel pdf!", "exportar excel pdf!", "enviar excel", "exportar enviar arquivo", "exportar todas"),
        new("exportar-pdf", AssistantCommand.OpenImports,
            "Em Importações, clique em “Exportar” e em “PDF com os filtros atuais”. Ele sai da base geral, com os registros acima de 1.000 kg e sem aeroportos.",
            "pdf!!", "exportar pdf!!", "baixar pdf!!", "salvar pdf!!", "arquivo pdf!", "exportar arquivo pdf!", "exportar importacoes pdf!"),
        new("pdf-desligado", AssistantCommand.OpenImports,
            "O PDF só existe na base geral. Se “PDF com os filtros atuais” estiver apagado, clique em “Filtros” e troque a base para “Geral”.",
            "pdf desligado!!", "pdf desligado porque!!", "pdf menu desligado!!", "exportar pdf desligado!!", "pdf nao", "pdf porque", "pdf erro", "pdf municipal", "pdf base municipal", "exportar pdf nao", "exportar pdf municipal", "exportar pdf porque nao", "pdf nao pode", "exportar pdf nao pode"),
        new("arquivo-exportado", AssistantCommand.None,
            "Quem escolhe a pasta é você, na hora de exportar. Quando termina, aparecem “Abrir” e “Mostrar na pasta”.",
            "exportado onde", "exportado arquivo", "exportado sumiu", "exportado nao", "exportado onde arquivo", "exportado onde excel", "exportado onde pdf", "excel sumiu", "arquivo onde", "arquivo sumiu", "exportar pasta", "excel salvar onde", "salvar arquivo onde", "excel pasta", "arquivo pasta", "excel onde salvar pasta", "pdf pasta", "pdf salvar onde", "exportar sumiu"),
        new("imprimir", AssistantCommand.OpenImports,
            "O LIARTE não imprime direto. Em Importações, clique em “Exportar”, escolha “PDF com os filtros atuais” e imprima o arquivo.",
            "imprimir!!", "imprimir pdf!!", "imprimir excel!!", "imprimir importacoes!!", "imprimir arquivo!!", "imprimir grafico!!", "imprimir estoque!!"),
        new("enviar", AssistantCommand.OpenImports,
            "O LIARTE não envia mensagens. Em Importações, use “Exportar” para gerar o Excel ou o PDF, e anexe o arquivo ao e-mail ou à conversa.",
            "colega enviar!", "enviar", "enviar arquivo", "enviar importacoes", "enviar pdf", "enviar colega", "enviar consulta", "enviar tabela", "enviar excel colega", "enviar dados colega", "enviar arquivo colega"),
        new("exportar-resposta", AssistantCommand.None,
            "Clique no botão com o gráfico, ao lado da resposta, ou em “Mostrar na tela”: o mesmo recorte abre em Importações. Lá, use “Exportar”.",
            "exportar pergunta", "exportar lia", "exportar conversa", "excel pergunta", "baixar pergunta", "exportar pergunta excel", "exportar lia pergunta", "salvar pergunta excel", "baixar pergunta excel"),

        // Consultas salvas
        new("salvar-resposta", AssistantCommand.None,
            "Clique em “Mostrar na tela”, abaixo da resposta: o mesmo recorte abre em Importações. Lá, clique na estrela, no alto à direita, para salvar a consulta.",
            "salvar pergunta", "salvar pergunta lia", "salvar pergunta colocar"),
        new("salvar-consulta", AssistantCommand.OpenImports,
            "Em Importações, monte os filtros e clique na estrela, no alto à direita, ou use Ctrl+S. Dê um nome e clique em “Salvar”. A consulta aparece abaixo do título e abre com um clique.",
            "salvar filtro novamente", "filtro novamente", "salvar filtro todas", "salvar consulta!", "salvar filtro!", "salvar", "estrela", "salvar periodo", "salvar importacoes", "salvar estrela", "consulta oque salvar", "editar consulta", "salvar consulta onde", "salvar produto"),
        new("editar-consulta", AssistantCommand.OpenImports,
            "Abra a consulta e clique na estrela de novo: ali você muda o nome ou usa “Excluir”.",
            "apagar consulta!", "apagar consulta salvar!", "renomear consulta!", "renomear consulta salvar!", "renomear corrigir!", "exportado renomear corrigir!", "apagar salvar lista", "renomear consulta", "apagar consulta", "apagar consulta salvar", "renomear consulta salvar", "mudar renomear consulta", "mudar renomear consulta salvar", "limpar consulta", "apagar salvar", "limpar consulta salvar", "apagar estrela"),
        new("trocar-consulta", AssistantCommand.OpenImports,
            "Abra a consulta, mude os filtros e salve com o mesmo nome. O botão vira “Substituir”.",
            "mudar consulta", "mudar consulta salvar", "mudar filtro consulta", "mudar filtro consulta salvar", "atualizar consulta salvar", "corrigir consulta salvar", "mudar periodo consulta salvar"),
        new("periodo-consulta", AssistantCommand.OpenImports,
            "Ao salvar, escolha entre acompanhar a base, como em “Sempre os últimos 12 meses”, que inclui os meses novos, e “Fixo”, que mantém os meses escolhidos.",
            "consulta periodo salvar!", "consulta periodo recente!", "consulta periodo recente salvar!", "consulta salvar atualizar!", "consulta atualizar notificar!", "consulta salvar atualizar notificar!"),
        new("limite-consultas", AssistantCommand.OpenImports,
            "Cabem 20 consultas salvas. Para guardar outra, exclua uma: abra a consulta, clique na estrela e em “Excluir”.",
            "quantos consulta", "quantos consulta salvar", "quantos salvar pode"),
        new("levar-consultas", AssistantCommand.None,
            "As consultas salvas ficam só neste computador. Ainda não dá para levá-las a outro: é preciso salvá-las lá também.",
            "consulta salvar computador sumiu", "consulta computador", "consulta salvar computador", "consulta colega!", "consulta salvar colega!", "enviar consulta salvar", "enviar consulta colega", "enviar consulta salvar colega", "enviar consulta computador"),

        // Dados
        new("atualizar-dados", AssistantCommand.OpenPreferences,
            "A base se atualiza sozinha: com o aplicativo aberto, ele verifica a cada cinco minutos se o Comex Stat publicou algo novo. Para verificar agora, abra Preferências e clique em “Verificar atualizações”.",
            "atualizar!", "atualizar base!", "atualizar dados!", "atualizar importacoes!", "atualizar comex!", "atualizar base importacoes!", "atualizar dados notificar", "baixar dados", "baixar periodo recente", "atualizar periodo", "baixar comex", "baixar dados recente", "atualizar notificar", "atualizar tabela", "atualizar numeros", "dados notificar recente", "atualizar dados comex!", "atualizar base dados!"),
        new("dados-atrasados", AssistantCommand.OpenPreferences,
            "Os meses entram depois que o Comex Stat os publica, e o último deles aparece em Preferências, em “Publicação”. Clique em “Verificar atualizações” para conferir agora. Se aparecer “Há dados mais recentes.” em Importações, clique em “Atualizar”.",
            "quando enviar comex", "quando comex", "atualizar nao!", "dados porque periodo", "velho!", "tabela velho!", "numeros velho!", "?nao periodo", "?porque velho periodo", "velho nao!", "dados velho nao!", "dados velho!", "onde periodo recente", "onde periodo anterior", "onde dados recente", "quando dados recente", "base velho!", "periodo recente nao", "~ periodo sumiu", "atualizar nao dados", "importacoes velho", "periodo recente quando", "dados recente nao", "atualizar porque nao dados", "periodo porque nao", "~ dados recente", "periodo recente porque nao", "dados periodo nao", "atualizar base nao", "atualizar dados erro", "atualizar erro", "atualizar base erro"),
        new("baixar-de-novo", AssistantCommand.OpenPreferences,
            "Em Preferências, clique em “Baixar tudo de novo”. A base é refeita com os dados do Comex Stat, e a atual continua disponível até a nova ficar pronta.",
            "novamente quero", "novamente corrigir quero", "baixar novamente quero", "baixar todas", "baixar restaurar", "~ baixar novamente", "baixar base!", "baixar novamente!", "baixar base novamente!", "baixar todas dados", "baixar base todas", "base erro", "restaurar baixar dados", "baixar base recente", "base importacoes erro"),
        new("pausa", AssistantCommand.None,
            "O Comex Stat limita os pedidos e, às vezes, manda esperar. Aguarde o prazo mostrado em Preferências: o LIARTE respeita a pausa, e a base que você já tem continua funcionando.",
            "pausa!!", "comex pausa", "atualizar pausa", "dados pausa"),
        new("cancelar-atualizacao", AssistantCommand.OpenPreferences,
            "Em Preferências, clique em “Cancelar”. O que já foi recebido é aproveitado na próxima atualização.",
            "atualizar cancelar", "baixar cancelar", "atualizar dados cancelar"),
        new("primeira-carga", AssistantCommand.OpenPreferences,
            "Na primeira abertura, o aplicativo baixa os dados do Comex Stat, em cerca de 4 minutos. O andamento aparece em Importações e em Preferências. Se parar, clique em “Verificar atualizações”: ele continua de onde estava.",
            "erro baixar", "erro baixar dados", "primeira", "vazio dados!", "vazio!", "primeira baixar", "quando baixar", "quando baixar dados", "primeira quando", "vazio base", "quando primeira aplicativo", "baixar dados quando", "importacoes vazio nao"),
        new("sem-internet", AssistantCommand.None,
            "Funciona sem internet com os dados que já foram baixados, e eu também respondo. A conexão só é necessária para buscar meses novos e versões novas.",
            "internet!", "internet usar", "internet aplicativo", "internet lia", "internet dados", "internet atualizar", "internet base"),
        new("fonte", AssistantCommand.None,
            "Em Importações, os dados vêm do Comex Stat, o portal do governo federal. Em Estoque, vêm do arquivo que você abrir.",
            "fornecedor!", "fornecedor dados!", "dados confiar", "importacoes confiar", "comex oque dados"),
        new("editar-dados", AssistantCommand.None,
            "O LIARTE só consulta: não inclui, altera nem apaga registros, nem aqui nem nos sistemas da empresa.",
            "tabela corrigir!", "numeros corrigir!", "tabela corrigir como", "numeros corrigir como", "dados corrigir!", "editar dados", "editar importacoes", "editar registros", "mudar dados", "apagar dados", "apagar registros", "apagar importacoes", "mudar registros", "editar tabela", "editar numeros", "editar estoque", "corrigir dados", "mudar tabela", "mudar numeros", "editar", "mudar estoque editar"),
        new("produtos", AssistantCommand.None,
            "Ainda não dá para acrescentar produtos: o LIARTE acompanha uma lista fixa. Para ver todos, pergunte “quais produtos você acompanha?”.",
            "colocar ncm", "editar ncm", "ncm lista", "?colocar lista", "?acompanhar", "~ acompanhar produto", "colocar produto", "colocar produto lista", "colocar demais produto", "editar produto", "editar recente produto", "porque nao produto", "editar produto base", "editar demais produto", "editar produto importacoes", "editar tabela produto", "editar numeros produto"),

        // Cópias
        new("copias", AssistantCommand.OpenPreferences,
            "Uma cópia é criada depois de cada atualização dos dados, e as cinco mais recentes ficam em Preferências, em “Cópias de segurança”. “Criar cópia” faz uma na hora.",
            "copias onde base", "copias base", "erro sumiu", "erro sumiu todas", "erro sumiu dados", "copias!", "copias dados!", "copias editar!", "copias quando", "copias base!", "copias onde", "copias notificar", "copias quantos", "copias salvar", "copias importacoes"),
        new("restaurar", AssistantCommand.OpenPreferences,
            "Em Preferências, em “Cópias de segurança”, clique em “Restaurar” ao lado da data e confirme. A base substituída é guardada, não apagada.",
            "dados sumiu", "dados sumiu!", "copias anterior como", "restaurar copias", "restaurar", "restaurar copias!", "restaurar dados", "restaurar base", "restaurar anterior", "restaurar base anterior", "restaurar dados anterior", "copias restaurar dados", "usar copias"),

        // Estoque
        new("estoque", AssistantCommand.OpenInventory,
            "Estoque mostra a base que você abrir, em cinco partes: “Resumo”, com custo, quantidade e giro; “Posições”, com o saldo por filial e armazém; “Produtos”, com as vendas; “Comparar”, entre dois meses; e “Alertas”, com o que está parado ou acabando.",
            "estoque oque", "estoque menu", "estoque usar", "estoque ajuda", "estoque resumo", "estoque como", "estoque menu oque"),
        new("abrir-estoque", AssistantCommand.OpenInventory,
            "Em Estoque, clique em “Abrir base” e escolha um arquivo .liarte gerado pelo LIARTE 5. Se já houver uma, o botão é “Trocar base”. O arquivo original não é alterado.",
            "onde estoque", "estoque arquivo oque", "estoque base", "estoque arquivo", "estoque dados", "estoque atualizar!", "estoque base atualizar!", "estoque atualizar dados!", "estoque mudar base", "estoque vazio!", "ponto", "ponto arquivo", "ponto base", "estoque ponto", "vazio estoque base!", "estoque base mudar arquivo", "estoque liarte5", "estoque onde dados", "estoque editar base", "estoque arquivo onde",
            "estoque dados como", "estoque erro", "estoque nao"),
        new("estoque-bi", AssistantCommand.OpenInventory,
            "Por enquanto, Estoque só abre bases .liarte, geradas pelo LIARTE 5. Arquivos do Power BI e do Excel ainda não abrem.",
            "powerbi estoque!!", "estoque importacoes powerbi!!", "estoque powerbi excel", "estoque powerbi", "powerbi", "~ estoque usar powerbi", "estoque excel abrir!!", "estoque excel base", "estoque powerbi arquivo", "powerbi base", "powerbi arquivo", "estoque powerbi base", "powerbi dados", "powerbi aplicativo", "estoque arquivo excel", "estoque excel arquivo base"),
        new("base-anterior", AssistantCommand.OpenInventory,
            "Em Estoque, clique em “Trocar base”: as dez bases anteriores ficam guardadas ali, pela data, e voltam com um clique.",
            "estoque base anterior", "estoque restaurar", "estoque restaurar base", "estoque restaurar base anterior", "estoque anterior", "estoque copias", "estoque restaurar anterior"),
        new("estoque-antigo", AssistantCommand.OpenInventory,
            "A data ao lado do título é a da posição. Ela muda de cor quando passa de 31 dias. Para atualizar, clique em “Trocar base” e abra um arquivo mais novo.",
            "estoque velho!", "estoque periodo porque", "estoque periodo tema", "estoque periodo", "estoque alerta periodo", "estoque base velho", "estoque dados velho", "estoque quando atualizar"),
        new("exportar-estoque", AssistantCommand.OpenInventory,
            "Em Estoque, clique em “Exportar”, no alto à direita, ou use Ctrl+E. Sai um Excel com os filtros atuais. Estoque não gera PDF.",
            "exportar estoque!!", "excel estoque!!", "exportar excel estoque!!", "baixar estoque!", "baixar excel estoque!!", "pdf estoque!!", "exportar pdf estoque!!", "salvar estoque", "exportar alerta", "exportar posicoes", "exportar estoque arquivo!", "salvar excel estoque!!", "baixar pdf estoque!!"),
        new("filtrar-estoque", AssistantCommand.OpenInventory,
            "Em Estoque, clique em “Filtros”, ou em “Mais filtros”, em “Posições”: há produtos, grupos, tipos, filiais, armazéns, unidades, curva ABC, última venda e saldo. Marque o que quer e clique em “Aplicar”.",
            "~ estoque filial", "estoque filial", "filtro estoque", "filtro filial", "filtro estoque produto", "filtro estoque filial", "filtro abc", "filtro parado", "filtro estoque abc", "filtro posicoes"),
        new("cobertura", AssistantCommand.OpenInventory,
            "Cobertura é quantos dias o saldo dura no ritmo das vendas do período escolhido. Com filtro de armazém ela não aparece, porque as vendas não dizem de qual armazém saíram.",
            "cobertura", "cobertura estoque", "cobertura dias", "cobertura produto", "cobertura nao", "cobertura filial"),
        new("giro", AssistantCommand.OpenInventory,
            "Giro mensal vem pronto da base, do último fechamento. No “Resumo” de Estoque, aparece a mediana das posições com saldo.",
            "giro", "giro estoque", "giro periodo oque", "giro produto"),
        new("abc", AssistantCommand.OpenInventory,
            "A curva ABC separa os produtos pelo dinheiro parado em estoque: A reúne os que somam os primeiros 80 % do custo, B vai até 95 % e C fica com o restante.",
            "abc", "abc estoque", "abc produto"),
        new("alertas", AssistantCommand.OpenInventory,
            "Em Estoque, abra “Alertas”: ali estão os produtos parados, os de cobertura baixa e os sem venda registrada. Os limites, em dias, ficam no alto e podem ser mudados.",
            "oque produto giro nao", "semgiro", "semgiro produto", "semgiro produto estoque", "giro nao produto", "produto giro nao", "acabar", "acabar produto", "acabar estoque", "acabar estoque produto", "alerta", "alerta estoque", "alerta mudar", "mudar dias", "alerta mudar dias", "alerta parado", "parado", "parado produto", "parado estoque", "parado dias", "parado estoque produto", "alerta dias", "quantos dias parado", "alerta estoque mudar", "alerta cobertura", "alerta quantos"),
        new("historia-produto", AssistantCommand.OpenInventory,
            "Em Estoque, abra “Produtos” e clique em um deles: aparece a história de vendas, saldo e custo. “Voltar” retorna à lista.",
            "historia produto", "historia estoque", "estoque historia produto", "estoque produto", "estoque produto buscar", "estoque grafico produto"),
        new("comparar-estoque", AssistantCommand.OpenInventory,
            "Em Estoque, abra “Comparar”, escolha o que comparar e os dois meses. A diferença sai por produto ou por filial.",
            "comparar estoque", "comparar estoque periodo", "comparar estoque produto", "comparar filial", "comparar estoque filial", "comparar estoque anterior", "comparar posicoes"),
        new("posicoes", AssistantCommand.OpenInventory,
            "Em Estoque, abra “Posições”: cada linha é o saldo de um produto em uma filial e um armazém. O campo de busca aceita produto, código ou grupo.",
            "posicoes", "posicoes estoque", "posicoes produto", "posicoes filial", "estoque buscar"),
        new("lia-estoque", AssistantCommand.OpenInventory,
            "Ainda não respondo com números de Estoque, só de Importações. Posso explicar como usar a tela, que tem busca, filtros e alertas.",
            "estoque lia pergunta nao porque", "estoque pergunta porque nao", "lia estoque porque nao", "entender estoque nao", "entender estoque porque nao", "entender estoque", "lia estoque nao", "estoque pergunta nao", "estoque pergunta!", "estoque lia", "estoque lia pergunta", "estoque pergunta pode", "estoque lia entender"),

        // Lia
        new("perguntar", AssistantCommand.None,
            "Escreva do seu jeito, com ou sem abreviações: “quanto importamos de acetona em 2025?”, “preço do estireno mês a mês”, “quais estados mais importam MEK?”. Depois, continue com “e da Índia?”.",
            "exemplo", "exemplo pergunta!!", "exemplo lia", "pergunta", "pergunta lia", "lia usar", "lia oque pode", "lia ajuda", "pergunta usar", "oque pergunta pode", "lia conversa", "lia pergunta pode"),
        new("ensinar-lia", AssistantCommand.None,
            "Quando não reconheço uma palavra, aparece “Ensinar” ao lado dela: escreva o que ela quer dizer e clique em “Guardar”. Por exemplo, “solventes” pode ser “acetona e MEK”.",
            "aprendido notificar", "?falar oque", "aprendido lia notificar", "aprendido voz", "ensino", "ensino palavra", "como palavra", "palavra nao", "palavra editar", "ensino lia", "como lia aprendido", "lia recente aprendido", "ensino pergunta", "lia nao entender", "nao entender", "nao entender porque", "nao entender pergunta", "lia nao entender pergunta", "como lia entender", "ensino aprendido", "lia ensino pagina"),
        new("corrigir-lia", AssistantCommand.None,
            "Clique no polegar para baixo, no fim da resposta, e escreva o que você quis dizer. Da próxima vez, leio a pergunta desse jeito.",
            "corrigir!", "corrigir lia!", "corrigir pergunta!", "corrigir lia pergunta", "pergunta erro", "lia erro", "lia pergunta erro"),
        new("aprendido", AssistantCommand.None,
            "Clique em “Aprendido”, no alto desta conversa: ali está tudo o que guardei, e cada item pode ser apagado. O botão só aparece depois que há algo guardado.",
            "limpar aprendido!", "limpar aprendido lia!", "aprendido apagar oque", "apagar aprendido!", "apagar lia", "apagar aprendido lia!", "aprendido ensino!", "aprendido ensino lia!", "aprendido", "aprendido lia", "apagar aprendido", "aprendido oque", "apagar ensino", "limpar aprendido", "lia salvar oque", "apagar aprendido lia"),
        new("limpar-conversa", AssistantCommand.None,
            "Clique em “Limpar”, no alto, ou peça “limpe a conversa”. A conversa não é guardada: ela também some ao fechar o aplicativo.",
            "limpar lia", "apagar conversa!", "limpar conversa!", "limpar conversa", "apagar conversa", "conversa sumiu", "conversa salvar!", "historia conversa", "apagar historia", "conversa historia salvar", "limpar historia", "historia pergunta", "apagar pergunta", "conversa anterior"),
        new("conferir-lia", AssistantCommand.None,
            "Os números vêm sempre da base, nunca de um palpite. Abaixo de cada resposta está o recorte usado: produto, origem e período. O botão com o gráfico abre o mesmo recorte em Importações, para conferir.",
            "confiar pergunta tabela", "confiar pergunta numeros", "confiar", "confiar tabela", "confiar numeros", "confiar", "confiar lia", "confiar pergunta", "confiar lia pergunta", "confiar tabela lia", "confiar numeros lia", "lia corrigir pode", "confiar entender"),
        new("privacidade", AssistantCommand.None,
            "Nada do que você escreve sai deste computador. As perguntas, o que eu aprendo e a base de Estoque ficam só aqui. A internet é usada para baixar os dados públicos do Comex Stat e as versões novas.",
            "alguem pergunta", "alguem conversa", "alguem dados", "alguem", "privacidade!", "fora", "enviar pergunta internet!", "enviar internet", "pergunta internet enviar lia!", "privacidade dados", "privacidade lia", "enviar dados fora", "fora dados", "fora pergunta", "enviar fora", "enviar dados internet", "enviar dados", "internet dados fora", "privacidade estoque", "fora lia", "enviar pergunta", "enviar pergunta fora", "enviar estoque", "enviar dados comex", "privacidade dados estoque"),
        new("ia", AssistantCommand.None,
            "Não uso ChatGPT nem outro serviço da internet. Leio a pergunta com regras do próprio LIARTE e, quando não entendo, um modelo de linguagem instalado neste computador ajuda a reconhecer o que você quis dizer. Os números vêm sempre da base.",
            "chatgpt!!", "chatgpt lia!!", "chatgpt usar!!", "chatgpt internet!!", "chatgpt enviar dados!!", "chatgpt enviar!!", "chatgpt lia enviar dados!!"),
        new("voz", AssistantCommand.None,
            "Por enquanto, só por escrito. Se preferir falar, o Windows digita por você: clique no campo da pergunta e tecle Windows + H.",
            "falar", "falar lia", "falar pergunta", "falar voz", "voz lia", "voz", "voz pergunta", "enviar voz"),

        // Aparência e atalhos
        new("tema", AssistantCommand.OpenPreferences,
            "Em Preferências, em “Tema”, escolha “Claro”, “Escuro” ou “Automático”, que acompanha o Windows. Também posso mudar daqui: peça “mude para o modo escuro”.",
            "ofusca!!", "tema", "mudar tema", "escuro", "claro", "escuro claro", "tema escuro", "tema claro", "mudar interface", "mudar tema aplicativo", "tema aplicativo", "mudar tema windows"),
        new("tamanho", AssistantCommand.OpenPreferences,
            "Em Preferências, em “Tamanho da interface”, escolha 100, 110, 125 ou 150 %. Ctrl com + ou - faz o mesmo, e Ctrl+0 volta a 100 %.",
            "ampliar interface!!", "enxergar!!", "enxergar letra!!", "enxergar letra ampliar!!", "ampliar letra", "letra", "letra diminuir!", "mudar letra", "diminuir letra", "ampliar interface", "ampliar menu", "letra interface", "letra aplicativo", "diminuir menu", "ampliar aplicativo", "diminuir aplicativo", "~ ampliar tabela", "letra menu", "ampliar letra menu", "diminuir interface"),
        new("tela-cheia", AssistantCommand.None,
            "Tecle F11 ou use o primeiro botão no alto à direita da janela. Esc volta ao tamanho de antes; com o mouse, leve o ponteiro até o topo da tela.",
            "telacheia!!", "telacheia sumiu!!", "telacheia menu!!", "telacheia sumiu menu!!", "telacheia limpar!", "telacheia mudar!", "telacheia aplicativo!", "esc", "telacheia restaurar!"),
        new("atalhos", AssistantCommand.None,
            "Os principais: Ctrl+K busca, Ctrl+L abre a Lia ao lado da tela, Ctrl+S salva a consulta, Ctrl+E exporta, F5 atualiza a tela e Ctrl+1 a Ctrl+5 trocam de tela. F1 mostra a lista completa.",
            "atalho!", "atalho aplicativo!", "atalho usar!", "atalho menu!", "atalho todas!", "atalho qual!"),
        new("ir-para", AssistantCommand.None,
            "A busca fica no alto da janela e abre com Ctrl+K. Digite parte do nome de um produto, NCM, país, tela, ação ou consulta salva e tecle Enter. A última linha leva o que você escreveu para mim.",
            "buscar tela", "buscar menu", "buscar aplicativo", "buscar onde tela",
            "atalho buscar!", "irpara!", "atalho irpara!", "irpara menu!", "irpara usar!", "irpara consulta"),
        new("lia-ao-lado", AssistantCommand.None,
            "Clique em “Lia”, no alto à direita, ou use Ctrl+L: a conversa abre ao lado da tela, e “Mostrar na tela” leva a resposta para ela. Em uma janela estreita, abro na tela inteira.",
            "aolado lia!", "aolado conversa", "aolado pergunta", "aolado tela", "aolado lia abrir!", "aolado lia tela!"),
        new("painel", AssistantCommand.OpenAssistant,
            "O painel à direita acompanha a última resposta com números: valor mês a mês, preço por kg e origens do mesmo recorte. Ele muda quando você pergunta outra coisa. Só aparece na minha tela, com a janela larga, e dá lugar a uma tabela com muitas colunas.",
            "painel!", "painel oque!", "painel aolado!", "painel lia!", "painel aolado oque!", "painel sumiu!", "painel nao!", "painel aolado sumiu!", "painel aolado nao!", "painel usar!", "painel porque!", "painel lia oque!", "painel onde!", "painel lia sumiu!"),
        new("f5", AssistantCommand.None,
            "F5 refaz a consulta de Importações com os dados que já estão no computador. Para buscar meses novos, abra Preferências e clique em “Verificar atualizações”.",
            "f5!", "atalho f5!", "f5 atualizar!"),
        new("inicio", AssistantCommand.OpenHome,
            "Início mostra o último mês das importações, os preços que mais subiram e caíram, as maiores origens e os avisos do estoque. Tudo abre com um clique, e as setas ao lado do mês voltam aos anteriores. Os filtros das outras telas não mudam o Início.",
            "inicio oque", "inicio menu oque", "inicio usar", "inicio aplicativo"),
        new("ponto-cor", AssistantCommand.OpenHome,
            "Em Início, o ponto no fim de cada linha é o preço do mês mostrado: laranja na lista dos que subiram, azul na dos que caíram.",
            "ponto-cor!!", "ponto-cor inicio!!", "ponto-cor grafico!!", "ponto-cor oque!!", "ponto-cor grafico oque!!", "ponto-cor inicio oque!!", "ponto-cor tema oque!!"),
        new("precos-inicio", AssistantCommand.OpenHome,
            "As listas comparam o preço CIF por quilo do mês com o do mês anterior. Entram produtos com pelo menos 50 toneladas em cada um dos dois meses e no máximo 1 % do valor sem peso publicado, para um lote pequeno não parecer uma alta. “Mudou a origem” avisa que a troca de país ajuda a explicar o preço.",
            "mudouorigem!!", "alerta mudouorigem!!", "inicio preco", "inicio produto", "inicio preco porque", "inicio produto sumiu", "inicio produto nao", "inicio produto nao porque"),
        new("menus", AssistantCommand.None,
            "O menu à esquerda leva a Início, Importações, Estoque, Lia e Preferências. Com a janela estreita, só os ícones aparecem. No alto ficam a busca e o botão que me abre ao lado da tela.",
            "menu", "menu sumiu!", "menu usar", "menu aplicativo", "menu qual"),

        // Aplicativo
        new("comecar", AssistantCommand.OpenImports,
            "O LIARTE tem três partes: Importações, com os dados públicos do Comex Stat; Estoque, com a base que você abrir; e eu, que respondo sobre Importações. Um bom começo é abrir Importações, escolher os filtros e clicar em “Aplicar”.",
            "manual!!", "manual aplicativo!!", "manual usar!!", "aplicativo usar", "aplicativo oque", "aplicativo ajuda", "aplicativo como", "~ usar", "aplicativo menu", "primeira usar", "aplicativo usar oque", "usar ajuda", "aplicativo oque pode"),
        new("versao", AssistantCommand.OpenPreferences,
            "O número da versão está no fim da tela Preferências.",
            "versao", "versao aplicativo", "versao liarte5 qual", "versao usar", "versao qual onde"),
        new("atualizar-aplicativo", AssistantCommand.None,
            "O aplicativo procura uma versão nova ao abrir e a cada duas horas, e a baixa em segundo plano. Quando estiver pronta, aparece “Reiniciar e atualizar” no menu; se preferir, ela entra na próxima abertura.",
            "desligado atualizar", "desligar atualizar", "desligar atualizar notificar", "reiniciar", "reiniciar atualizar!!", "versao recente usar", "reiniciar aplicativo", "atualizar aplicativo!", "atualizar versao!", "atualizar versao aplicativo!", "versao recente", "versao recente aplicativo", "instalar versao recente", "instalar atualizar!", "instalar atualizar aplicativo!", "baixar versao recente", "baixar versao", "atualizar windows aplicativo", "atualizar aplicativo notificar", "atualizar versao recente!"),
        new("instalar", AssistantCommand.None,
            "Baixe o instalador na página do LIARTE no GitHub, github.com/Souzlx/Liarte_Interf, e abra o arquivo. Ele tem 1,34 GB e não pede administrador. O Windows mostra um aviso: escolha “Mais informações” e “Executar assim mesmo”, só com o arquivo baixado de lá.",
            "colocar computador", "colocar aplicativo computador", "link!!", "link baixar!!", "link instalar!!", "demais computador", "instalar", "instalar computador", "instalar aplicativo", "instalar aplicativo computador", "instalar demais computador", "baixar aplicativo", "aplicativo computador", "instalar colega", "instalar administrador", "administrador", "instalar onde", "instalar windows", "enviar aplicativo colega", "usar computador", "instalar computador colega"),
        new("aviso-windows", AssistantCommand.None,
            "O aviso aparece porque o instalador ainda não tem assinatura digital. Se o arquivo veio de github.com/Souzlx/Liarte_Interf, clique em “Mais informações” e em “Executar assim mesmo”.",
            "assinatura!!", "windows assinatura!!", "assinatura windows!", "assinatura instalar!", "windows alerta", "assinatura aplicativo!", "windows alerta instalar", "assinatura windows computador", "assinatura privacidade"),
        new("desinstalar", AssistantCommand.None,
            "No Windows, abra Configurações, Aplicativos instalados, procure LIARTE e escolha Desinstalar. Os seus dados continuam no computador, para o caso de instalar de novo.",
            "limpar aplicativo!", "apagar aplicativo!", "desinstalar!", "desinstalar aplicativo!", "apagar aplicativo", "limpar aplicativo computador", "desinstalar computador!", "desinstalar dados!", "desinstalar sumiu dados!", "desinstalar windows!"),
        new("pasta-dados", AssistantCommand.OpenPreferences,
            "A pasta dos dados aparece em Preferências, em “Pasta”. Ela guarda as bases, as cópias, as consultas salvas e o que eu aprendi. Ainda não dá para escolher outra.",
            "aplicativo onde salvar arquivo", "aplicativo arquivo onde", "pasta", "pasta onde", "pasta dados onde", "pasta dados", "dados onde salvar", "dados salvar", "base salvar onde", "pasta base", "pasta aplicativo", "mudar pasta", "mudar pasta dados", "computador dados salvar", "pasta mudar aplicativo"),
        new("outro-sistema", AssistantCommand.None,
            "O LIARTE 6 funciona só em Windows de 64 bits, por enquanto. Não há versão para celular, macOS, Linux ou navegador.",
            "outropc!!", "outropc aplicativo!!", "outropc instalar!!", "outropc versao!!", "outropc usar!!"),
        new("liarte-5", AssistantCommand.None,
            "Os dois podem ficar instalados juntos: cada um tem a sua pasta e os seus dados. O LIARTE 6 ainda é uma prévia; o LIARTE 5 é a versão estável e gera a base .liarte usada em Estoque.",
            "liarte5 anterior", "aplicativo anterior", "liarte5", "~ liarte5!!", "liarte5!!", "liarte5 usar", "liarte5 instalar", "liarte5 dados", "liarte5 desinstalar", "liarte5 versao", "liarte5 oque recente", "liarte5 comparar", "liarte5 sumiu dados"),
        new("lento", AssistantCommand.None,
            "Quando uso o modelo de linguagem, a primeira resposta demora mais e o LIARTE ocupa cerca de 2 GB de memória, devolvidos depois de dez minutos. Se continuar lento, feche outros programas e abra o LIARTE de novo.",
            "lento!", "quantos gigas computador", "quando lia", "lento", "lento aplicativo", "lento lia", "quantos gigas", "gigas", "gigas aplicativo", "quando pergunta", "lento computador", "lia quando", "lento porque", "gigas computador", "quando lia pergunta"),
        new("login", AssistantCommand.None,
            "O LIARTE não tem login nem senha: quem usa este computador com a sua conta do Windows abre o aplicativo.",
            "senha!!", "senha aplicativo!!", "senha mudar!!", "senha editar!!", "senha sumiu!!", "senha recente!!"),
        new("erp", AssistantCommand.None,
            "O LIARTE ainda não se conecta ao ERP nem a outros sistemas da empresa. Importações vem do Comex Stat, e Estoque, do arquivo que você abrir.",
            "erp!!", "erp dados!!", "erp estoque!!", "erp aplicativo!!", "erp excel!!", "erp enviar!!"),
        new("colegas", AssistantCommand.None,
            "Cada computador tem a própria base, as próprias consultas e o que eu aprendi nele. Para mostrar algo a alguém, use “Exportar” em Importações ou em Estoque.",
            "salvar colega", "colega usar aplicativo", "colega usar", "colega dados", "colega aplicativo", "colega computador", "enviar colega aplicativo", "colega aprendido", "lia colega"),
        new("idioma", AssistantCommand.None, "Por enquanto, o LIARTE está só em português.", "idioma", "idioma mudar", "idioma aplicativo", "idioma lia"),
        new("credito", AssistantCommand.None, "O LIARTE 6 ainda não tem a parte de Crédito. Hoje ele traz Importações, Estoque e a Lia.", "credito", "credito aplicativo", "credito menu", "credito sumiu", "credito quando"),
        new("sair", AssistantCommand.None,
            "Ao lado da tela, fecho no X ou com Ctrl+L. Para sair do LIARTE, use o X no alto à direita da janela.",
            "sair", "sair!", "sair aplicativo", "sair lia"),
        new("outro-computador", AssistantCommand.None,
            "Instale o LIARTE no computador novo: os dados do Comex Stat são baixados de novo, sozinhos. As consultas salvas e o que eu aprendi ficam no computador antigo.",
            "mudar computador", "mudar computador!", "computador recente", "mudar computador dados", "mudar computador aplicativo", "mudar computador recente"),
        new("numero-mudou", AssistantCommand.None,
            "Quando o Comex Stat publica um mês novo ou corrige um anterior, a base é atualizada e os números acompanham.",
            "porque mudar numeros", "porque mudar dados", "porque mudar importacoes", "porque mudar tabela", "porque numeros diferenca", "porque mudar preco"),
        new("notificacoes", AssistantCommand.None,
            "O LIARTE não envia notificações nem agenda relatórios. Os dados se atualizam sozinhos com o aplicativo aberto, e em Estoque a parte “Alertas” mostra o que precisa de atenção.",
            "alerta enviar", "alerta notificar", "alerta enviar notificar", "notificar", "notificar excel", "notificar arquivo", "notificar enviar", "notificar exportar", "notificar recente", "notificar enviar arquivo", "notificar aplicativo", "notificar estoque", "notificar preco"),
        new("problema", AssistantCommand.None,
            "Feche o LIARTE e abra de novo. Se continuar, em Preferências restaure uma cópia ou use “Baixar tudo de novo”. Se ainda assim não resolver, relate em github.com/Souzlx/Liarte_Interf/issues, sem anexar dados da empresa.",
            "aplicativo pergunta nao!!", "aplicativo pergunta parado", "erro aplicativo", "erro", "erro ajuda", "aplicativo nao erro", "erro menu", "erro tabela", "erro numeros", "erro aplicativo menu", "erro importacoes"),
        new("suporte", AssistantCommand.None,
            "Relate em github.com/Souzlx/Liarte_Interf/issues. Diga o que tentou fazer, a versão, que está no fim de Preferências, e a mensagem de erro. Nunca anexe bases ou dados da empresa: a página é pública.",
            "erro falar", "suporte falar", "suporte!", "suporte voz", "suporte erro", "suporte aplicativo", "enviar erro", "enviar suporte", "ajuda suporte", "suporte editar"),
    ];
}
