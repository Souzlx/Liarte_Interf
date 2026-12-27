# Arquitetura

O LIARTE VNext é um aplicativo Windows que consulta uma base local. A internet é usada apenas para atualizar essa base, em segundo plano; consultar nunca depende dela.

## Projetos

| Projeto | Responsabilidade | Pode usar |
| --- | --- | --- |
| `LIARTE.Core` | Perfil, cadastro de módulos, meses, números exatos, busca sem acentos, gravação atômica | Só o .NET |
| `LIARTE.Modules.Imports` | Regras, contratos, sincronização e SQLite de Importações | `Core`, Microsoft.Data.Sqlite |
| `LIARTE.Modules.Inventory` | Regras, leitura da base e Excel de Estoque | `Core` e `Documents` |
| `LIARTE.Modules.Assistant` | Leitura da pergunta e respostas exatas | `Core` e os contratos de leitura de `Modules.Imports` |
| `LIARTE.Modules.Assistant.UI` | Tela da conversa | `Modules.UI` e o módulo |
| `LIARTE.Documents` | Gravador de Excel e publicação segura de arquivos | `Core` |
| `LIARTE.Design` | Cores, estilos, marca, painéis e gráfico | Avalonia |
| `LIARTE.Modules.UI` | Filtros, período e andamento de exportação, comuns aos módulos | `Core` e `Design` |
| `LIARTE.Modules.Inventory.UI` | Telas e ViewModels de Estoque | `Modules.UI` e o módulo |
| `LIARTE.Modules.Imports.UI` | Telas e ViewModels de Importações | `Modules.UI` e o módulo |
| `LIARTE.Modules.Imports.Reports` | Arquivos Excel e PDF | O módulo, `Documents` e SkiaSharp |
| `LIARTE.Desktop` | Janela, Home, Preferências e composição | Todos |
| `LIARTE.Tools` | Massa de volume, medições e homologação | Módulos e `Reports` |

Dentro do módulo há três camadas: `Domain` (regras puras), `Application` (contratos e coordenação) e `Infrastructure` (SQLite, HTTP e fonte simulada). Os testes de arquitetura reprovam dependências no sentido errado.

Um módulo novo entra com o par `Modules.X` e `Modules.X.UI` e seu registro no `AppHost`. Um módulo nunca conhece o outro. A exceção é o Assistente, que existe para consultar os demais e só usa os contratos de leitura; nenhum módulo o conhece.

## Da fonte à tela

```mermaid
flowchart LR
    F[IComexSource] --> S[ImportSynchronizer]
    S --> E[Etapas por base e ano]
    E --> V[Conferência integral]
    V --> A[Troca da revisão ativa]
    A --> B[(SQLite)]
    B --> R[SqliteImportReader]
    R --> U[ViewModels e telas]
```

1. O sincronizador lê a publicação das duas bases e planeja uma etapa por base e ano civil.
2. Cada etapa aceita é gravada de forma imutável e invisível às consultas. Se algo falhar, a próxima tentativa continua dali.
3. Ao final, a publicação é lida de novo. Se mudou, a execução é descartada.
4. Todas as linhas gravadas são relidas e conferidas por SHA-256.
5. Uma única transação cria a revisão e a torna ativa. Antes dela, as consultas veem a revisão anterior; depois, a nova. Não existe estado intermediário.

A revisão anterior continua no arquivo até a próxima publicação.

## Consultas

Cada consulta abre uma conexão, fixa uma revisão dentro de uma transação de leitura e devolve indicadores, meses, origens e registros juntos. Por isso os números da tela sempre combinam, mesmo se uma atualização terminar no meio.

O filtro usa parâmetros; nenhum texto do usuário entra no SQL. O cancelamento chama `sqlite3_interrupt`, porque o provedor ADO.NET ignora `Cancel`. As últimas oito análises ficam em memória, identificadas pela revisão e pelo recorte.

## Estoque

O módulo trabalha sobre uma base completa em memória, recebida por `IInventoryStore`. Hoje ela vem de um arquivo `.liarte`; trocar por BI, ERP ou SQL significa implementar essa interface, sem mudar regras nem telas.

Um arquivo aberto é lido uma vez, validado por inteiro e só então copiado para o perfil. Qualquer registro inválido recusa a base e mantém a anterior. O original nunca é alterado. O perfil de trabalho recusa bases sintéticas, e o de demonstração, as reais.

Antes de trocar a base, a atual vai para `estoque-anteriores`; se isso falhar, a troca não acontece. São mantidas dez, conferidas por SHA-256 ao voltar.

A análise é uma função pura: mesma base e mesmo recorte, mesmo resultado. A tela, os alertas e o Excel usam o mesmo objeto. A busca da tabela só esconde linhas; não muda totais nem classes.

## Assistente

Na interface ela se chama **Lia**; no código e nos documentos técnicos, o módulo é o Assistente. O nome fica em `SpokenName`, que o retira da frase antes da leitura.

`QuestionReader` transforma a frase em um `ImportQuestion`; `ImportOperations` o executa em uma única revisão e devolve um `Answer` com os números já formatados. Os nomes de países, UFs, portos e municípios vêm da própria base.

A leitura marca cada palavra que usou. Se sobrar uma que não seja neutra, a resposta é "Não reconheci". Uma continuação, como "e da Índia?", herda da pergunta anterior só o que não foi dito.

`Lessons` guarda o que o usuário ensinou e troca palavras antes da leitura. `ILessonStore` fica no módulo, e o arquivo, no `Desktop`.

## Exatidão

- Dinheiro é guardado em centavos e peso em quilos, como inteiros de 64 bits por registro. Um registro acima disso é recusado, nunca truncado.
- Totais usam inteiros sem limite. Preços por kg são frações exatas, arredondadas apenas ao virar texto.
- A ordenação por preço usa uma chave binária de 24 bytes que preserva a ordem das frações.
- No Estoque, quantidades são milionésimos da unidade e custos são centavos de real. Unidades diferentes nunca são somadas.
- Frete e seguro são nulos na base municipal, porque a fonte não os publica.

## Concorrência e falhas

| Situação | Resultado |
| --- | --- |
| Duas instâncias tentam atualizar | A segunda é recusada; a reserva é um arquivo aberto com exclusividade, que o Windows libera se o processo cair |
| Consulta durante a publicação | Lê a revisão que estava ativa ao começar (modo WAL) |
| Queda de rede, HTTP 429 ou cancelamento | Etapas aceitas permanecem e a revisão ativa não muda |
| Etapa gravada foi danificada | A execução é descartada e a próxima refaz a extração |
| Revisão ativa foi danificada | A conferência integral a substitui pela cópia recém-obtida |

Depois de cada atualização, uma cópia do banco é criada pela API de backup do SQLite e conferida linha a linha. São mantidas cinco.

Restaurar confere a cópia por inteiro, reserva a gravação, retira o diário (`-wal`) da base atual e troca o arquivo. A base substituída vai para `copias/substituidas` e nunca é excluída. Se houver consulta ou atualização em andamento, a troca é recusada e nada muda.

## Exportação

A tela pede um arquivo com a revisão e os filtros que está mostrando. O exportador lê tudo em uma única transação, grava em um arquivo temporário na pasta de destino, relê e confere, e só então substitui o destino. Cancelar ou falhar mantém o arquivo anterior.

## Instalação e atualização

O instalador coloca o aplicativo em `%LOCALAPPDATA%\LiarteApp`, sem administrador. A remoção apaga essa pasta inteira; por isso os dados ficam fora dela.

Ao abrir, e depois a cada duas horas, o aplicativo procura uma versão nova nas publicações do GitHub. Versões de teste só recebem versões de teste ou estáveis; a estável só recebe estáveis. O pacote é baixado em segundo plano, conferido e instalado por comando ou na abertura seguinte. A troca espera o encerramento normal, com a base já fechada.

Cada perfil aceita uma única janela. Abrir de novo traz a existente para a frente, e assim uma atualização nunca interrompe uma janela em uso.

## Perfis

Cada perfil tem pasta própria em `%LOCALAPPDATA%\LIARTE-VNext`. O tipo do perfil fica gravado nela, para que uma pasta de demonstração não seja aberta como trabalho. Pastas do LIARTE Python são recusadas.

Os logs ficam em `logs/`, guardam sete dias e não registram valores nem filtros.
