# Guia de uso

## Instalar

1. Baixe o instalador do LIARTE 6 na [página inicial do repositório](../../README.md#baixar). Ele tem 1,34 GB, porque traz o modelo de linguagem da Lia.
2. Abra o arquivo. Como ele ainda não tem assinatura digital, o Windows mostra um aviso: escolha **Mais informações** e **Executar assim mesmo**. Faça isso só com o arquivo baixado de lá.
3. Na primeira abertura, o aplicativo baixa os dados do Comex Stat desde 1997, em cerca de 4 minutos.

Não é preciso ser administrador. O LIARTE 5 continua funcionando ao lado, com os dados dele.

## Início

![Início, com dados de demonstração](evidencias/inicio.png)

O último mês das importações, comparado com o anterior, e o que pede atenção no Estoque. Tudo abre com um clique: um número, um produto, uma origem ou um aviso.

- As setas ao lado do mês voltam e avançam. Os filtros das outras telas não mudam o Início.
- **Preços que subiram** e **Preços que caíram** comparam o CIF por kg dos dois meses. Só entram produtos com pelo menos 50 toneladas em cada mês e no máximo 1 % do valor sem peso publicado, para um lote pequeno não parecer uma alta.
- **Mudou a origem** aparece quando um país ganhou ou perdeu pelo menos 25 pontos do peso do produto e isso ajuda a explicar o preço. A dica mostra o país e as duas partes.

## Buscar

![Busca aberta, com dados de demonstração](evidencias/buscar.png)

No alto da janela, ou com `Ctrl+K`. Encontra produto, NCM, país, consulta salva, tela e ação. A última linha envia o que você escreveu para a Lia.

## Importações

![Resumo das importações, com dados de demonstração](evidencias/resumo-claro.png)

- **Período** fica ao lado das abas. **Filtros** abre produtos, origens, estados, portos e aeroportos e a base. A escolha vale depois de **Aplicar**; o que está em uso aparece ao lado, e o X retira.
- **Clique em um mês do gráfico** para ver só ele, comparado com o mês anterior. **Clique em uma origem** para filtrar por ela. Outro clique desfaz.
- Os três pontos do gráfico trazem outras medidas, a média de 3 meses, os valores em tabela, **Copiar** e **Ampliar**.
- **Base geral** traz NCM, porto ou aeroporto e valor CIF. **Base municipal** traz SH4, município e valor FOB. As duas nunca são somadas.
- **Resumo** mostra os totais, o gráfico mensal, todas as origens e os produtos. Abaixo, compara com o mesmo período do ano anterior e mostra a concentração e o preço das maiores origens com pelo menos 1.000 kg; **Ver todas** inclui as demais. **Compras** compara o preço por kg de cada país. **Registros** lista cada linha publicada; o botão com três colunas mostra ou esconde cada uma.
- **Exportar** gera o Excel do período completo, o Excel com os filtros atuais ou o PDF.

### Página do produto

![Página de um produto, com dados de demonstração](evidencias/produto.png)

Clique em um produto, no Início ou no Resumo, ou procure por ele. A página traz o preço mês a mês contra o ano anterior, as origens e os portos.

- **Origem mais barata** só considera quem respondeu por pelo menos 1 % do peso e 1.000 kg no período.
- **Acompanhar** guarda o produto entre as consultas salvas. **Ver registros** abre as linhas publicadas.

### Consultas salvas

![Consulta salva aberta, com dados de demonstração](evidencias/consulta-salva.png)

A estrela, no alto à direita, guarda o recorte com um nome. As consultas aparecem abaixo do título, e a que está na tela fica destacada.

- **Sempre os últimos 12 meses** acompanha a chegada de meses novos. **Fixo** mantém os meses escolhidos.
- Para renomear ou excluir, abra a consulta e use a estrela de novo.
- Para trocar os filtros de uma consulta, salve com o mesmo nome; o botão vira **Substituir**.
- Cabem 20. Elas ficam só neste computador.

### Comparação

![Comparação com o ano anterior](evidencias/comparacao.png)

Passe o mouse sobre os gráficos, ou use as setas do teclado, para ler cada mês. Quando a base não cobre todo o período anterior, a comparação não aparece.

A fonte soma cada mês por produto, origem, estado e porto. Um registro não é um embarque, e a fonte não informa o fornecedor.

## Estoque

![Resumo de Estoque, com dados de demonstração](evidencias/estoque.png)

**Abrir base** lê um arquivo `.liarte` gerado pelo LIARTE 5. O arquivo original não é alterado. A data da posição fica ao lado do título e vira aviso depois de 31 dias.

- **Resumo:** custo, quantidade, giro e tempo desde a última venda.
- **Posições:** saldo por produto, filial e armazém, com as colunas que você escolher.
- **Produtos:** vendas em 1, 3 ou 6 meses, comparadas com o período anterior. Um clique abre a história do produto.
- **Comparar:** diferença entre dois meses.
- **Alertas:** produtos parados ou com pouca cobertura, com limites que você escolhe.

As dez bases anteriores ficam guardadas e podem voltar.

## Lia, a assistente

![Conversa com a Lia, com dados de demonstração](evidencias/assistente.png)

**Painel da resposta.** À direita da conversa ficam o valor mês a mês, o preço por kg e as origens do que você acabou de perguntar. O painel troca a cada resposta com números. Se você perguntou por um mês só, os gráficos mostram um ano, com o mês em destaque. **Abrir em Importações** leva o mesmo recorte para a tela. Em janela estreita, ou quando a resposta é uma tabela larga, o painel dá lugar à conversa.

**Ao lado da tela.** O botão **Lia**, no alto à direita, ou `Ctrl+L`, abre a conversa sem sair de onde você está. **Mostrar na tela** leva o recorte da resposta para Importações. Em uma janela estreita, ela ocupa a tela inteira.

![Lia ao lado de Importações, com dados de demonstração](evidencias/lia-ao-lado.png)

Responde perguntas sobre Importações com os dados que já estão no computador. Nada é enviado para fora. Pode chamá-la pelo nome: "Lia, quanto importamos de acetona em 2025?"

| Para saber | Pergunte |
| --- | --- |
| Um total | "Quanto importamos de acetona em 2025?" |
| Uma lista | "Quais estados mais importam MEK?" |
| Um preço | "Preço do estireno mês a mês" |
| Uma participação | "Qual a participação da China nos acetatos?" |
| Uma participação que mudou | "A participação da China na acetona aumentou?" |
| Uma comparação | "Importações do 3º trimestre contra o 2º" |
| Duas listas cruzadas | "Importações por país e por porto" |
| Vários números juntos | "Valor, peso e preço por país" |
| O primeiro de cada | "Qual o principal país de cada porto?" |
| A variação de cada período | "Variação mensal da acetona em 2025" |
| Quando mudou | "Em quais meses o preço do estireno caiu?" |
| Tudo menos uma parte | "Importações em 2025 sem a China" |
| Tudo menos uma combinação | "Importações em 2025 sem a acetona da China" |
| Quem entrou e quem saiu | "Quais países começaram a vender acetona em 2025?" |
| A primeira vez | "Quando foi a primeira importação de MEK?" |
| Um termo de importação | "O que é drawback?", "qual a diferença entre CIF e CFR?" |
| Um produto ou a própria base | "Para que serve o estireno?", "qual o NCM da acetona?", "até quando vão os dados?" |
| Uma região | "Quanto veio da Europa para o Nordeste?" |
| A continuação da conversa | "E da Índia?" |

**Escreva como quiser.** Abreviações, gírias e erros de escrita são entendidos: "oq mais veio da xina ano passado", "qto custa a asetona". Quando a palavra pode ser outra coisa, a Lia sugere a forma certa, que só é respondida depois do clique, ou diz o que não reconheceu. Um produto que não é acompanhado, como metanol, nunca é trocado por um parecido.

**Dúvidas de uso.** Pergunte como fazer qualquer coisa no LIARTE: "como exporto para o Excel?", "como mudo o período?", "onde ficam as cópias de segurança?". Abaixo da explicação, um atalho abre a tela citada. Funciona mesmo antes de baixar a base.

**O que a base não tem.** Lucro, impostos, prazos, empresas e cotações não estão no Comex Stat. A Lia diz isso e sugere a pergunta mais próxima que ela sabe responder, com o produto citado.

**Conversa.** A Lia responde a cumprimentos, agradecimentos e perguntas como "quem é você?" e "o que você sabe fazer?". Acompanha o seu jeito de falar e, se você disser "me chamo Ana", passa a usar o seu nome. Em **Aprendido** dá para ver e apagar essas duas lembranças; "esqueça meu nome" também funciona. Entende erros, abreviações e figurinhas. Sobre outros assuntos, responde curto e volta para as importações. Palavrões e provocações recebem uma resposta educada.

Ela também obedece a "abra o estoque", "mude para o modo escuro" e "limpe a conversa".

**Confira o recorte.** Abaixo de cada resposta aparecem produto, origem e período considerados. O botão com o gráfico abre o mesmo recorte em Importações. Ele não aparece quando uma combinação foi excluída, porque aquela tela não tem esse filtro.

**Quando ela não entende,** diz qual palavra não reconheceu e não arrisca um número. **Ensinar** guarda o significado: "solventes" pode querer dizer "acetona e MEK". O polegar para baixo corrige uma leitura errada; **Aprendido** lista e apaga o que foi ensinado.

Ela não explica causas, não faz previsões e ainda não responde sobre Estoque. Veja os [limites conhecidos](adr/0010-assistente-ia.md#limites-conhecidos).

## Atualizações e cópias

- **Dados:** com o aplicativo aberto, ele verifica a cada cinco minutos se o Comex Stat publicou algo novo. Em **Preferências**, **Verificar atualizações** faz isso na hora e **Baixar tudo de novo** refaz a base.
- **Aplicativo:** ele procura uma versão nova ao abrir e a cada duas horas, baixa em segundo plano e a instala na próxima abertura.
- **Cópias de segurança:** uma é criada depois de cada atualização dos dados, e as cinco mais recentes ficam em **Preferências**. **Restaurar** guarda a base substituída, sem apagá-la.

## Onde ficam os arquivos

| Pasta em `%LOCALAPPDATA%` | Conteúdo | Ao desinstalar |
| --- | --- | --- |
| `LiarteApp` | Aplicativo | É removida |
| `LIARTE-VNext\padrao\dados` | Bases, cópias, consultas salvas, alertas, colunas escolhidas e aprendizado da Lia | Permanece |
| `LIARTE-VNext\padrao\logs` | Registros técnicos de sete dias, sem valores nem filtros | Permanece |

## Atalhos

| Tecla | O que faz |
| --- | --- |
| `Ctrl+K` | Busca produto, NCM, país, consulta salva, tela ou ação |
| `Ctrl+L` | Abre ou fecha a Lia ao lado da tela |
| `Ctrl+S` | Salva a consulta |
| `Ctrl+E` | Exporta o que está na tela |
| `F5` | Refaz a consulta de Importações na base local |
| `Ctrl+1` a `Ctrl+5` | Início, Importações, Estoque, Lia e Preferências |
| `Ctrl` com `+`, `-` ou `0` | Aumenta, diminui ou volta a 100 % o tamanho da interface |
| `F11` | Tela cheia |
| `Esc` | Fecha o que está aberto por cima ou sai da tela cheia |
| `F1` | Lista de atalhos |

O tamanho da interface também fica em **Preferências**: 100, 110, 125 ou 150 %.

`F11` abre a tela cheia, como o primeiro botão no alto à direita. `Esc` volta ao tamanho de antes; com o mouse, leve o ponteiro até o topo da tela.

## Algo deu errado

| Situação | O que fazer |
| --- | --- |
| "A fonte pediu uma pausa" | Aguarde o prazo mostrado. A base atual continua funcionando |
| A base não abre | Em **Preferências**, restaure uma cópia ou use **Baixar tudo de novo** |
| A Lia respondeu outra coisa | Use o polegar para baixo. Se persistir, [relate](../../SUPPORT.md) a pergunta e o que esperava |
| Outro problema | [Suporte](../../SUPPORT.md). Nunca anexe bases ou dados da empresa |
