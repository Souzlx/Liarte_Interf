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

## Publicar uma versão

**Só com autorização do responsável.**

1. Defina a versão em `Directory.Build.props`.
2. Gere o pacote na mesma pasta que contém a versão anterior, com `-SignParams` e o certificado.
3. Anexe à publicação do GitHub o `Setup.exe`, os arquivos `.nupkg` e `releases.win.json`. Sem este último, a atualização não encontra a versão.
4. Marque como prévia toda versão com sufixo, como `-beta.1`.

## Dependências

As versões ficam em `Directory.Packages.props` e os arquivos `packages.lock.json` são versionados. Ao atualizar um pacote, confira licença e vulnerabilidades e inclua os arquivos de bloqueio no mesmo commit.

## Commits

Pequenos, em português, com o motivo da mudança. Mudança de regra exige atualizar [PARIDADE.md](PARIDADE.md).
