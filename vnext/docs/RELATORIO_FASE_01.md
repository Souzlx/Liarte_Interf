# Relatório da Fase 01 para revisão independente

Escrito para quem vai revisar sem ter acompanhado o trabalho. Data: 26/12/2026.

## O que revisar

- Branch: `feat/vnext-foundation`
- Base: `2aa6ba9a2092f9e2e0491803a58e8720d7682b23`, ponta da `main`
- Referência das regras: `29f9e036f8451b44ef57a05337922d2f82871de7`
- Fora de `vnext/`, a única mudança é o arquivo novo `.github/workflows/vnext.yml`

```powershell
git diff --stat 2aa6ba9 feat/vnext-foundation
```

Não houve merge, tag, release nem alteração da `main` ou do código Python. A branch foi enviada ao GitHub somente após autorização do responsável.

## O que foi entregue

1. Solução .NET 10 com nove projetos: núcleo, módulo de Importações, telas, desenho, aplicativo, ferramentas e três suítes de teste.
2. Fatia completa de Importações com dados simulados: consulta, filtros, indicadores, gráfico, registros, atualização, falha e recuperação.
3. Adaptador HTTP do Comex Stat testado só com respostas simuladas e desligado no aplicativo.
4. CI próprio, documentação e [proposta do assistente de IA](adr/0010-assistente-ia.md), sem código nem dependências para ele.

O que não foi feito está em [STATUS.md](STATUS.md).

## Como reproduzir

A partir de `vnext/`:

```powershell
dotnet restore LIARTE.VNext.slnx --locked-mode
```

```powershell
dotnet build LIARTE.VNext.slnx -c Release --no-restore
```

```powershell
dotnet test LIARTE.VNext.slnx -c Release --no-build
```

```powershell
dotnet run --project src/LIARTE.Desktop -c Release -- --profile demo
```

Resultado esperado: compilação sem avisos e 192 testes aprovados. As medições e o roteiro no Windows estão em [EVIDENCIAS.md](EVIDENCIAS.md).

## Defeitos encontrados e corrigidos na homologação

| Defeito | Como apareceu | Correção |
| --- | --- | --- |
| Tela afirmava "sem dados" por um instante ao abrir | Falha intermitente do teste de aceite | Estado de carregamento começa antes de ler a sessão |
| Enter não aplicava o filtro aberto | Teste novo de filtro | Tecla tratada no próprio painel |
| Em janela baixa sobravam uma a três linhas na tabela | Janela real em 900 × 640 | Título cede espaço; barra horizontal não cobre linhas |
| Fundo do filtro fora da paleta no tema escuro | Janela real | Cores do tema aplicadas ao painel |
| Perfil de trabalho prometia uma atualização inexistente | Janela real | Texto diz que a aquisição não está habilitada |
| Agrupamento lento em recortes grandes | Medição com 100 mil registros | Soma sequencial em 128 bits: 304 ms para 65 ms |

## Onde concentrar a revisão

1. **Troca de revisão:** `SqliteImportStore.Publish`. A ativação é uma transação só? Alguma falha deixa estado parcial?
2. **Exatidão:** `ExactNumbers.cs`, `Analysis.cs` e `ReadCells` em `SqliteImportReader.cs`. Existe caminho com arredondamento antes do texto?
3. **Gerador de paridade:** `tools/parity/referencia_python.py`. Ele chama mesmo o código do Python ou repete a regra? Faltam casos difíceis?
4. **Pausa por HTTP 429:** `ComexApiSource.cs`. O contrato veio da leitura do Python, não de uma chamada real.
5. **Diferença 2 da paridade:** o VNext não revalida as linhas em cada consulta. O ganho compensa o risco?
6. **ADR 10:** autorização, dados enviados a modelos externos e números escritos pelo C#.

## Limites desta evidência

- O mesmo autor, na mesma máquina, produziu código, testes e medições. Por isso a revisão independente importa.
- Todos os dados são sintéticos; a única amostra anterior é a fixture pública de 18 linhas.
- A comparação com o Python cobre os casos gerados, não todas as entradas possíveis.
- O CI ainda não rodou no GitHub.
