# Trabalho em aberto

Situação em **27/12/2026**. Ao integrar ou encerrar um item, atualize esta página no mesmo pull request.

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

Todo o conteúdo destes está na `main`. Podem ser removidos sem perda, com aprovação do responsável.

| Branch | PR |
| --- | --- |
| `feat/vnext-foundation` | [17](https://github.com/Souzlx/Liarte_Interf/pull/17) |
| `feat/vnext-importacoes` | [18](https://github.com/Souzlx/Liarte_Interf/pull/18) |
| `fix/testes-com-data` | [19](https://github.com/Souzlx/Liarte_Interf/pull/19) |
| `feat/vnext-instalador` | [20](https://github.com/Souzlx/Liarte_Interf/pull/20) |
| `feat/vnext-estoque` | [21](https://github.com/Souzlx/Liarte_Interf/pull/21) |
| `feat/vnext-assistente` | [22](https://github.com/Souzlx/Liarte_Interf/pull/22) |
| `feat/vnext-assistente-comandos` | [23](https://github.com/Souzlx/Liarte_Interf/pull/23) |
| `feat/vnext-assistente-recortes` | [24](https://github.com/Souzlx/Liarte_Interf/pull/24) |
| `docs/organizacao-github` | [25](https://github.com/Souzlx/Liarte_Interf/pull/25) |

## LIARTE 6

O que falta em cada parte está em [Estado atual](../vnext/docs/STATUS.md) e [Próximas fases](../vnext/docs/ROADMAP.md).
