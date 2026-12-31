# Paridade com o Python

Referência: commit `29f9e036f8451b44ef57a05337922d2f82871de7`. O histórico local e a sincronização só existem nessa linha de trabalho; a `main` e a versão 5.3.1 ainda não os têm.

O gerador [referencia_python.py](../tools/parity/referencia_python.py) executa o código Python de verdade sobre linhas sintéticas difíceis e grava o resultado. Os testes em C# leem as mesmas linhas e comparam os valores exatos, sem tolerância: 67 consultas e as opções de filtro.

**Status:** *Igual* tem comparação direta com o Python. *Equivalente* implementa a mesma regra, com teste próprio. *Diferente* é uma mudança intencional, listada adiante. *Pendente* ainda não existe.

## Regras de dados

| Funcionalidade | Regra no Python | Implementação C# | Teste | Status |
| --- | --- | --- | --- | --- |
| Conversão exata de valores | `liarte_engine/numeric.py` `published_units` | `Domain/ExactNumbers.cs` | `Metrica_*`, `Registro_acima_de_64_bits_*` | Diferente (1) |
| NCM e SH4 distintos | `comexstat_importacoes.py` `normalize_ncm`, `normalize_heading` | `Domain/ImportCatalog.cs` | `Ncm_e_SH4_nao_se_confundem` | Equivalente |
| Catálogo de 35 NCMs | `liarte_core/catalog.json` | `Domain/ImportCatalog.cs` | `Catalogo_padrao_tem_os_35_NCMs_*` | Igual |
| UF normalizada | `state_abbreviation` | `Domain/SourceLabels.cs` | `Uf_*` | Equivalente |
| Validação e duplicatas da resposta | `validate_api_row`, `api_row_identity` | `Domain/TradeFact.cs`, `Infrastructure/ComexApiSource.cs` | `Duplicata_*`, `Registro_fora_do_contrato_*` | Equivalente |
| Duas bases nunca somadas | `domain.py` `Selection` | `Domain/Selection.cs` | `Base_municipal_*` | Igual |

## Consulta e indicadores

| Funcionalidade | Regra no Python | Implementação C# | Teste | Status |
| --- | --- | --- | --- | --- |
| Filtros por período, NCM, origem, UF, URF e município | `domain.py` `record_predicate` | `SqliteImportReader.cs` `FactFilter` | `Resultado_igual_ao_da_referencia_Python` | Igual |
| Busca sem acentos por termos | `query.py` `_search` | `Core/SearchText.cs` | idem | Igual |
| Ordenação, desempate e valores ausentes ao final | `query.py` `_ordered` | `SqliteImportReader.cs` | idem, `Chave_de_preco_*` | Igual |
| Paginação | `query.py` `_page_result` | `SqliteImportReader.cs` | idem | Igual |
| Totais, meses e origens | `query.py` `_scope` | `Domain/Analysis.cs` | idem | Igual |
| Preço ponderado e valor sem peso | `procurement.py` `Aggregate` | `Domain/Analysis.cs` | idem, `Media_ponderada_*` | Igual |
| Variações e referência de três meses | `procurement.py` `change`, `finish` | `Domain/Analysis.cs` | idem, `Variacao_sem_base_*` | Igual |
| Opções dos filtros | `comex_historical.py` `load` | `SqliteImportReader.cs` `GetOptionsAsync` | `Opcoes_de_filtro_*` | Diferente (4) |
| Período fora da cobertura é recusado | `comex_history.py` `read` | `SqliteImportReader.cs` | `Periodo_fora_da_cobertura_*` | Equivalente |
| Sessão salva e recuperada | `query_session.py` | `Application/QuerySession.cs` | `Sessao_recupera_*` | Equivalente |

## Sincronização e armazenamento

| Funcionalidade | Regra no Python | Implementação C# | Teste | Status |
| --- | --- | --- | --- | --- |
| Etapas retomáveis | `comex_history.py` `write_stage` | `SqliteImportStore.cs` | `Falha_no_meio_*` | Equivalente |
| Publicação atômica | `publish_run` | `SqliteImportStore.cs` | `Transacao_abortada_*`, `Leitores_simultaneos_*` | Equivalente |
| Publicação que muda no meio é descartada | `comex_sync.py` `synchronize` | `ImportSynchronizer.cs` | `Publicacao_que_muda_*` | Equivalente |
| Correção e exclusão retroativas | `comex_sync.py` | `ImportSynchronizer.cs` | `Revisao_retroativa_*` | Equivalente |
| Um escritor por base | `writer_lock` | `SqliteAccess.cs` | `Apenas_um_escritor_por_base` | Equivalente |
| Cópia, conferência e restauração | `comex_history_backup.py` | `SqliteBackupService.cs` | `Copia_*`, `Retencao_*` | Diferente (3) |
| Pausa por HTTP 429 e `Retry-After` | `comex_api.py` `ApiPause` | `ComexApiSource.cs` | `Http_429_*`, `Pausa_longa_*` | Equivalente; a fonte real ainda não pediu pausa |
| Consulta à API real | `comex_api.py` `ApiClient` | `ComexApiSource.cs` | Respostas simuladas; [homologação](EVIDENCIAS.md#homologação-com-o-comex-stat) | Igual |

## Exportação e gráfico

O gerador [exportacao_python.py](../tools/parity/exportacao_python.py) cria a pasta de trabalho e o PDF com o código Python e compara célula a célula, incluindo formato, cor e altura.

| Funcionalidade | Regra no Python | Implementação C# | Teste | Status |
| --- | --- | --- | --- | --- |
| Excel do período completo | `comexstat_importacoes.py` | `Imports.Reports/ImportWorkbook.cs` | `ExportTests`; 8.141 células em 15 abas sem diferença | Igual, salvo (11) |
| Resumo por município e aba de produtos | idem | idem, `catalogo-produtos.json` | idem | Igual |
| PDF comercial | regras de 1.000 kg, aeroportos e agrupamento | `Imports.Reports/PdfReport.cs`, `ReportText.cs` | `ExportTests`, 58 linhas iguais | Igual nos dados; (12) no desenho |
| Excel com os filtros atuais | Não existe | `ImportWorkbook.cs` | `ExportTests` | Diferente (13) |
| Séries do gráfico, referência de 3 meses e cópia | `liarte_desktop/analytics.py` `present`, `copyTrendData` | `ViewModels/Presentation.cs` | `Series_do_grafico_*`, 67 consultas | Igual |
| Restaurar cópia pela interface | Não existe | `SqliteBackupService.cs`, Preferências | `Restaurar_*`, `Base_ilegivel_*` | Diferente (3) |

## Estoque

Referência: `inventory.py`, `inventory_alerts.py`, `inventory_monthly.py`, `inventory_compare.py`, `inventory_performance.py` e `inventory_io.py`, em `src/liarte_core`. A massa sintética e os resultados esperados saem de `tools/parity/estoque_python.py`; `ParityTests` compara 86 mil valores.

| Regra | Situação |
| --- | --- |
| Curva ABC por capital positivo; quem cruza 80% ou 95% fica na classe anterior | Igual |
| Cobertura: saldo da filial × dias observados ÷ venda líquida. Indisponível com filtro de armazém, sem venda ou com saldo negativo | Igual |
| Dias antes da primeira venda da base não contam como venda zero | Igual |
| Média e desvio só com meses completos; desvio com três ou mais | Igual |
| Fechamentos com lacunas visíveis; variação só sobre o mês imediatamente anterior, completo e positivo | Igual |
| Giro mensal: mediana dos valores informados pela fonte no último fechamento | Igual |
| Parado, cobertura baixa e sem venda registrada: limites estritos e a mesma ordem | Igual |
| Comparação de dois meses: posições nos dois, só no primeiro e só no segundo; indisponível com mês ausente ou parcial | Igual |
| Desempenho: duas janelas seguidas de 1, 3 ou 6 meses, sem o mês final incompleto e sem pular lacunas | Igual |
| Cobertura do produto: exige as mesmas filiais com saldo e venda e nenhum saldo negativo | Igual |
| Validação da base: cadastro, repetições, datas futuras, limites e textos | Igual, com as diferenças 16 e 17 |

## Ainda não migrado

- **Power BI.** O fluxo atual continua no Python. Mantê-lo, trocá-lo ou encerrá-lo depende de decisão do responsável.
- Estoque: leitura direta de `.pbix`.
- Importação do histórico do Python e Crédito.

O Assistente não existe no Python. Ele usa as mesmas regras de Importações, inclusive o corte de 1.000 kg ao comparar preços.

## Diferenças aprovadas

O responsável aprovou as diferenças 1 a 14 em 26/12/2026, as 15 a 34 em 27/12/2026, as 35 a 45 em 28/12/2026 e as 46 a 54 em 30/12/2026.

1. **Limite por registro.** O Python aceita até 256 dígitos por métrica. O VNext guarda 64 bits e recusa um registro maior com mensagem explícita. Os totais não têm limite.
2. **Conferência das linhas.** O Python revalida o período ao carregá-lo. O VNext confere ao publicar, auditar, copiar e restaurar. Uma edição manual do arquivo entre esses momentos não é percebida pela consulta.
3. **Formato próprio.** A identificação da revisão e o arquivo SQLite não são compatíveis com os do Python. Uma base não abre na outra.
4. **Descrição das posições SH4.** Quando a fonte usa mais de uma descrição para a mesma posição, o filtro mostra a mais recente. O Python lista todas.
5. **Campos guardados.** Só os campos usados nas regras são gravados; o texto bruto da resposta não é.
6. **Período inicial.** A primeira abertura mostra os últimos 12 meses disponíveis.
7. **Valores resumidos.** Milhões aparecem com duas casas decimais; no Python, com uma. O valor exato fica logo abaixo.
8. **Nomes na tela.** Rótulos curtos, sem frases de apoio. A cobertura da série e a origem dos dados ficam na dica. A URF aparece na tabela sem o código, que continua na dica e no filtro.
9. **Filtros de UF e URF.** Ficam na barra principal, não em "filtros avançados" como no Figma.
10. **Um só menu Exportar.** Reúne os dois arquivos Excel e o PDF, no lugar do botão "Exportar relatório" do Figma.
11. **Largura das colunas de mês.** É fixa no VNext; no Python, varia com o conteúdo. Um valor com mais de 15 dígitos, que o Excel arredondaria, é recusado com mensagem.
12. **Rodapé do PDF.** Informa revisão, publicação e todos os filtros, por extenso.
13. **Excel com filtros.** Traz só a base em uso e uma aba "Critérios".
14. **Registro da exportação.** Cada arquivo deixa um JSON com revisão, critérios e SHA-256 na pasta do perfil. Não contém registros.
15. **Nova carga integral sem publicação nova.** O Python a repete a cada 24 horas; o VNext, a cada 7 dias. Cada carga lê mais de 500 MB da fonte pública. Uma publicação nova continua disparando a carga na hora, e "Baixar tudo de novo" a força. O que muda é o prazo para notar uma correção que a fonte faça sem alterar a data de publicação.
16. **Limite por registro do Estoque.** O VNext guarda 64 bits por quantidade ou custo e recusa a base com mensagem acima disso; o Python aceita até 10²³. Os totais não têm limite.
17. **Meses do Estoque.** Fechamentos e vendas anteriores a 1997 são recusados.
18. **Filtros do Estoque.** Aceitam mais de um valor por lista, e há filtro de saldo zerado e negativo juntos. Com um valor, o resultado é o do Python.
19. **Busca do Estoque.** Só filtra a tabela de posições. No Python, ela refaz os totais e a curva ABC.
20. **Indicadores do Estoque.** São frações exatas; no Python, ponto flutuante. A diferença fica abaixo de um bilionésimo.
21. **Textos do Estoque.** Coberturas e variações acima de 999 aparecem como "> 999"; o Excel traz o número. As evidências, hipóteses e limitações em texto do Python não foram trazidas, conforme a diretriz de interface limpa.
22. **Excel do Estoque.** Tem oito abas: Resumo, Posições, Fechamentos, Vendas, Produtos, Comparação a custo, Comparação em quantidade e Alertas.
23. **Meses das janelas e da comparação.** Podem ser anteriores ao período do filtro. No Python, ficam limitados a ele, e a janela de seis meses não cabe em doze.
24. **Análise mensal.** Os rankings de um mês do Python estão em Produtos (janela de um mês), Comparar, Posições e Alertas, sem tela própria.
25. **Bases anteriores.** São dez, como no Python, em formato próprio. Uma base atual ilegível é guardada antes da troca; o Python a descarta.
26. **Regiões do Assistente.** Não existem no Python. Os continentes seguem a divisão das tabelas oficiais, em que o Oriente Médio fica fora da Ásia; a resposta escreve "Ásia sem Oriente Médio". A Turquia conta como Europa, com aviso. Rússia e Chipre contam como Europa, México como América do Norte, e o Mercosul reúne Argentina, Bolívia, Paraguai e Uruguai. Um país que a tabela não conheça aparece em um aviso, não é encaixado por aproximação.
27. **Comparação no Resumo.** Não existe no Python. O período anterior são os mesmos meses, um ano antes; acima de 12 meses, recua quantos anos forem precisos para não repetir nenhum mês. Usa os mesmos filtros e só aparece quando a base cobre todos os meses. Se o valor anterior é zero, não há percentual. "Origens que somam 80 %" conta as maiores até alcançar 80 % do valor. O preço por origem segue o CIF/kg do Resumo e não aplica o corte de 1.000 kg de Compras
28. **Variações, tabelas e combinações da Lia.** Não existem no Python. Cada mês, trimestre, semestre ou ano se compara com o anterior; períodos incompletos ficam de fora, com aviso, e o primeiro da base não tem comparação. Um mês sem importações conta como zero, e a alta a partir dele não tem percentual. Nas tabelas de preço, "Média" é o valor total dividido pelo peso total, não a média das células. Uma combinação excluída é descontada registro por registro.
29. **Volume mínimo no preço por origem do Resumo.** A lista curta traz as seis maiores origens com pelo menos 1.000 kg no período, o mesmo corte de Compras. Se nenhuma chega a isso, mostra as maiores. **Ver todas** continua com todas as origens, e o preço do ano anterior aparece mesmo quando veio de pouco volume. Muda a última frase da diferença 27.
30. **Participação que mudou.** "A participação da China aumentou?" compara com os mesmos meses do ano anterior e mostra a diferença em pontos percentuais. O LIARTE 5 não tem essa conta.
31. **Quem entrou e quem saiu.** Uma origem ou um produto entrou quando tem registro no período e nenhum no de referência; saiu, no caso contrário. Sem período dito, são os últimos 12 meses contra os 12 anteriores.
32. **Melhor para comprar.** "O melhor mês, país ou trimestre para comprar" é o de menor preço CIF por quilo. Antes, era o de maior valor importado.
33. **"Em relação a 2024", sem outro período.** Compara o ano em andamento com os mesmos meses de 2024.
34. **Preço sem frete.** A Lia só responde com o FOB se a pergunta tirar o frete e o seguro. Tirar só o frete daria FOB mais seguro, que não é publicado como preço.
35. **Palavras comuns.** A Lia deixa de lado palavras do português que só acompanham a frase, como "em específico" e "por gentileza". As que mudam o pedido, como "nenhum" e "metade", nunca são deixadas de lado: sem saber tratá-las, ela avisa.
36. **Previsões.** "O preço vai subir?" e "quanto vamos importar?" são recusadas, porque a base só tem o que já foi importado. Antes, a Lia comparava períodos passados.
37. **Quando comprar.** "Quando devo comprar acetona?" responde com o mês de menor preço médio, como "o melhor mês para comprar". Antes, trazia a última importação ou o mês de maior valor.
38. **Palavra que não muda as importações.** Em "acetona azul", a Lia avisa que não sabe responder com "azul" e oferece a pergunta sem essa palavra. Só responde depois do clique.
39. **"Só vem da China".** "Quais produtos só vêm da China?" é recusada, porque a Lia não separa o que tem uma única origem. Ela sugere a participação de cada país.
40. **Preços que subiram e caíram.** O Início compara o CIF por kg do mês com o do mês anterior. Só entram produtos com pelo menos 50.000 kg em cada um dos dois meses e no máximo 1 % do valor sem peso publicado em cada um. O preço é o mesmo das outras telas. O LIARTE 5 não tem essa lista.
41. **Um mês contra o anterior.** Um mês escolhido no gráfico se compara com o mês anterior ("no mês"); um período, com os mesmos meses do ano anterior ("no ano"). Sem cobertura, a comparação não aparece.
42. **Participação.** É o valor do recorte dividido pelo de todas as importações acompanhadas no mesmo período e na mesma base. Sem filtro, é 100 %. A lista de origens mostra todas mesmo com uma delas filtrada.
43. **Origem mais barata.** Na página do produto, é a de menor CIF por kg entre as que têm pelo menos 1.000 kg, 1 % do peso do período e no máximo 1 % do valor sem peso.
44. **Nomes dos portos.** "0817800 - PORTO DE SANTOS" aparece como "Porto de Santos". O nome publicado continua na dica e nos arquivos exportados. Muda a diferença 8.
45. **Início sem filtros.** Os avisos e o valor do Estoque consideram a base inteira, com os limites escolhidos em Alertas, mesmo que a tela de Estoque esteja filtrada.
46. **Mudou a origem.** Nas listas de preços do Início, o aviso aparece quando a parte de um país no peso do produto mudou pelo menos 25 pontos percentuais de um mês para o outro e essa mudança puxa o preço para o mesmo lado: ganhou peso um país mais caro que a média do mês anterior, ou perdeu peso um mais barato, em uma alta; o contrário, em uma queda. A dica mostra o país e as duas partes. Nos 60 meses até novembro de 2026, apareceu em 170 das 360 linhas.
47. **Pedidos gerais à Lia.** "Me dá um resumo" e "como estamos?" respondem com o valor importado no ano; "novidades", com o que mudou em 12 meses; "como está o mercado?", com a variação no ano. A resposta mostra o período usado.
48. **Leituras novas da Lia.** "Jan 25" é janeiro de 2025, porque a base não separa dias. "Nos últimos anos" mostra ano a ano; antes, os últimos 12 meses. "Quanto estão cobrando na acetona" pede o preço; antes, o valor.

49. **Ano com dois algarismos.** "Acetona em 24" é 2024, e "MEK 23 24 25" soma os três anos. Antes, a Lia dizia que não reconhecia "24".
50. **Há quanto tempo não vem.** "Faz tempo que não vem MEK" responde com o último mês em que veio.
51. **Somar e escolher.** "Acetona mais MEK" soma os dois produtos. "É melhor comprar da Bélgica ou dos Estados Unidos?" compara o preço por kg.
52. **O que a base não separa.** Um valor mínimo ou máximo e o valor médio por importação são recusados com o motivo: a Lia não filtra por valor, e a base soma cada mês, sem mostrar cada compra.
53. **Conversa reconhecida pelo modelo.** Quando nenhuma regra conhece a frase e ela não fala de importações, o modelo local indica o tipo de conversa, com pelo menos 80 % de certeza (50 % quando pode haver risco à vida). A resposta é um texto pronto e nunca traz número.
54. **Painel ao lado da Lia.** O painel usa o mesmo recorte e a mesma revisão da resposta. Quando a pergunta é de um mês só, os gráficos mostram os 12 meses que terminam nele, ou os que a base tiver, e a lista continua sendo só do mês. A lista é de origens; se a resposta já as mostra ou se há uma só, passa a produtos, estados ou portos, nesta ordem. As partes são do valor, ou do número perguntado quando ele é peso, FOB, frete ou seguro.

## Diferenças que aguardam validação

Nenhuma no momento. A próxima recebe o número 55.
