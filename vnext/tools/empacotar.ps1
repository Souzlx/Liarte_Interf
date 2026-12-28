<#
.SYNOPSIS
  Gera o instalador do Windows em uma pasta nova. Não publica nada.
.PARAMETER Version
  Versão SemVer, como 6.0.0-beta.1. Omitida, usa a de Directory.Build.props.
.PARAMETER Output
  Pasta de saída. Se já tiver a versão anterior, o pacote de diferença também é criado.
.PARAMETER SignParams
  Argumentos do signtool. Sem eles, o instalador sai sem assinatura.
.PARAMETER Model
  Arquivo do modelo da Lia, o mesmo descrito em tools/modelo.json. Sem ele, a Lia responde só com as regras.
#>
param([string]$Version, [string]$Output = 'artifacts/instalador', [string]$SignParams, [string]$Model)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Split-Path $PSScriptRoot)
if (-not $Version) {
    $props = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup
    $Version = if ($props.VersionSuffix) { "$($props.VersionPrefix)-$($props.VersionSuffix)" } else { $props.VersionPrefix }
}
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "Versão inválida: $Version" }

if ($Model) {
    # Confere antes de compilar: um arquivo trocado só apareceria na máquina de quem instala.
    $known = Get-Content tools/modelo.json -Raw | ConvertFrom-Json
    if ((Get-FileHash $Model -Algorithm SHA256).Hash -ne $known.sha256) { throw "O arquivo não é o $($known.arquivo) descrito em tools/modelo.json." }
}

$publish = "artifacts/publicar/$Version"
if (Test-Path $publish) { throw "A pasta $publish já existe. Apague-a ou use outra versão." }
dotnet tool restore --verbosity quiet
dotnet publish src/LIARTE.Desktop -c Release -r win-x64 --self-contained -p:Version=$Version -p:PublishReadyToRun=true -p:DebugType=none -o $publish --nologo -v quiet

# Licenças do que acompanha o aplicativo, lidas dos próprios pacotes.
$assets = Get-Content artifacts/obj/LIARTE.Desktop/project.assets.json -Raw | ConvertFrom-Json -AsHashtable
$root = @($assets.packageFolders.Keys)[0]
$target = @($assets.targets.Keys | Where-Object { $_ -like '*win-x64' })[0]
$lines = foreach ($key in ($assets.targets[$target].Keys | Sort-Object)) {
    $library = $assets.libraries[$key]
    if ($library.type -ne 'package') { continue }
    $folder = Join-Path $root $library.path
    $metadata = ([xml](Get-Content (Get-ChildItem $folder -Filter *.nuspec)[0].FullName -Raw)).package.metadata
    $license = if ($metadata.license) { $metadata.license.'#text' } else { $metadata.licenseUrl }
    if (-not $license) { throw "Pacote sem licença declarada: $key" }
    "$($metadata.id) $($metadata.version)`n  Licença: $license`n  $($metadata.copyright ?? $metadata.authors)`n  $($metadata.projectUrl)`n"
    Get-ChildItem $folder -File | Where-Object Name -match '^(LICENSE|THIRD-PARTY-NOTICES)' | ForEach-Object { "$(Get-Content $_.FullName -Raw)`n" }
}
Set-Content (Join-Path $publish 'LICENCAS.txt') ("Componentes de terceiros do LIARTE $Version`n`n" + ($lines -join "`n"))

if ($Model) {
    New-Item -ItemType Directory (Join-Path $publish 'modelo') | Out-Null
    Copy-Item $Model (Join-Path $publish 'modelo/lia.gguf')
    Add-Content (Join-Path $publish 'LICENCAS.txt') "`n$($known.nome)`n  Licença: $($known.licenca)`n  $($known.autores)`n  $($known.origem)`n`n$(Get-Content tools/licenca-modelo.txt -Raw)"
}

# O identificador define a pasta de instalação, que a remoção apaga inteira. Os dados ficam em LIARTE-VNext, fora dela.
$arguments = @('--packId', 'LiarteApp', '--packVersion', $Version, '--packDir', $publish, '--mainExe', 'LIARTE.Desktop.exe', '--runtime', 'win10.0.17763-x64', '--packTitle', 'LIARTE 6',
    '--packAuthors', 'LIARTE', '--icon', 'src/LIARTE.Desktop/Assets/liarte.ico', '--aumid', 'LIARTE.App', '--outputDir', $Output)
if ($SignParams) { $arguments += @('--signParams', $SignParams) }
dotnet vpk pack @arguments

if ($SignParams) {
    # O executável dentro do pacote também precisa da assinatura: é ele que fica no computador e abre todo dia.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $check = Join-Path ([IO.Path]::GetTempPath()) "liarte-assinatura-$PID"
    New-Item -ItemType Directory $check | Out-Null
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path "$Output/LiarteApp-$Version-full.nupkg").Path, $check)
    $signed = @(Get-Item "$Output/LiarteApp-win-Setup.exe") + @(Get-ChildItem $check -Recurse -Include 'LIARTE.Desktop.exe', 'LIARTE.*.dll')
    $wrong = $signed | Get-AuthenticodeSignature | Where-Object Status -ne 'Valid'
    Remove-Item $check -Recurse
    if ($wrong) { $wrong | Format-Table Status, Path -AutoSize; throw 'Há arquivos sem assinatura válida.' }
    Write-Host "$($signed.Count) arquivos com assinatura válida."
}

$files = Get-ChildItem $Output -File | Where-Object Name -match '\.(exe|zip|nupkg|json)$'
$files | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)" } | Set-Content (Join-Path $Output 'SHA256.txt')
$files | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
if (-not $SignParams) { Write-Warning 'Instalador sem assinatura: o Windows mostrará um aviso ao abrir.' }
