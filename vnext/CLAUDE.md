# LIARTE VNext

Estas instruções valem somente para `vnext/`. O restante do repositório é o LIARTE em Python, em produção: não altere, mova nem remova nada fora desta pasta (exceto `.github/workflows/vnext.yml`).

## Comandos

Execute a partir de `vnext/`. O SDK exigido está em `global.json`.

```powershell
dotnet restore LIARTE.VNext.slnx --locked-mode
dotnet build LIARTE.VNext.slnx --no-restore
dotnet test tests/LIARTE.Modules.Imports.Tests --no-build
dotnet test tests/LIARTE.Modules.Inventory.Tests --no-build
dotnet test tests/LIARTE.Modules.Assistant.Tests --no-build
dotnet test tests/LIARTE.Desktop.Tests --no-build
dotnet test tests/LIARTE.Architecture.Tests --no-build
dotnet run --project src/LIARTE.Desktop -- --profile demo
```

As cinco suítes são independentes e podem rodar ao mesmo tempo depois de um único build.

## Regras de arquitetura

- `Domain` não conhece nada além de `LIARTE.Core`. `Application` define contratos. `Infrastructure` contém SQLite e HTTP. `Imports.UI` e `Desktop/Views` nunca usam SQL nem HTTP. `LIARTE.Architecture.Tests` confere esses limites.
- `Imports.Reports` gera Excel e PDF: recebe leituras prontas, sem SQL, HTTP nem Avalonia. Ponto flutuante só na geometria de `PdfReport.cs`.
- `Modules.Inventory` só conhece uma base completa, entregue por `IInventoryStore`. Módulos não se conhecem, exceto o Assistente, que usa só os contratos de leitura dos outros; o que é comum fica em `Core`, `Documents` ou `Modules.UI`.
- `Desktop/Services/AppHost.cs` é o único lugar que escolhe implementações concretas.
- Consultas da interface leem só a base local. A rede pertence à sincronização.
- Valores são inteiros (centavos, quilos e, no Estoque, milionésimos da unidade). Razões usam `ExactRatio`. `double` só aparece na geometria dos gráficos.
- Falta de cobertura não é zero. Peso zero não gera preço. As bases geral (NCM) e municipal (SH4) nunca são somadas.
- O Assistente nunca ignora uma palavra desconhecida nem escreve um número que não saiu de `ImportOperations`. Toda leitura errada encontrada vira um caso em `QuestionTests` ou em `perguntas-simuladas.txt`; revise a leitura antes de mudar o esperado. Todo nome da base precisa ser reconhecido (`KnownNamesTests`). Uma lição do usuário só troca palavras antes da leitura; nunca guarda números. Comandos saem só da lista de `AssistantCommand` e nunca alteram dados. Uma frase de conversa entra em `conversas-simuladas.txt`, só vale quando a mensagem inteira é conversa e nunca toma o lugar de uma pergunta.
- Abreviações e expressões ficam em `Shorthand`; a comparação pelo som, em `Spelling`; os produtos que existem e não são acompanhados, em `Chemicals`. Cada escrita nova entra em `escrita-simulada.txt`, com a frase por extenso ao lado, e precisa dar a mesma leitura. Um erro de escrita nunca pode virar outro produto ou país (`WritingTests`). Depois de mudar o vocabulário, rode `KnownNamesTests` com `LIARTE_BASE`.
- Palavras comuns ficam em `CommonWords`: só entra como acompanhamento a que nunca muda o pedido. As que mudam entram em `MeaningfulWords`, para serem citadas e nunca ignoradas. As demais palavras do dia a dia ficam em `OrdinaryWords`.
- Termos de importação ficam em `TradeTerms`; o que é cada produto, em `ProductFacts`; e a resposta para assuntos que a base não tem, em `Associations`. São textos prontos: sem alíquota, prazo ou conselho de compra, e todo exemplo entre aspas precisa funcionar. Uma palavra comum nunca vira outro nome nem pede para ser ensinada (`VocabularyTests`).
- Ao mudar um botão, um atalho ou uma tela, atualize a explicação em `UsageHelp.Answers.cs`. Cada dúvida nova entra em `duvidas-simuladas.txt`, com o assunto ao lado, ou `!` quando a frase não é uma dúvida de uso. Uma explicação nunca toma o lugar de um número pedido.
- O modelo local só escolhe o tipo da pergunta, por `IIntentModel`. A frase é montada e conferida por `QuestionReader.Rewrite` e só é respondida depois que o usuário confirma.
- Uma revisão só fica visível depois de completa, conferida e ativada em uma única transação.
- A interface não tem subtítulos nem frases explicativas: só números, ações e avisos que mudam uma decisão. Explicação ocasional vai para a dica.
- Migrações do SQLite são acrescentadas em `Schema.cs`; as existentes não são editadas depois de publicadas.
- Todo tipo em `src/` tem `<summary>`. Mudança visível atualiza `docs/GUIA_DE_USO.md` e `CHANGELOG.md`; mudança de etapa ou de aprovação, `docs/PROCESSOS.md`. PRs e branches abertos ficam em `docs/TRABALHO_EM_ABERTO.md`, na raiz.

## Fontes de verdade

1. As regras do Python no commit `29f9e036f8451b44ef57a05337922d2f82871de7` (`src/liarte_core`, `src/liarte_engine`), guardado na tag `referencia-regras-python`. Ele não está na `main`.
2. `tests/fixtures/paridade/`, gerado por `tools/parity/referencia_python.py` e `exportacao_python.py`, e `tests/fixtures/estoque/`, por `estoque_python.py`. Não edite à mão: se um teste divergir, corrija o C# ou registre a mudança.
3. `docs/PARIDADE.md` lista cada regra e cada diferença intencional. Toda mudança semântica entra ali e aguarda validação do responsável.

## Proibições

- Não acessar o Comex Stat real em testes ou no desenvolvimento: use o perfil `demo`, pois o perfil de trabalho faz uma carga de 64 pedidos. Testes sempre informam um transporte simulado ao `AppHost`. `homologar --comex-real` exige autorização explícita do responsável.
- Não executar `Setup.exe` nem `ensaiar_instalador.ps1` no computador do usuário: eles alteram atalhos e registro. O CI faz esse ensaio.
- Não copiar para `vnext/` nada de `src/liarte_core/data`; `estoque_python.py --base` recusa gravar no repositório.
- Não usar dados da empresa, credenciais ou bases reais em código, fixtures, logs ou documentos. O repositório é público e o histórico não se apaga.
- Não apontar perfis para a instalação ou os dados do LIARTE Python.
- Não apresentar dados sintéticos como reais; fontes simuladas usam o prefixo `sintetica-`.
- Não fazer push, merge, release, exclusão de branch ou alteração da `main` sem autorização explícita.
