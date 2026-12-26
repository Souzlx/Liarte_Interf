# Auditoria inicial

Registro de 26/12/2026, antes de qualquer alteração.

## Repositório

- Base do trabalho: `2aa6ba9a2092f9e2e0491803a58e8720d7682b23`, ponta da `main`.
- Versão publicada: 5.3.1, tag `v5.3.1` em `73339f6`.
- Não havia branch `vnext` remota nem prova de conceito em C#.
- PRs 1 a 9 integrados. PRs 10 a 16 abertos e empilhados (16 → 15 → … → 10 → `main`); 14 a 16 são rascunhos.
- A referência de regras é a ponta de `feat/imports-clean-dashboard`, `29f9e036`. O histórico local, a sincronização e as cópias existem apenas nessa pilha.

Consequência: enquanto os PRs 10 a 16 não forem integrados ou encerrados, a regra de referência pode mudar. O gerador de paridade detecta a mudança ao ser executado de novo.

## Ambiente

| Item | Encontrado |
| --- | --- |
| Sistema | Windows 11 Pro, compilação 26300, x64 |
| Processador e memória | Ryzen 7 5700X, 32 GB |
| .NET SDK | 10.0.405 |
| LIARTE instalado | Nenhum encontrado |

## Dependências diretas

| Pacote | Versão | Uso |
| --- | --- | --- |
| Avalonia | 12.2.2 | Interface |
| CommunityToolkit.Mvvm | 8.4.2 | ViewModels |
| Microsoft.Data.Sqlite | 10.0.16 | Banco local |
| Microsoft.Extensions.* | 10.0.16 | Composição e logs |
| xunit.v3 | 3.2.2 | Testes |

As versões exatas, incluindo as transitivas, estão nos arquivos `packages.lock.json`.

## Fixture pública reaproveitada

`tests/fixtures/comex_2026-09.json`, já existente no repositório: 18 linhas, CIF de US$ 2.340.152,00, 1.420.804 kg e 6 países. O teste `Fixture_publica_do_legado_reproduz_os_totais_conhecidos` confere esses totais.
