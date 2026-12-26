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
| Pausa por HTTP 429 e `Retry-After` | `comex_api.py` `ApiPause` | `ComexApiSource.cs` | `Http_429_*`, `Pausa_longa_*` | Equivalente, só simulado |
| Consulta à API real | `comex_api.py` `ApiClient` | `ComexApiSource.cs` | Respostas simuladas | Pendente de homologação |

## Ainda não migrado

Exportação para Excel, relatório em PDF, resumo por município em planilha, mapeamento de produtos, restauração de cópia pela interface, importação do histórico do Python, Estoque e Crédito.

## Diferenças que aguardam validação

1. **Limite por registro.** O Python aceita até 256 dígitos por métrica. O VNext guarda 64 bits e recusa um registro maior com mensagem explícita. Os totais não têm limite.
2. **Conferência das linhas.** O Python revalida o período ao carregá-lo. O VNext confere ao publicar, auditar, copiar e restaurar. Uma edição manual do arquivo entre esses momentos não é percebida pela consulta.
3. **Formato próprio.** A identificação da revisão e o arquivo SQLite não são compatíveis com os do Python. Uma base não abre na outra.
4. **Descrição das posições SH4.** Quando a fonte usa mais de uma descrição para a mesma posição, o filtro mostra a mais recente. O Python lista todas.
5. **Campos guardados.** Só os campos usados nas regras são gravados; o texto bruto da resposta não é.
6. **Período inicial.** A primeira abertura mostra os últimos 12 meses disponíveis.
7. **Valores resumidos.** Milhões aparecem com duas casas decimais; no Python, com uma. O valor exato fica logo abaixo.
8. **Nomes na tela.** "Referência de 3 meses" e "NCMs com registros" descrevem o cálculo. A URF aparece na tabela sem o código, que continua na dica e no filtro.
9. **Filtros de UF e URF.** Ficam na barra principal, não em "filtros avançados" como no Figma.
10. **Relatório.** O botão "Exportar relatório" do Figma não aparece porque a exportação é da Fase 02.
