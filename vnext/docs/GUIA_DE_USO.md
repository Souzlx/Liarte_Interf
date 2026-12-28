# Guia de uso

## Instalar

1. Baixe o instalador do LIARTE 6 na [página inicial do repositório](../../README.md#baixar). Ele tem 1,34 GB, porque traz o modelo de linguagem da Lia.
2. Abra o arquivo. Como ele ainda não tem assinatura digital, o Windows mostra um aviso: escolha **Mais informações** e **Executar assim mesmo**. Faça isso só com o arquivo baixado de lá.
3. Na primeira abertura, o aplicativo baixa os dados do Comex Stat desde 1997, em cerca de 4 minutos.

Não é preciso ser administrador. O LIARTE 5 continua funcionando ao lado, com os dados dele.

## Importações

![Resumo das importações](evidencias/resumo-claro.png)

- **Filtros:** período, base, produtos, origens, UF e URF. A escolha vale depois de **Aplicar**.
- **Base geral** traz NCM, URF e valor CIF. **Base municipal** traz SH4, município e valor FOB. As duas nunca são somadas.
- **Resumo** mostra os totais, o gráfico mensal e as maiores origens; **Ver todas** abre a lista completa. Abaixo, compara com o mesmo período do ano anterior e mostra a concentração e o preço das maiores origens com pelo menos 1.000 kg; **Ver todas** inclui as demais. **Compras** compara o preço por kg de cada país. **Registros** lista cada linha publicada.
- **Exportar** gera o Excel do período completo, o Excel com os filtros atuais ou o PDF.

### Consultas salvas

![Consulta salva aberta, com dados de demonstração](evidencias/consulta-salva.png)

A estrela no fim dos filtros guarda o recorte com um nome. As consultas aparecem abaixo do título, e a que está na tela fica destacada.

- **Sempre os últimos 12 meses** acompanha a chegada de meses novos. **Fixo** mantém os meses escolhidos.
- Para renomear ou excluir, abra a consulta e use a estrela de novo.
- Para trocar os filtros de uma consulta, salve com o mesmo nome; o botão vira **Substituir**.
- Cabem 20. Elas ficam só neste computador.

### Comparação

![Comparação com o ano anterior](evidencias/comparacao.png)

Passe o mouse sobre os gráficos, ou use as setas do teclado, para ler cada mês. Quando a base não cobre todo o período anterior, a comparação não aparece.

A fonte soma cada mês por produto, país, UF e local. Um registro não é um embarque, e a fonte não informa o fornecedor.

## Estoque

![Resumo de Estoque, com dados de demonstração](evidencias/estoque.png)

**Abrir base** lê um arquivo `.liarte` gerado pelo LIARTE 5. O arquivo original não é alterado. A data da posição fica ao lado do título e vira aviso depois de 31 dias.

- **Resumo:** custo, quantidade, giro e tempo desde a última venda.
- **Posições:** saldo por produto, filial e armazém.
- **Produtos:** vendas em 1, 3 ou 6 meses, comparadas com o período anterior. Um clique abre a história do produto.
- **Comparar:** diferença entre dois meses.
- **Alertas:** produtos parados ou com pouca cobertura, com limites que você escolhe.

As dez bases anteriores ficam guardadas e podem voltar.

## Lia, a assistente

![Conversa com a Lia, com dados de demonstração](evidencias/assistente.png)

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

**Conversa.** A Lia responde a cumprimentos, agradecimentos e perguntas como "quem é você?" e "o que você sabe fazer?". Acompanha o seu jeito de falar e, se você disser "me chamo Ana", passa a usar o seu nome. Em **Aprendido** dá para ver e apagar essas duas lembranças; "esqueça meu nome" também funciona. Palavrões e provocações recebem uma resposta educada.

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
| `LIARTE-VNext\padrao\dados` | Bases, cópias, consultas salvas, alertas e aprendizado da Lia | Permanece |
| `LIARTE-VNext\padrao\logs` | Registros técnicos de sete dias, sem valores nem filtros | Permanece |

## Atalhos

![Ir para, com dados de demonstração](evidencias/ir-para.png)

| Tecla | O que faz |
| --- | --- |
| `Ctrl+K` | **Ir para:** digite parte do nome de uma consulta salva, ação ou tela e tecle `Enter` |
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
