# Trabalho em aberto

Situação em **30/12/2026**. Ao integrar ou encerrar um item, atualize esta página no mesmo pull request.

## Pull requests encerrados do LIARTE 5

Os PRs 10 a 16 foram encerrados sem integrar em 27/12/2026, por decisão do responsável: o desenvolvimento segue no LIARTE 6. Não há pull request do LIARTE 5 aberto.

Cada um parte do anterior, e o branch do 16 contém os outros seis. Juntos, têm 23 commits que não estão na `main` nem na versão 5.3.1. Os branches foram mantidos, e os PRs podem ser reabertos.

| PR | O que traz | No LIARTE 6 |
| --- | --- | --- |
| [10](https://github.com/Souzlx/Liarte_Interf/pull/10) | Indicadores de produtos por critérios numéricos, sem frases prontas; entrada única para PBIX e `.liarte` | Em parte: há desempenho por produto e alertas |
| [11](https://github.com/Souzlx/Liarte_Interf/pull/11) | Ferramenta que confere o estoque importado contra o PBIX | Não existe. Será útil quando a fonte de Estoque for definida |
| [12](https://github.com/Souzlx/Liarte_Interf/pull/12) | Consulta ao Comex Stat retomada depois de uma pausa | Existe |
| [13](https://github.com/Souzlx/Liarte_Interf/pull/13) | Histórico local do Comex Stat, atualizado em segundo plano | Existe |
| [14](https://github.com/Souzlx/Liarte_Interf/pull/14) | Novo visual | Existe, com desenho próprio |
| [15](https://github.com/Souzlx/Liarte_Interf/pull/15) | Consultas mais rápidas, retomada da última consulta e cópias de segurança | Existe em Importações; Estoque não retoma os filtros |
| [16](https://github.com/Souzlx/Liarte_Interf/pull/16) | Importações com menos texto e atualização discreta | Existe |

**Não apague o branch do PR 16,** `feat/imports-clean-dashboard`. A ponta dele, `29f9e036`, é a referência das regras do LIARTE 6. A tag `referencia-regras-python` guarda o mesmo commit.

**Para retomar:** a conferência com o PBIX, do PR 11, quando a fonte de Estoque for definida.

## Branches já integrados

Os branches dos PRs 17 a 29 foram removidos do GitHub em 27/12/2026, com aprovação do responsável, depois de confirmado que todo o conteúdo está na `main`. O botão **Restore branch**, na página de cada PR, recupera o branch.

`feat/vnext-lia-cruzamentos` foi integrado na versão 6.0.0-beta.9, `feat/vnext-verificar-versoes`, na 6.0.0-beta.10, `feat/vnext-ajustes`, na 6.0.0-beta.11, `feat/vnext-lia-conversa`, na 6.0.0-beta.12, `feat/vnext-lia-modelo`, na 6.0.0-beta.13, `feat/vnext-lia-ajuda`, na 6.0.0-beta.14, `feat/vnext-telas-novas`, na 6.0.0-beta.15, e `feat/vnext-aviso-origem`, na 6.0.0-beta.16. Os oito podem ser removidos, com aprovação do responsável.

## LIARTE 6

O branch `feat/vnext-lia-frases` amplia o que a Lia entende e está só no computador do responsável, sem publicação. Traz as diferenças 49 a 53, já aprovadas, e sai na 6.0.0-beta.17.

Um painel ao lado da conversa da Lia fica para a 6.0.0-beta.18. Ele acompanha a última resposta, só com importações: valor mês a mês, CIF/kg, origens e período. Sem conversa, sugere perguntas. Há um rascunho em imagem, ainda sem código. Estoque e análise de crédito entram nele quando esses módulos existirem.

Todas as diferenças em relação ao LIARTE 5, até a 53, foram aprovadas pelo responsável. Veja [Paridade](../vnext/docs/PARIDADE.md#diferenças-aprovadas).

O que falta em cada parte está em [Estado atual](../vnext/docs/STATUS.md) e [Próximas fases](../vnext/docs/ROADMAP.md).
