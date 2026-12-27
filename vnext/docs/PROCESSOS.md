# Processos

Como o LIARTE 6 é mantido, o que garante cada etapa e o que nunca pode ser apagado. Os comandos estão em [Como contribuir](CONTRIBUTING.md).

## Da ideia à versão publicada

```mermaid
flowchart TD
    A[Pedido] --> B[Branch própria]
    B --> C[Código, testes e documentos]
    C --> D[Homologação local]
    D --> E[Pull request e CI]
    E -->|Aprovação do responsável| F[main]
    F -->|Aprovação do responsável| G[Prévia no GitHub]
    G --> H[Teste de atualização]
```

| Etapa | O que precisa acontecer | Onde fica registrado |
| --- | --- | --- |
| Pedido | Entender o que muda para quem usa | Pull request |
| Desenvolvimento | Branch curta a partir da `main`; commits pequenos, em português, com o motivo | Histórico do Git |
| Regra nova ou diferente | Registrar a diferença em relação ao LIARTE 5 e aguardar aprovação | [Paridade](PARIDADE.md) |
| Escolha técnica | Registrar o motivo e o que faria mudar de ideia | [Decisões](adr/README.md) |
| Homologação | Formatação, organização do repositório, cinco suítes de teste e abertura do pacote portátil | [Evidências](EVIDENCIAS.md) |
| CI | Testes no Windows e ensaio do instalador em quatro combinações | Página do pull request |
| Integração | Só com aprovação, por merge, sem reescrever a história | `main` |
| Publicação | Só com aprovação; toda versão com sufixo sai como prévia | [Histórico de versões](../CHANGELOG.md) |
| Depois de publicar | Instalar a versão anterior e esperar a nova chegar pelo GitHub | Workflow **LIARTE VNext**, disparo manual |

## Quem decide

O responsável pelo projeto aprova: integração na `main`, publicação, exclusão de branches, regra de negócio diferente do LIARTE 5, uso de dados internos, consulta de homologação ao Comex Stat, compras e licenças. O restante é decidido no trabalho e fica explicado no pull request.

## Dados de Importações

1. O aplicativo compara a publicação do Comex Stat com a que já tem.
2. Se mudou, ou se a última carga completa tem mais de sete dias, baixa as duas bases em etapas de um ano. Uma etapa aceita não é baixada de novo após uma falha.
3. Confere todas as linhas e só então troca a base, de uma vez.
4. Cria uma cópia de segurança e a confere.

Se a fonte pedir pausa, o aplicativo espera o prazo inteiro. Detalhes em [Arquitetura](ARCHITECTURE.md#da-fonte-à-tela).

**Produtos acompanhados:** os 35 NCMs estão em `src/LIARTE.Modules.Imports/Domain/catalogo-ncm.json`. Mudar a lista cria uma base nova e exige carga completa.

## Dados de Estoque

Hoje vêm de uma base `.liarte` do LIARTE 5, usada para teste. O ponto de partida definitivo é o BI da empresa, com ERP ou SQL como alternativas a confirmar. A troca acontece em `IInventoryStore`, sem mudar regras nem telas.

## Assistente

**Regra de exatidão:** a resposta corresponde exatamente ao que foi pedido, ou o Assistente diz o que não entendeu. Ele nunca ignora uma palavra desconhecida nem escreve um número que não saiu da consulta.

Quando uma pergunta é lida errado:

1. Registre a pergunta com a resposta certa em `QuestionTests` ou em `perguntas-simuladas.txt`.
2. Corrija a leitura, não o esperado.
3. Rode as perguntas sorteadas com sementes novas, para ver se nada mais mudou.

Quando os dados trouxerem país, porto ou município novo, siga [Nomes da base](CONTRIBUTING.md#nomes-da-base). O que cada pessoa ensina fica só no computador dela.

## Segurança dos dados

O repositório é público e o histórico não se apaga. Por isso:

- Nada da empresa entra em código, testes, imagens ou documentos. As imagens usam a demonstração, marcada com DEMO.
- Conferências com a base real usam uma cópia fora do repositório. Só contagens e conclusões são registradas.
- Certificado, senhas e chaves nunca vão para o repositório nem para o CI.
- O aplicativo só lê as fontes externas.

## O que nunca apagar

| Item | Motivo |
| --- | --- |
| Tag `referencia-regras-python` e branch `feat/imports-clean-dashboard` | Contêm o commit `29f9e036`, a referência das regras do LIARTE 6. Ele não está na `main` |
| Tags e arquivos de [Releases](https://github.com/Souzlx/Liarte_Interf/releases) | A atualização automática e quem precisa voltar de versão dependem deles |
| `tests/fixtures/` | Resultados do código em Python usados para conferir o C# |
| Pull requests 10 a 16 e seus branches | Trabalho do LIARTE 5 ainda não integrado. Veja [Trabalho em aberto](../../docs/TRABALHO_EM_ABERTO.md) |

Um branch já integrado na `main` pode ser removido sem perda, com aprovação do responsável.
