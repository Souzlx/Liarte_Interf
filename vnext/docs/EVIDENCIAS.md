# Evidências

Coletadas em 26/12/2026 em uma única máquina: Ryzen 7 5700X, 32 GB, SSD, Windows 11 Pro 26300, .NET 10.0.16, compilação Release. Todos os dados são sintéticos.

## Testes automatizados

| Suíte | Resultado | O que cobre |
| --- | --- | --- |
| `LIARTE.Modules.Imports.Tests` | 285 aprovados | Regras, 67 consultas e 67 conjuntos de gráficos comparados com o Python, SQLite, sincronização, cópias, exportação, contrato HTTP simulado e ensaio da homologação |
| `LIARTE.Modules.Inventory.Tests` | 74 aprovados | Regras, arquivos e paridade do Estoque |
| `LIARTE.Modules.Assistant.Tests` | 358 aprovados; 3 dependem do modelo ou de uma base real | Leitura de 1363 perguntas escritas, 341 escritas às pressas, 2.000 sorteadas e 199 comandos, recusas, continuações e respostas conferidas por soma independente |
| `LIARTE.Desktop.Tests` | 93 aprovados | Fluxo de aceite com SQLite real, exportação e restauração pela interface, conversa, menus com mouse, teclado, seis combinações de tamanho e tema |
| `LIARTE.Architecture.Tests` | 19 aprovados | Limites entre camadas, ausência de ponto flutuante nos valores, ponto único de acesso à rede |

`dotnet list package --vulnerable --include-transitive` não encontrou vulnerabilidade conhecida. As dependências distribuídas usam licenças MIT, Apache 2.0 e, no caso do ANGLE, BSD.

## Roteiro na janela real do Windows

Executável Release, operado por UI Automation, tela a 100%.

| Passo | Observado |
| --- | --- |
| Abrir o aplicativo | Janela em 1,3 s (cinco aberturas); 4,9 s na primeira após compilar. 173 MB de memória |
| Início → Importações → Registros | Telas corretas; busca "porto china" devolveu 226 registros |
| Redimensionar até 760 × 560 | Menu vira barra de ícones; botões continuam visíveis |
| Atualizar com queda de rede simulada | "A revisão 1 continua disponível para consulta." A consulta seguiu na revisão 1 |
| Fechar e reabrir | Mesma revisão e mesma busca |
| Retomar | Publicou a revisão 2, com outubro. A tela avisou e só trocou os números após o comando |
| Rede | Nenhuma conexão TCP do processo nos dois perfis |
| Perfil de trabalho | Vazio, com o motivo explicado; nenhum dado sintético |

Os números da tela foram conferidos por uma soma independente em Python, direto no arquivo SQLite:

| Indicador | Tela | Soma independente |
| --- | --- | --- |
| Valor CIF | US$ 320.159.576,50 | 32.015.957.650 centavos |
| Peso | 98.429.041 kg | 98.429.041 |
| Registros e origens | 1.499 e 10 | 1.499 e 10 |
| CIF/kg | US$ 3,253 | 3,2527 |
| Valor sem peso | US$ 11,99 mi | 1.198.798.851 centavos |

Este roteiro é da Fase 01, antes da limpeza dos textos. Imagens atuais, geradas nos testes sem monitor: [início](evidencias/inicio.png), [resumo](evidencias/resumo-claro.png), [compras](evidencias/compras-escuro.png), [registros em 960 × 600](evidencias/registros-960.png), [filtro](evidencias/filtro-escuro.png) e [exportar](evidencias/exportar.png).

## Fase 02

**Excel.** Comparado com o arquivo do Python: 8.141 células em 15 abas, sem diferença de valor, formato, cor ou altura. A validação do Open XML SDK não apontou erros. Não foi aberto no Microsoft Excel, ausente nesta máquina.

**PDF.** Linhas, filtros e nomes de portos iguais aos do Python. As páginas foram desenhadas pelo leitor do Windows e o texto pode ser copiado.

### Homologação com o Comex Stat

Autorizada pelo responsável e executada em 26/12/2026, em pastas separadas.

| Carga | Pedidos | Recusados | Registros (geral e municipal) | Tempo |
| --- | --- | --- | --- | --- |
| 1 NCM, nov/2025 a nov/2026 | 8 | 0 | 232 e 2.888 | 6 s |
| 35 NCMs, jan/1997 a nov/2026 | 64 | 0 | 167.772 e 1.278.272 | 3 min 45 s |

Nas duas, o motor Python leu as respostas guardadas e chegou aos mesmos totais, meses e origens nas duas bases. A base completa ocupa 48 MB.

Consulta com essa base, em leitor novo (mediana de 5): 13 ms para 12 meses e 170 ms para toda a base geral; 35 ms e 649 ms na municipal. O executável Release a abriu, verificou a publicação e encerrou normalmente.

**Defeito encontrado com os dados reais.** Ao trocar de base, o seletor da métrica ficava em branco. Corrigido, com teste.

**Executável Release no Windows.** Abriu a janela, carregou a base de demonstração, criou a cópia de segurança e encerrou normalmente, com 191 MB de memória. Rodou em uma área de trabalho separada, sem interação.

**Defeito da Fase 01 encontrado.** Os botões "Aplicar" dos filtros e a escolha da base não respondiam ao mouse, só ao Enter. Corrigido nas duas branches, com teste.

Tempo para exportar 12 meses, incluindo a releitura; uma medição cada:

| Base | Excel | PDF |
| --- | --- | --- |
| 100 mil | 3,4 s, 26.664 registros, 80 MB de memória | 1,6 s, 507 páginas, 130 MB |
| 1 milhão | 15,3 s, 266.664 registros, 120 MB | 11,2 s, 5.064 páginas, 524 MB |

### Conferência com os totais do próprio Comex

Em 26/12/2026, os totais já somados pelo Comex Stat foram comparados com a soma dos registros da base. É um caminho independente: a base guarda registros detalhados e o Comex calculou os totais por conta própria.

| Recorte | Grupos | Diferenças |
| --- | --- | --- |
| Geral, 1997 a 2025, por NCM e ano | 924 | 0 |
| Municipal, 1997 a 2025, por SH4 e ano | 551 | 0 |
| Geral, janeiro a novembro de 2026, por NCM e mês | 385 | 0 |
| Municipal, janeiro a novembro de 2026, por SH4 e mês | 209 | 0 |

Foram comparados FOB, frete, seguro, CIF e peso na base geral, e FOB e peso na municipal. A publicação era a mesma nos dois lados: novembro de 2026.

Cuidado ao repetir: sem detalhe mensal, o Comex aplica os meses do período a todos os anos. De janeiro de 1997 a novembro de 2026, ele soma só de janeiro a novembro de cada ano. Peça anos completos ou use o detalhe mensal.

## Comparação no Resumo (27/12/2026)

`ComparisonTests` sorteia 180 recortes, nas duas bases, e refaz cada número da tela direto dos registros simulados.

A mesma conferência foi feita com uma cópia da base pública do computador do responsável, de 1.446.044 registros. Um programa à parte, em Python, somou as linhas do SQLite em 260 recortes, 252 deles com período anterior. Os 19.897 textos comparados coincidiram: totais, variações, cada mês dos gráficos, participações e preço de cada origem. A cópia foi apagada, e nada dela está no repositório.

A tela foi conferida em cinco larguras, com tema claro e escuro, sem texto cortado. [Imagem](evidencias/comparacao.png).

## Queda do processo durante a atualização

`LIARTE.Tools ensaio-queda` encerrou à força 20 processos em momentos variados de uma atualização de 100 mil registros. Depois de cada queda, conferiu o total e todas as linhas.

- 20 quedas, 0 inconsistências: sempre a revisão anterior inteira ou a nova inteira.
- Em 14 verificações havia etapas prontas, e a tentativa seguinte continuou delas.
- A última atualização terminou normalmente; nenhuma reserva de escrita ficou presa.

O ensaio cobre a queda do processo, não a falta de energia.

## Desempenho

Massa sintética de janeiro de 2023 a setembro de 2026; 90% dos registros na base geral. Tempos em milissegundos.

**Processo novo** (abre o .NET, o SQLite e consulta 12 meses), 10 execuções:

| Registros | Mediana | P95 | Arquivo |
| --- | --- | --- | --- |
| 100 mil | 192 | 246 | 3,9 MB |
| 1 milhão | 497 | 557 | 35,7 MB |

O cache de disco do Windows não foi esvaziado entre as execuções. Portanto, não é uma medição com disco frio.

**Aplicativo aberto, recorte novo** (sem resultado guardado):

| Consulta | 100 mil: mediana / P95 | 1 milhão: mediana / P95 |
| --- | --- | --- |
| 12 meses | 27 / 31 | 166 / 309 |
| Todo o período | 65 / 158 | 609 / 692 |
| 12 meses, 1 NCM e 2 origens | 6 / 10 | 29 / 43 |
| Todo o período, por CIF/kg | 99 / 199 | 945 / 995 |
| Todo o período, com busca | 91 / 114 | 838 / 986 |
| Todo o período, página 500 | 63 / 92 | 612 / 733 |

Foram 15 repetições com 100 mil registros e 10 com 1 milhão; com 10, o P95 é o maior valor. O pico de memória do medidor ficou em 73 MB nos dois volumes. A carga completa levou 2,6 s e 10,2 s, com pico de 132 MB e 378 MB.

**Com a comparação (27/12/2026).** Cada consulta passou a ler também o período anterior. Com 1 milhão de registros e 6 repetições da mesma base, antes e depois: 12 meses foram de 194 para 318 ms, e 12 meses com 1 NCM e 2 origens, de 27 para 47 ms. Todo o período não mudou, porque não há anterior a ler. A memória ficou em 74 MB.

O plano de execução usa a chave primária do manifesto e a dos registros. A primeira versão ordenava tudo em uma árvore temporária para agrupar; a troca está explicada na [decisão 6](adr/README.md).

### Comparação com o Python

Mesmas linhas e mesmos recortes, com a referência `29f9e036` em Python 3.13. Os totais e as contagens foram idênticos em todas as consultas medidas nos dois lados.

| Situação | Python, 100 mil | VNext, 100 mil | Python, 1 milhão | VNext, 1 milhão |
| --- | --- | --- | --- | --- |
| Abrir 12 meses | 4.366 ms | 192 ms | 51.515 ms | 497 ms |
| Abrir todo o período | 17.706 ms | Não medido em processo novo | 195.648 ms | Não medido em processo novo |
| Período aberto, novo recorte de 12 meses | 81 ms | 27 ms | 1.150 ms | 166 ms |
| Período aberto, todo o período | 419 ms | 65 ms | 4.499 ms | 609 ms |
| Período aberto, por CIF/kg | 1.781 ms | 99 ms | 21.140 ms | 945 ms |
| Período aberto, com busca | 1.399 ms | 91 ms | 11.824 ms | 838 ms |

Os valores são medianas. O Python teve três repetições com 100 mil registros e uma só com 1 milhão, esta com outros testes rodando na máquina: trate a coluna de 1 milhão do Python como ordem de grandeza. O pico de memória dele foi de 396 MB e 3.422 MB, incluindo a carga.

"Abrir o período" compara a primeira consulta de cada lado. O Python lê, revalida e converte todas as linhas do período antes de responder; o VNext confere as linhas na publicação ([diferença 2](PARIDADE.md#diferenças-aprovadas)). Parte do ganho vem dessa escolha, não da linguagem. Repetir uma consulta já feita leva poucos milissegundos nos dois.

O tempo de carga não foi comparado: o cliente simulado do Python relê o arquivo de entrada a cada etapa, o que distorceria o resultado.

Medições feitas em outra máquina terão outros valores. Os comandos estão em [CONTRIBUTING.md](CONTRIBUTING.md#medir-desempenho).

## Fase 03: instalador e atualização (26/12/2026)

| Verificação | Onde | Resultado |
| --- | --- | --- |
| Testes automatizados | Computador de desenvolvimento | 300 aprovados, nenhuma falha |
| Instalar, abrir, atualizar e remover | CI, Windows Server 2025, versões sem assinatura | 22 checagens aprovadas |
| Atualizar a versão portátil | Computador de desenvolvimento, perfil de demonstração | Baixou com a janela aberta e instalou na abertura seguinte |
| Falha simulada ao instalar | Computador de desenvolvimento | O aplicativo abre na versão atual, sem ciclo de reinícios |
| Pacotes com vulnerabilidade conhecida | Fontes do NuGet | Nenhum |

O instalador tem 68 MB. A diferença entre duas versões quase iguais ficou em 0,2 MB; versões com mudanças reais terão mais.

No ensaio, a versão em Python é representada por arquivos de teste nas pastas dela, que continuaram intactos.

**Não verificado:** instalação por um usuário sem administrador (a máquina do CI é administradora), Windows 10, antivírus corporativo, atualização vinda do GitHub e convivência com uma instalação real em Python.

### Mais cenários (27/12/2026)

O ensaio completo (instalar, abrir, atualizar, preservar os dados e remover) passou nas quatro combinações: Windows Server 2022, da geração do Windows 10, e Windows Server 2025, da geração do Windows 11, cada um com administrador e com um usuário comum recém-criado.

| Verificação | Resultado |
| --- | --- |
| Microsoft Defender, com definições do dia | Nenhuma ameaça no instalador e nos pacotes |
| Assinatura, com certificado de teste | 14 arquivos com assinatura válida, inclusive os executáveis dentro do pacote |
| Atualização de uma versão sem assinatura para uma assinada | Concluída |

**Não verificado:** Windows 10 de verdade, antivírus corporativo e um certificado reconhecido pelo Windows.

## Fase 04: Estoque (26/12/2026)

| Verificação | Resultado |
| --- | --- |
| Testes automatizados | 387 aprovados, nenhuma falha |
| Paridade com o Python, massa sintética | 86.462 valores, nenhuma diferença |
| Paridade com o Python, base local existente | 1.315.069 valores, nenhuma diferença |
| Base local: ler e validar, analisar 12 meses, histórico de 94 meses, gravar e conferir o Excel | 0,8 s, 0,1 s, 0,1 s e 0,3 s |
| Bases inválidas | 31 casos recusados, com a base anterior preservada |

A base local foi usada só no computador de desenvolvimento. Nenhum dado dela está nesta pasta, nos testes ou nas imagens.

**Não verificado:** valores contra o ERP ou o BI atual, planilha aberta no Microsoft Excel e os diálogos do sistema com uso real.

## Assistente

**Números.** Totais, listas, participações, comparações, médias e meses foram somados no teste direto dos fatos da fonte simulada, sem usar a base nem as consultas do aplicativo. Coincidiram.

**Perguntas novas.** Duas levas, com cerca de 130 perguntas que não serviram de base para as regras, revelaram leituras erradas: "sem a China" trazia a China, "Rio de Janeiro" virava o mês e "quantas importações" devolvia valor. Foram corrigidas e viraram testes.

**Nomes reais.** Com uma cópia da base pública homologada, cada um dos 120 países, 109 unidades da Receita, 1.562 municípios e 35 produtos foi perguntado pelo nome. Isso revelou "qual porto" lido como Porto Rico e "Campinas" somada a outras cidades, também corrigidos. Restam os homônimos e os poucos casos descritos no [ADR 10](adr/0010-assistente-ia.md#limites-conhecidos).

**Simulação.** Foram escritas 583 perguntas do dia a dia, em quatro levas, cada uma feita depois de corrigir a anterior. As leituras foram revistas uma a uma. Entre os erros corrigidos: "quanto custa uma tonelada" devolvia peso, "até junho" pegava 2023, "setembro com setembro do ano passado" comparava um mês com um ano e "por dia" devolvia o total. Hoje, 513 são respondidas e 70 são recusadas com o motivo. Todas estão em `perguntas-simuladas.txt` e rodam a cada teste, com a conta. As perguntas foram escritas por quem fez as regras, então não substituem o uso real.

**Primeiro uso real (27/12/2026).** O responsável instalou a `6.0.0-beta.2`, a primeira carga terminou e ele fez perguntas próprias. Duas saíram erradas: "maior número de importações" foi respondida pelo valor, e "a maior compra de acetona no ano de 2025" virou uma lista de anos. A causa da primeira era "número" ser tratado como palavra sem significado. A revisão dessa lista achou outros casos, como "quantas vezes importamos" e "qual código foi mais importado". Entraram 84 perguntas no teste, que passou a ter 667.

**Perguntas sorteadas (27/12/2026).** Um gerador (`RandomQuestions.cs`) sorteia primeiro o pedido (produto, origem, porto, UF, período, medida) e depois um jeito de dizê-lo, a partir das perguntas do responsável. Assim a resposta certa é conhecida sem passar pela leitura testada. Foram mais de 350 mil perguntas, em rodadas com sorteios novos e frases cada vez mais variadas, e em cerca de 40 mil o número mostrado foi recalculado direto dos registros simulados. Nenhuma conta saiu errada: todos os erros eram de leitura. Os principais:

- "Países Baixos" pedia o menor valor, por causa de "baixos".
- "No mês mais recente" respondia com os últimos 12 meses.
- "Tá, e dos últimos 4 meses?" esquecia o produto e a origem da conversa.
- A correção de digitação trocava palavras certas: "preto" por "preço", "tanto" por "Santos", "certo" por "cento".
- "Em que mês foi a última importação" virava uma lista de meses, e "por NCM de 2023" perdia a lista.
- "E a maior?", depois da menor compra, virava uma lista de países.

A última rodada, de 60 mil perguntas inéditas, não teve leitura errada; 98 com erro de digitação foram recusadas. O teste do dia a dia usa 2.000 perguntas fixas; `LIARTE_SEMENTES` e `LIARTE_PERGUNTAS` rodam outros sorteios. O gerador só conhece os jeitos de falar escritos nele, então uma frase realmente nova ainda pode falhar.

O responsável instalou a `6.0.0-beta.4` no próprio computador, testou e aprovou em 27/12/2026.

**Exclusões, regiões e trimestres (27/12/2026).** O gerador passou a sortear também esses pedidos, com a conta refeita direto dos registros. Os sorteios acharam leituras erradas, todas corrigidas: "menos Taiwan" pedia o menor valor, "sul do Brasil da China" era recusado e "e com a China?", depois de "sem a China", mostrava só a China. Depois das correções, mais de 60 mil perguntas inéditas passaram sem erro. Outras 102 frases livres foram revistas uma a uma e entraram em `perguntas-simuladas.txt`.

**Todos os nomes, de novo.** Com uma cópia da base pública do computador do responsável, cada um dos 196 países, 27 UFs, 109 unidades da Receita e 1.562 municípios foi perguntado pelo nome, e todos foram reconhecidos. Antes disso, "Abreu e Lima" trazia também Nova Lima, "Alto Araguaia" virava o maior registro e "República Centro-Africana" virava a África. `KnownNamesTests` repete a conferência com a lista pública de países e, com `LIARTE_BASE`, com qualquer base.

**Números na base real.** Em 2.100 perguntas sorteadas sobre a mesma cópia, a resposta foi comparada com a soma feita à parte, em Python, direto das linhas do SQLite. Todas coincidiram. A cópia foi apagada, e nada dela está no repositório.

**Comandos.** 179 pedidos foram escritos com o resultado esperado antes de rodar, inclusive frases parecidas que não podem acionar nada. Três foram lidos errado e corrigidos. Todos estão em `comandos-simulados.txt`. Um teste pela janela confere que o tema muda e continua valendo, que cada tela abre e que "abra as importações da China em 2025" mostra o mesmo número da resposta.

**Aprendizado.** Uma palavra ensinada dá o mesmo número que a pergunta escrita por extenso, continua valendo depois de reabrir e deixa de valer ao ser esquecida. Significados que o assistente não entende são recusados. O fluxo foi feito pela tela, com mouse e teclado, em dois tamanhos e nos dois temas.

**Palavras do português (27/12/2026).** Cerca de 26 mil palavras reais foram colocadas em três perguntas cada uma. Em cerca de 350, a leitura mudava, e a lista foi revista: restaram sentidos verdadeiros, como "sem" e "menor", e sequências que não são palavras. Antes disso, "noroeste" virava Nordeste, "parada", Paraná, e "alinhada", Alemanha. Outras 346 frases livres foram revistas e entraram em `perguntas-simuladas.txt`. Oito sorteios novos, de 4.000 perguntas cada, acharam dois erros: "cruze UF com origem" perdia uma das listas, e "precso" virava "preço". Depois da correção, nenhum sorteio falhou. Todos os nomes de uma cópia da base real continuam reconhecidos.

**Tempo.** Com essa base, desde 1997, as respostas levaram de 2 a 441 ms.

[Imagem da tela](evidencias/assistente.png).

## Consultas salvas, tamanho e atalhos

Conferido em 27/12/2026, com dados de demonstração.

- **Consultas salvas.** Salvar, abrir, renomear, substituir e excluir foram feitos pela tela, em dois tamanhos e nos dois temas. O valor total ao reabrir é o mesmo de antes. Com a chegada de um mês novo, a consulta que acompanha a base andou um mês e a fixa ficou.
- **Tamanho.** A 150 %, nenhum botão sai da janela nas sete telas conferidas, e menus e dicas crescem na mesma proporção. Na janela real do Windows 11, em 1920 × 1080, menus e listas abriram no lugar e no tamanho certos a 125 % e a 150 %. As telas também cabem em 910 × 485, o que sobra de um monitor de 1366 × 768 a 150 %.
- **Atalhos.** O teste percorre a própria lista mostrada em F1, então um atalho sem efeito reprova.
- **Cor.** `ComfortTests` mede a diferença entre o destaque e as outras barras na visão comum e em simulações de protanopia, deuteranopia e tritanopia, nos dois temas.

Não conferido: leitor de tela, mais de um monitor com escalas diferentes e o teclado físico na janela real.

**O nome Lia (27/12/2026).** Nenhum dos 1.950 nomes da base pública contém "Lia". Cada pergunta de `perguntas-simuladas.txt` é relida com "Lia," no começo, no fim e depois de "oi", e a leitura precisa ser idêntica à da pergunta sem o nome.

**Listas cruzadas, variações e combinações (27/12/2026).**

- **Leitura.** 20.000 frases sorteadas, em dez sorteios, foram lidas como o esperado. As leituras erradas encontradas no caminho viraram casos em `perguntas-simuladas.txt`.
- **Números.** 4.000 perguntas sorteadas, em dois sorteios, deram o mesmo resultado que uma soma feita à parte, direto dos registros simulados.
- **Base pública.** Em uma cópia local, com 29 anos de dados, o total de 2025, o total sem a acetona da China, a China por ano, a acetona mês a mês e a contagem de origens bateram com consultas SQL feitas fora do aplicativo. A resposta mais demorada levou 1,5 segundo.
- **Tela.** As tabelas cabem em 1440 e 1093 pontos de largura. Em 760, as mais largas rolam para o lado. Na janela real do Windows 11, em 1920 × 1080, as três respostas foram conferidas no tema escuro, com dados de demonstração.

Não conferido: as tabelas com leitor de tela.

**Vários números na mesma tabela (27/12/2026).** O sorteio passou a incluir dois ou três números por pergunta: 20.000 frases lidas como o esperado e 4.000 respostas iguais à soma feita à parte. No caminho, ele mostrou que "preço médio" era lido como média mensal e que uma vírgula era ignorada em "preço, frete"; os dois viraram casos em `perguntas-simuladas.txt`. Na janela real do Windows 11, em 1920 × 1080 e com a interface a 150 %, a tabela de cinco números por porto coube inteira na largura, com dados de demonstração.

**Procura por versões novas (27/12/2026).** Ao atualizar um computador da beta 8 para a beta 9, dois minutos depois da publicação, a primeira abertura não achou a versão nova nem registrou erro; a segunda achou. O mesmo ocorreu na beta 10, e o registro do atualizador mostrou a causa: dois minutos depois da publicação, o GitHub ainda devolvia a lista sem a versão nova; menos de cinco minutos depois, já a trazia. Nas betas anteriores à 10, a procura seguinte só ocorreria um dia depois. Agora ela se repete a cada duas horas e deixa o resultado no registro. O intervalo e o encerramento são testados com um relógio simulado. No aplicativo portátil, a consulta ao GitHub ficou registrada, e uma fonte com conteúdo inválido gerou um aviso no registro sem fechar a janela.

Não conferido: duas horas reais com a janela aberta.

**Escrita de mensagem e erros (27/12/2026).** 341 frases com abreviações, gírias e erros, em `escrita-simulada.txt`, são lidas como a mesma frase por extenso. Outro teste troca, tira, repete ou inverte uma letra dos nomes de produtos e países, em cerca de 2.300 variações: pelo menos 85% são entendidas e nenhuma vira outro produto ou país. Vocabulário conferido também com frases novas, contadas antes de qualquer ajuste. A primeira leva teve 52 certas de 66, 13 não entendidas e uma resposta errada. A última, de 40, teve 36 certas, três não entendidas e uma com a medida errada ("tá saindo quanto" trazia o total, e não o preço). As levas foram escritas por quem fez as regras; falta medir com perguntas de quem usa.

Com uma cópia da base real, `KnownNamesTests` achou nove nomes atropelados pelas abreviações: "CE" virava "você", "MT" virava "muito" e "Borá", um chamado. Foram corrigidos, e todos os nomes voltaram a ser reconhecidos. Rode esse teste sempre que o vocabulário mudar.

**Conversa da Lia (27/12/2026).** Cerca de 100 frases de `conversas-simuladas.txt` são lidas como o esperado, e nenhuma pergunta de `perguntas-simuladas.txt`, nem de 3.000 sorteadas, é tomada por conversa. Um teste percorre todas as respostas, nos três tons, com e sem nome: nenhuma se repete em seguida, cita número da base ou usa palavra dos limites. Os exemplos que a Lia sugere são lidos por ela mesma. Conversa e lembranças foram vistas em 1440 × 900 no tema claro e em 760 × 560 no escuro, sem monitor. Na janela real do Windows 11, em 1920 × 1080, uma conversa de onze mensagens, com dados de demonstração, manteve o assunto da pergunta anterior. No caminho, "RS" era lido como risada, e não como Rio Grande do Sul; virou um caso.

**Telas novas (28/12/2026).** Os números de Início, Resumo e página do produto foram recalculados em Python, com frações exatas, direto de uma cópia da base pública: 112 telas em sete meses diferentes, 448 comparações de texto e nenhuma diferença. Entraram totais, variações, participações, listas de preços, origens, produtos, portos e cada ponto dos gráficos.

Na janela simulada, cada item do Início abre uma tela com o mesmo número, e cada aviso, uma lista com a mesma quantidade. As telas cabem em sete tamanhos, de 760 × 560 a 1440 × 900, sem número cortado. Na janela real do Windows 11, foram vistas em 1440 × 900 e 1366 × 768, com dados de demonstração.

Não conferido: leitor de tela, Windows 10 e computadores mais simples.
