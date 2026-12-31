# Histórico de versões do LIARTE 6

A mais recente vem primeiro. Todas são prévias; a versão estável do LIARTE é a [5.3.1](../docs/RELEASE_5.3.1.md).

## 6.0.0-beta.18, 30/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.18)

Traz também o que estava pronto como 6.0.0-beta.17, que não foi publicada separadamente.

- Na tela da Lia, um **painel ao lado da conversa** acompanha a última resposta: valor mês a mês, preço por kg e origens do mesmo recorte. Ele não repete o que a resposta já mostra, troca junto com o assunto e fica parado durante uma conversa. **Abrir em Importações** leva o recorte para a tela.
- Sem conversa, as perguntas sugeridas ficam no painel. Em janela estreita, ou diante de uma tabela larga, ele dá lugar à conversa.
- Nos gráficos de linha, o último mês aparece sempre no eixo.
- A Lia entende muito mais conversas escritas com erro, abreviação ou só uma figurinha: "bmo dia", "obrgada", "tô cançado", "👍". Quando as regras não conhecem a frase, o modelo instalado no computador ajuda a reconhecer o assunto. O texto da resposta continua sendo um dos que a Lia já tem.
- Mais formas de pedir um número: "acetona 2024x2025", "acetona 24x25", "MEK 24 25", "3t25", "acetona mais MEK", "há 6 meses", "faz tempo que não vem MEK", "tô achando a acetona cara". Depois de uma resposta, também "qual a diferença?" e "soma os dois".
- Acento, vírgula, hífen, aspas, cifrão e maiúsculas não mudam mais a resposta da Lia: "o que e MEK", "2914-11-00", "E.U.A.", "S. Paulo", "U$" e texto colado de um PDF são lidos como o esperado. "Acetona US$/kg" mostra o preço, e "acetona da UE", só a União Europeia.
- A busca aberta logo que o programa inicia mostra os produtos e países assim que eles são lidos, sem perder a linha escolhida com as setas, e o produto aberto nesse momento continua na tela.
- Novas explicações sobre o uso: de quem são os dados, como salvar uma resposta, comparar produtos, falhas e média no gráfico, sinal de menos, trocar de computador e por que um número mudou.
- "O gráfico sumiu", "passei de ano", "1 min" e outras frases que não são perguntas não recebem mais um número.
- Na conversa com a Lia, a barra de rolagem não passa mais por cima do texto em janelas estreitas.
- Perguntas de cultura geral ("me conta a história do Brasil") e sobre como um produto é feito não recebem mais um número: a Lia diz que não é com ela e volta às importações.
- Restaurar uma cópia espera alguns segundos quando a base está ocupada, em vez de falhar na primeira tentativa.
- Quem fala em morrer, mesmo no meio de outra frase, recebe o telefone do CVV.

## 6.0.0-beta.16, 28/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.16)

- A Lia conversa sobre muito mais assuntos do dia a dia e responde a "consegue me ajudar com o quê?", "como você chegou nesse número?", "isso é em dólar?" e "o sistema caiu".
- A interrogação não faz mais diferença: com ou sem "?", a resposta é a mesma.
- Quando não sabe responder, a Lia diz com o que pode ajudar e dá um exemplo.
- "Me dá um resumo", "novidades" e "como está o mercado" mostram números. "Jan 25" é entendido como janeiro de 2025, e "nos últimos anos" mostra ano a ano.
- "Claro", sozinho, não muda mais o tema.
- No Início, **Mudou a origem** avisa quando a troca de país ajuda a explicar a alta ou a queda do preço de um produto.

## 6.0.0-beta.15, 28/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.15)

- **Início** mostra o último mês das importações, os preços que mais subiram e caíram, as maiores origens e os avisos do Estoque. Cada item abre a tela correspondente.
- **Busca** no alto da janela, com `Ctrl+K`: produto, NCM, país, consulta salva, tela ou ação. Substitui o "Ir para".
- **Página do produto**, com o preço mês a mês contra o ano anterior, as origens e os portos. **Acompanhar** a guarda entre as consultas salvas.
- **Lia ao lado da tela**, com `Ctrl+L`. **Mostrar na tela** leva a resposta para Importações.
- No Resumo, um clique em um mês do gráfico ou em uma origem filtra por ele, e outro clique desfaz. Todas as origens aparecem na lista, e os produtos ganharam uma.
- Os filtros ficam recolhidos em **Filtros**, e os que estão em uso continuam visíveis. A média de 3 meses do gráfico passou para o menu de três pontos.
- **Registros** e **Posições** permitem escolher as colunas.
- A conversa da Lia e as Preferências começam na mesma margem da busca e das outras telas.
- Portos e aeroportos aparecem com o nome de leitura, como "Porto de Santos". O nome publicado continua na dica.

## 6.0.0-beta.14, 28/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.14)

- A Lia tira dúvidas de uso: "como exporto para o Excel?", "como salvo uma consulta?", "por que não aparece dezembro?". Quando a resposta depende de uma tela, um atalho abaixo dela a abre. Se não souber explicar, ela diz.
- Palavras comuns do português não atrapalham mais a leitura: "procure em março de 2025 em específico" responde março de 2025. Uma palavra que muda o pedido continua sendo avisada quando a Lia não sabe tratá-la.
- Entende mais jeitos de pedir: "como se comportou o preço", "separa por país", "com exceção da China", "o que me interessa é o valor por país".
- "O preço vai subir?" e "quanto vamos importar?" recebem o aviso de que a base não faz previsões. Antes, a resposta trazia números passados.
- Explica mais de 140 termos de importação, como Duimp, drawback, CFR e demurrage, e diz o que é cada produto acompanhado.
- Quando a base não tem o que foi pedido, como lucro, imposto, prazo ou cotação, a Lia diz isso e sugere uma pergunta próxima, com o produto citado.
- Conhece mais de 15 mil formas de palavras do dia a dia. Elas não são mais trocadas por países ou estados, e a Lia não pede para aprendê-las.
- Responde com tato a frases sobre outros assuntos: uma notícia triste, uma dor, uma boa notícia, um comentário.
- "No mês recente" é o último mês da base, e "com frete, preço e seguro" mostra os três números.

## 6.0.0-beta.13, 27/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.13)

- A Lia entende abreviações, gírias e palavras escritas errado, como "oq", "qto", "asetona" e "xina". Um produto que não é acompanhado nunca é trocado por um de nome parecido.
- Quando não entende, sugere o que a pessoa quis dizer: um nome parecido ou, com um modelo de linguagem que roda no próprio computador, o tipo da pergunta. Só responde depois do clique.
- Novas respostas: participação que mudou, em pontos percentuais; origens e produtos que entraram ou saíram; primeira importação; o que é CIF, FOB, NCM, SH4 e URF; o NCM de um produto; os produtos acompanhados; a fonte e o período da base.
- "O melhor mês para comprar" passou a ser o de menor preço, e não o de maior valor importado.
- "Desde o ano passado" vai até o último mês da base, e "em relação a 2024" compara este ano com 2024. "O preço do petróleo" não responde mais com o da resina de petróleo.
- O modelo de linguagem acompanha o instalador, que passa de 72 MB para 1,34 GB. A atualização a partir da beta 12 tem esse tamanho.

## 6.0.0-beta.12, 27/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.12)

- A Lia conversa: responde a "bom dia", "tudo bem?", "obrigado" e outras frases simples, sem repetir sempre a mesma frase. Um cumprimento antes da pergunta é retribuído acima da resposta.
- Ela acompanha o jeito de quem fala, mais informal ou mais formal, e lembra o nome de quem se apresenta. Essas lembranças ficam só no computador e podem ser apagadas em **Aprendido**.
- Palavrões e provocações recebem uma resposta educada. Não são repetidos, ensinados nem lembrados, e uma pergunta que venha com um deles ainda é respondida.

## 6.0.0-beta.11, 27/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.11)

- A Lia mostra vários números na mesma tabela: "valor e peso por país", "valor, peso e preço por mês". Antes, "valor e frete por país" trazia só o frete.
- "China e Índia, lado a lado" compara as duas.
- Quando falta um nome depois de "nem", a Lia cita o nome. Pedidos de planilha indicam onde fica a exportação.
- No Resumo, a lista curta de preço por origem traz só origens com pelo menos 1.000 kg. **Ver todas** continua mostrando todas.

## 6.0.0-beta.10, 27/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.10)

- O aplicativo procura uma versão nova a cada duas horas, e não mais uma vez por dia. Uma tentativa que falha se repete no mesmo prazo.

## 6.0.0-beta.9, 27/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.9)

- A Lia cruza duas listas em uma tabela: "importações por país e por porto", "preço da acetona por país mês a mês".
- Diz o primeiro de cada item: "qual o principal país de cada porto?".
- Mostra a variação de cada mês, trimestre, semestre ou ano, e responde "em quais meses o preço caiu?" e "qual mês mais cresceu?".
- Exclui uma combinação: "importações sem a acetona da China".
- Perguntas com duas listas ou dois números, como "valor e peso por país", não são mais respondidas pela metade.

## 6.0.0-beta.8, 27/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.8)

- A assistente ganhou um nome: **Lia**. Ela atende por ele em qualquer ponto da frase, e as respostas continuam as mesmas.

## 6.0.0-beta.7, 27/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.7)

- **Consultas salvas:** a estrela ao lado dos filtros guarda o recorte com um nome. Um clique abre de novo, e o período pode acompanhar os meses novos ou ficar fixo.
- **Tamanho da interface** em Preferências: 100, 110, 125 ou 150 %, também por Ctrl mais e Ctrl menos.
- **Ir para**, em Ctrl K: encontra consultas salvas, ações e telas pelo nome.
- Atalhos para salvar, exportar e atualizar. F1 mostra a lista completa.
- O último mês do gráfico passou de verde para laranja, que se distingue do azul também com daltonismo.
- A faixa do Windows no topo saiu: o aplicativo ocupa a janela inteira, na própria cor.
- Tela cheia, sem a barra de tarefas, pelo botão no alto à direita ou por F11. Esc volta ao tamanho de antes.

## 6.0.0-beta.6, 27/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.6)

- O Resumo de Importações compara valor, peso e CIF/kg com o mesmo período do ano anterior, com gráficos mês a mês.
- Mostra quanto das compras depende da maior origem, das três maiores e de quantas origens somam 80 %.
- Mostra o preço por kg de cada origem, a variação e a evolução no período.
- **Ver todas** ou um clique em "Outras" abre a lista com cada origem.
- Uma participação muito pequena aparece como "< 0,1 %", e não mais como zero.

## 6.0.0-beta.5, 27/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.5) · [PR 24](https://github.com/Souzlx/Liarte_Interf/pull/24)

- O Assistente aceita exclusões, continentes, blocos, regiões do Brasil, trimestres e semestres.
- Reconhece todos os países, UFs, portos e municípios da base, inclusive por outros nomes.
- A última consulta não se perde mais ao fechar o aplicativo.
- O instalador é ensaiado em duas gerações do Windows, com e sem administrador.

## 6.0.0-beta.4, 27/12/2026

[Publicação](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.4) · [PR 23](https://github.com/Souzlx/Liarte_Interf/pull/23)

Primeira versão publicada no GitHub.

- Correções do Assistente encontradas em mais de 350 mil perguntas sorteadas.

## 6.0.0-beta.3, 27/12/2026

Entregue só ao responsável, para teste.

- O Assistente conta importações quando a pergunta pede um número e acha a maior compra de um ano. São correções do primeiro uso real.

## 6.0.0-beta.2, 26/12/2026

Entregue só ao responsável, para teste.

- Estoque: Resumo, Posições, Produtos, Comparar, Alertas e Excel ([PR 21](https://github.com/Souzlx/Liarte_Interf/pull/21)).
- Assistente: perguntas sobre Importações, aprendizado e comandos ([PR 22](https://github.com/Souzlx/Liarte_Interf/pull/22)).
- Linha de média integrada ao gráfico.

## 6.0.0-beta.1, 26/12/2026

Usada nos ensaios do instalador.

- Importações completa, com dados reais do Comex Stat, Excel, PDF e cópias de segurança ([PR 17](https://github.com/Souzlx/Liarte_Interf/pull/17) e [PR 18](https://github.com/Souzlx/Liarte_Interf/pull/18)).
- Instalador e atualização automática ([PR 20](https://github.com/Souzlx/Liarte_Interf/pull/20)).
