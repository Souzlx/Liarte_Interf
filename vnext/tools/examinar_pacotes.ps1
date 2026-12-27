<#
.SYNOPSIS
  Examina uma pasta com o Microsoft Defender, com as definições mais recentes. Não remove nem envia nada.
#>
param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference = 'Stop'
$scanner = Get-ChildItem "$env:ProgramData/Microsoft/Windows Defender/Platform/*/MpCmdRun.exe", "$env:ProgramFiles/Windows Defender/MpCmdRun.exe" -ErrorAction SilentlyContinue | Sort-Object { $_.VersionInfo.FileVersionRaw } | Select-Object -Last 1
if (-not $scanner) { throw 'O Microsoft Defender não está nesta máquina.' }
if ($env:CI) { & $scanner.FullName -SignatureUpdate | Out-Null }

# DisableRemediation também ignora as pastas excluídas da verificação, comuns em máquinas de CI.
$report = & $scanner.FullName -Scan -ScanType 3 -File (Resolve-Path $Folder).Path -DisableRemediation
$code = $LASTEXITCODE
$report
if ($code -ne 0 -or -not ($report -match 'no threats|nenhuma ameaça')) { throw "O Defender não confirmou a pasta como limpa (código $code)." }
$status = Get-MpComputerStatus
Write-Host "Definições $($status.AntivirusSignatureVersion), de $($status.AntivirusSignatureLastUpdated.ToString('dd/MM/yyyy'))."
