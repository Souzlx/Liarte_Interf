<#
.SYNOPSIS
  Roda ensaiar_instalador.ps1 com um usuário comum, criado só para isso. Use só em máquina descartável; o CI é o lugar normal.
.PARAMETER First
  Pasta com o instalador da versão inicial.
.PARAMETER Next
  Pasta com os pacotes da versão seguinte.
#>
param([Parameter(Mandatory)][string]$First, [Parameter(Mandatory)][string]$Next, [Parameter(Mandatory)][string]$NextVersion)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'Este ensaio cria um usuário do Windows. Rode no CI.' }
$folder = Join-Path $env:SystemDrive 'liarte-ensaio'
New-Item -ItemType Directory $folder | Out-Null
Copy-Item $First (Join-Path $folder 'atual') -Recurse
Copy-Item $Next (Join-Path $folder 'seguinte') -Recurse
Copy-Item (Join-Path $PSScriptRoot 'ensaiar_instalador.ps1') $folder

# A senha existe só durante o ensaio e não é mostrada.
$user = 'liarte-ensaio'
$password = ConvertTo-SecureString ('aA1!' + [guid]::NewGuid().ToString('N')) -AsPlainText -Force
New-LocalUser $user -Password $password -AccountNeverExpires | Out-Null
Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $user
icacls $folder /grant "${user}:(OI)(CI)M" /Q | Out-Null

@"
`$ErrorActionPreference = 'Stop'
# O processo herda as variáveis de quem o criou; as pastas precisam ser as deste usuário.
`$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
`$env:USERPROFILE = (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\`$sid").ProfileImagePath
`$env:HOMEPATH = `$env:USERPROFILE.Substring(2)
`$env:USERNAME = '$user'
`$env:LOCALAPPDATA = "`$env:USERPROFILE\AppData\Local"
`$env:APPDATA = "`$env:USERPROFILE\AppData\Roaming"
`$env:TEMP = `$env:TMP = "`$env:LOCALAPPDATA\Temp"
# Quem nunca entrou no Windows ainda não tem estas pastas.
New-Item -ItemType Directory -Force `$env:TEMP, "`$env:USERPROFILE\Desktop", "`$env:APPDATA\Microsoft\Windows\Start Menu\Programs" | Out-Null
# Um processo novo, porque o Windows guarda as pastas conhecidas de quando o processo começou.
[Console]::OutputEncoding = [Text.UTF8Encoding]::new()
& (Get-Process -Id `$PID).Path -NoProfile -ExecutionPolicy Bypass -File '$folder/ensaiar_instalador.ps1' -First '$folder/atual' -Next '$folder/seguinte' -NextVersion '$NextVersion' -UsuarioComum
exit `$LASTEXITCODE
"@ | Set-Content (Join-Path $folder 'usuario.ps1')

$log = Join-Path $folder 'saida.txt'
$process = Start-Process (Get-Process -Id $PID).Path -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "$folder/usuario.ps1" -LoadUserProfile -Credential ([pscredential]::new($user, $password)) `
    -WorkingDirectory $folder -RedirectStandardOutput $log -RedirectStandardError "$log.erros" -PassThru
$null = $process.Handle
$finished = $process.WaitForExit(600000)
Get-Content $log, "$log.erros" -ErrorAction SilentlyContinue
if (-not $finished) { throw 'O ensaio com usuário comum não terminou em 10 minutos.' }
if ($process.ExitCode -ne 0) { throw "O ensaio com usuário comum falhou ($($process.ExitCode))." }
