# Como contribuir

## Preparar

1. Instale o .NET SDK indicado em `global.json`.
2. Clone em um caminho curto, como `C:\Dev\Liarte_Interf`. O Windows limita caminhos a 260 caracteres por padrão, e pastas profundas quebram o build.
3. Restaure e compile:

```powershell
cd vnext
dotnet restore LIARTE.VNext.slnx --locked-mode
```

```powershell
dotnet build LIARTE.VNext.slnx --no-restore
```

Avisos são tratados como erros.

## Testar

```powershell
dotnet test LIARTE.VNext.slnx --no-build
```

Os testes não usam a rede. Para gravar imagens das telas, defina `LIARTE_CAPTURAS` com uma pasta antes de rodar `LIARTE.Desktop.Tests`.

### Nomes da base

Depois de uma atualização que traga países, portos ou municípios novos, confira se o Assistente reconhece todos. Aponte `LIARTE_BASE` para uma **cópia** de `importacoes.sqlite3` e rode:

```powershell
dotnet test tests/LIARTE.Modules.Assistant.Tests --no-build --filter "FullyQualifiedName~KnownNamesTests"
```

Complete `Regions.cs` se faltar o continente e `CountryNames.cs` se faltar outro jeito de dizer o país.

## Perfil de desenvolvimento

```powershell
dotnet run --project src/LIARTE.Desktop -- --profile demo --data-dir .perfil-dev
```

`.perfil-dev/` está no `.gitignore`. Apague a pasta para recomeçar.

Em Preferências, a seção Fonte simulada permite publicar um mês novo e escolher uma falha para a próxima atualização.

## Regerar a referência Python

Necessário só quando uma regra de referência mudar. Use um worktree separado do commit de referência e um ambiente virtual com o `requirements.txt` dele:

```powershell
python tools/parity/referencia_python.py --legado CAMINHO_DO_WORKTREE --saida tests/fixtures/paridade
```

Para comparar os arquivos exportados, gere o do Python com `exportacao_python.py gerar`, o do VNext rodando os testes com `LIARTE_SAIDA_PARIDADE` apontando para uma pasta, e use `exportacao_python.py comparar`.

### Estoque

```powershell
python tools/parity/estoque_python.py --saida tests/fixtures/estoque
```

Para conferir uma base existente, grave o resultado fora do repositório e compare. A saída mostra só contagens:

```powershell
python tools/parity/estoque_python.py --base BASE.liarte --saida PASTA_TEMPORARIA
```

```powershell
dotnet run --project tools/LIARTE.Tools -- conferir-estoque BASE.liarte PASTA_TEMPORARIA/esperado-estoque.json
```

## Homologar o Comex Stat

O roteiro consulta um NCM em no máximo dois anos civis, com 6 a 8 pedidos, e guarda as respostas. Ensaie antes, sem rede:

```powershell
dotnet run --project tools/LIARTE.Tools -- homologar .perfil-dev/ensaio 29161220 2025-11 --ensaio tests/fixtures/paridade/linhas.json
```

A consulta real troca `--ensaio ARQUIVO` por `--comex-real`. `homologar-catalogo PASTA --comex-real` faz a carga integral, com cerca de 64 pedidos. A homologação de 26/12/2026 está em [EVIDENCIAS.md](EVIDENCIAS.md#homologação-com-o-comex-stat); repita só se o contrato da fonte mudar e **com autorização do responsável.** Se a fonte pedir pausa, o roteiro termina; repita o mesmo comando depois do prazo e ele continua de onde parou.

Depois, confira as mesmas respostas com o motor Python, sem novos pedidos:

```powershell
python tools/parity/homologacao_python.py --legado CAMINHO_DO_WORKTREE --pasta .perfil-dev/ensaio
```

Não versione a pasta da homologação.

## Medir desempenho

```powershell
dotnet build tools/LIARTE.Tools -c Release
```

```powershell
artifacts/bin/LIARTE.Tools/release/LIARTE.Tools.exe semear base.sqlite3 1000000
```

```powershell
artifacts/bin/LIARTE.Tools/release/LIARTE.Tools.exe medir base.sqlite3 10
```

`medir-exportacao` mede a criação de um arquivo Excel ou PDF. Para comparar com o Python, gere as mesmas linhas com `exportar` e use `tools/parity/desempenho_python.py`.

## Gerar o instalador

```powershell
./tools/empacotar.ps1
```

Requer PowerShell 7. O resultado fica em `artifacts/instalador`. Para testar sem instalar, extraia `LiarteApp-win-Portable.zip` e abra com `--profile demo`.

`tools/ensaiar_instalador.ps1` instala, atualiza e remove de verdade. Ele cria atalhos e altera o registro, então roda no CI, em máquina descartável. O instalador de cada execução fica nos artefatos do job `instalador`.

O job `ensaio` repete isso no Windows Server 2022, da geração do Windows 10, e no 2025, com administrador e com um usuário comum. `tools/examinar_pacotes.ps1` examina uma pasta com o Microsoft Defender e pode rodar em qualquer computador.

### Incluir o modelo da Lia

`-Model` recebe o arquivo do modelo, que não fica no repositório. `tools/modelo.json` diz qual é, de onde vem e a impressão digital; um arquivo diferente é recusado. A licença dele entra em `LICENCAS.txt`.

```powershell
./tools/empacotar.ps1 -Model C:/modelos/Qwen3.5-2B-Q4_K_M.gguf
```

Para medir o acerto e o tempo, aponte `LIARTE_MODELO` para o arquivo e rode `SuggestionTests`.

### Assinar

`-SignParams` recebe os argumentos do `signtool` e a geração para se algum arquivo do LIARTE sair sem assinatura válida. O CI ensaia esse caminho com um certificado de teste. Com o certificado de verdade no repositório do Windows ou no aplicativo do fornecedor:

```powershell
./tools/empacotar.ps1 -SignParams "/fd sha256 /td sha256 /tr http://timestamp.digicert.com /sha1 IMPRESSAO_DIGITAL"
```

O certificado depende de escolha e compra pelo responsável, em nome da empresa ou de uma pessoa:

| Opção | Observação |
| --- | --- |
| Certificado OV de uma autoridade certificadora | Caminho comum. A [Microsoft estima](https://learn.microsoft.com/windows/msix/package/signing-package-overview) de US$ 300 a 500 por ano. O aviso some aos poucos, conforme o arquivo ganha reputação |
| [Certum Open Source](https://shop.certum.eu/open-source-code-signing-on-simplysign.html) | A partir de € 69 por ano, para projetos de código aberto. Este repositório não tem licença de código aberto |
| [SignPath Foundation](https://signpath.org/terms) | Gratuita, também só para código aberto |
| [Microsoft Artifact Signing](https://learn.microsoft.com/azure/artifact-signing/quickstart) | O Brasil não está na lista de países atendidos |

Nunca coloque o certificado, a senha ou a chave no repositório nem no CI.

## Publicar uma versão

**Só com autorização do responsável.**

1. Defina a versão em `Directory.Build.props` e descreva as mudanças em [CHANGELOG.md](../CHANGELOG.md).
2. Gere o pacote na mesma pasta que contém a versão anterior, com `-SignParams` e o certificado.
3. Anexe à publicação do GitHub o `Setup.exe`, os arquivos `.nupkg` e `releases.win.json`. Sem este último, a atualização não encontra a versão.
4. Marque como prévia toda versão com sufixo, como `-beta.1`.
5. Atualize a versão e os links do LIARTE 6 no [README da raiz](../../README.md#baixar).
6. Rode o workflow LIARTE VNext com a versão anterior e a nova. Ele instala a anterior e espera a nova chegar pelo GitHub.

## Dependências

As versões ficam em `Directory.Packages.props` e os arquivos `packages.lock.json` são versionados. Ao atualizar um pacote, confira licença e vulnerabilidades e inclua os arquivos de bloqueio no mesmo commit.

## Comentários e documentos

Todo tipo tem um `<summary>` que diz para que serve; um teste confere. Dentro dos métodos, comente só o motivo que o código não mostra. Os exemplos do [guia de uso](GUIA_DE_USO.md) são perguntados ao Assistente a cada teste.

## Commits

Pequenos, em português, com o motivo da mudança. Mudança de regra exige atualizar [PARIDADE.md](PARIDADE.md).
