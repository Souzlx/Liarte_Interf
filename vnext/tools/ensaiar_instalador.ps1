<#
.SYNOPSIS
  Instala, atualiza e remove o aplicativo de verdade, conferindo cada etapa.
  Cria atalhos e uma entrada em "Aplicativos instalados". Use só em máquina descartável; o CI é o lugar normal.
.PARAMETER First
  Pasta com o instalador da versão inicial.
.PARAMETER Next
  Pasta com os pacotes da versão seguinte. Omitida, a versão seguinte vem do GitHub, como para qualquer usuário.
.PARAMETER UsuarioComum
  Exige que o ensaio esteja rodando sem direitos de administrador.
#>
param([Parameter(Mandatory)][string]$First, [string]$Next, [Parameter(Mandatory)][string]$NextVersion, [switch]$UsuarioComum, [switch]$MaquinaDescartavel)
$ErrorActionPreference = 'Stop'
if (-not ($env:CI -or $MaquinaDescartavel)) { throw 'Este ensaio altera o Windows. Rode no CI ou confirme com -MaquinaDescartavel.' }
$local = $env:LOCALAPPDATA
$app = Join-Path $local 'LiarteApp'
$data = Join-Path $local 'LIARTE-VNext'
if ((Test-Path $app) -or (Test-Path $data)) { throw 'Já existe uma instalação ou dados do LIARTE 6 nesta máquina.' }
$exe = Join-Path $app 'current/LIARTE.Desktop.exe'
$entry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\LiarteApp'
$options = @('--profile', 'demo')
if ($Next) { $options += @('--updates', (Resolve-Path $Next).Path) }

function Assert-That([bool]$condition, [string]$check) {
    if (-not $condition) { throw "FALHOU: $check" }
    Write-Host "ok    $check"
}
function Wait-Until([scriptblock]$condition, [string]$check, [int]$seconds = 60) {
    $limit = (Get-Date).AddSeconds($seconds)
    while (-not (& $condition)) {
        if ((Get-Date) -gt $limit) {
            Get-ChildItem $data, $app -Recurse -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "--- $_"; Get-Content $_ -Tail 40 }
            throw "FALHOU: $check"
        }
        Start-Sleep -Milliseconds 300
    }
    Write-Host "ok    $check"
}
function Get-App { @(Get-Process -Name 'LIARTE.Desktop' -ErrorAction SilentlyContinue) }
function Get-Version { ([xml](Get-Content (Join-Path $app 'current/sq.version') -Raw)).package.metadata.version }
function Get-Shortcut {
    @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs')) | ForEach-Object { Join-Path $_ 'LIARTE 6.lnk' } | Where-Object { Test-Path $_ }
}
function Close-App {
    Get-App | ForEach-Object { [void]$_.CloseMainWindow() }
    Wait-Until { (Get-App).Count -eq 0 } 'a janela fecha normalmente'
}

if ($UsuarioComum) {
    $principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
    Assert-That (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) "o usuário $env:USERPROFILE não é administrador"
}

# Representa a versão em Python, que precisa ficar intacta.
$legacy = @("$local/Programs/LIARTE Desktop/LIARTE_Desktop.exe", "$local/LIARTE Desktop/dados/historico_comex.sqlite3")
$legacy | ForEach-Object { New-Item -ItemType File -Force $_ -Value 'sentinela' | Out-Null }

$setup = Get-ChildItem $First -Filter '*Setup.exe' | Select-Object -First 1
$process = Start-Process $setup.FullName -ArgumentList '--silent' -PassThru -Wait
Assert-That ($process.ExitCode -eq 0) 'instala sem perguntas'
Assert-That (Test-Path $exe) 'o aplicativo está na pasta do usuário'
Assert-That (Test-Path $entry) 'aparece em Aplicativos instalados'
Assert-That (@(Get-Shortcut).Count -eq 2) 'há atalhos na área de trabalho e no menu Iniciar'
Assert-That ((Get-App).Count -eq 0) 'a instalação silenciosa não abre o aplicativo'
$initial = Get-Version

Start-Process $exe -ArgumentList $options
Wait-Until { (Get-App | Where-Object MainWindowTitle -eq 'LIARTE').Count -eq 1 } 'abre a janela'
$database = Join-Path $data 'demo/dados/importacoes.sqlite3'
Wait-Until { (Test-Path $database) -and (Get-ChildItem "$data/demo/dados/copias" -Recurse -Filter manifesto.json -ErrorAction SilentlyContinue) } 'carrega a base e cria a cópia de segurança'
$second = Start-Process $exe -ArgumentList $options -PassThru
Assert-That ($second.WaitForExit(20000) -and (Get-App).Count -eq 1) 'abrir de novo não cria outra janela'
Wait-Until { Test-Path (Join-Path $app "packages/LiarteApp-$NextVersion-full.nupkg") } 'baixa a versão nova em segundo plano' 900
Assert-That ((Get-Version) -eq $initial) 'não troca a versão com a janela aberta'
Close-App
$copies = @(Get-ChildItem "$data/demo/dados/copias" -Recurse -Filter manifesto.json).Count

Start-Process $exe -ArgumentList $options
# A pasta inteira é trocada: o arquivo pode sumir entre uma leitura e outra.
Wait-Until { try { (Get-Version) -eq $NextVersion } catch { $false } } 'instala a versão nova na abertura seguinte' 300
Wait-Until { (Get-App | Where-Object MainWindowTitle -eq 'LIARTE').Count -eq 1 } 'reabre depois de atualizar'
Assert-That (-not (Test-Path "$data/padrao")) 'reabre no mesmo perfil'
Assert-That ((Test-Path $database) -and @(Get-ChildItem "$data/demo/dados/copias" -Recurse -Filter manifesto.json).Count -ge $copies) 'os dados foram preservados'
Start-Sleep 3
Close-App

$process = Start-Process (Join-Path $app 'Update.exe') -ArgumentList '--silent', 'uninstall' -PassThru -Wait
Assert-That ($process.ExitCode -eq 0) 'remove sem perguntas'
Wait-Until { -not (Test-Path $exe) } 'os arquivos do aplicativo saíram'
Assert-That (-not (Test-Path $entry)) 'saiu de Aplicativos instalados'
Assert-That (@(Get-Shortcut).Count -eq 0) 'os atalhos saíram'
Assert-That (Test-Path $database) 'os dados do usuário continuam no computador'
Assert-That (-not ($legacy | Where-Object { (Get-Content $_ -Raw) -ne 'sentinela' })) 'a versão em Python não foi tocada'
Write-Host "Instalação, atualização e remoção conferidas em $([Environment]::OSVersion.VersionString)."
