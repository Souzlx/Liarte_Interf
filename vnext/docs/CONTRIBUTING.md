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

Para comparar com o Python, gere as mesmas linhas com `exportar` e use `tools/parity/desempenho_python.py`.

## Dependências

As versões ficam em `Directory.Packages.props` e os arquivos `packages.lock.json` são versionados. Ao atualizar um pacote, confira licença e vulnerabilidades e inclua os arquivos de bloqueio no mesmo commit.

## Commits

Pequenos, em português, com o motivo da mudança. Mudança de regra exige atualizar [PARIDADE.md](PARIDADE.md).
