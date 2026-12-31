# Regra do Diego: o instalador pequeno e compilado uma vez so e reutilizado
# pronto nas versoes seguintes; ajuste no programa instalado vai pela
# atualizacao automatica, baixando so os arquivos novos. Este script
# RECOMPILA o instalador, entao so rode quando mudar icone, nome ou algo
# dentro do instalador, e depois de avisar o Diego:
#   .\Installer\build-installer.ps1 -RecompilarInstaladorConfirmadoPeloDiego
param([switch]$RecompilarInstaladorConfirmadoPeloDiego)

$ErrorActionPreference = 'Stop'

if (-not $RecompilarInstaladorConfirmadoPeloDiego) {
    throw 'Este script recompila o instalador. Pela regra do Diego, so recompilar se mudar icone, nome ou algo dentro do instalador, avisando ele antes. Se ele ja foi avisado, rode com -RecompilarInstaladorConfirmadoPeloDiego. Para versao nova do programa, nao precisa: o workflow reutiliza o instalador pronto e o programa instalado se atualiza sozinho.'
}

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path $here '..\CapturaJa.csproj'
$pub  = Join-Path $here '..\publish-out'

[xml]$projXml = Get-Content $proj -Raw -Encoding UTF8
$ver = ($projXml.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1)
if (-not $ver) { throw 'Versao nao encontrada no csproj (<Version>)' }
if ($ver -notmatch '^\d+\.\d+\.\d+$') { throw "Versao invalida no csproj: $ver (use X.Y.Z)" }
Write-Host "Versao do CapturaJa: $ver"

if (Test-Path $pub) { Remove-Item -Recurse -Force $pub }

dotnet publish $proj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o $pub
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou ($LASTEXITCODE)" }

# ffmpeg: usa o essentials em ffmpeg_tmp; se nao existir, baixa o build essentials do gyan.dev
$ffDir = Join-Path $here '..\ffmpeg_tmp'
$ff = Join-Path $ffDir 'ffmpeg.exe'
if (-not (Test-Path $ff)) {
    Write-Host 'ffmpeg.exe nao encontrado; baixando ffmpeg essentials...'
    New-Item -ItemType Directory -Force -Path $ffDir | Out-Null
    $zip = Join-Path $env:TEMP 'ffmpeg-release-essentials.zip'
    Invoke-WebRequest -Uri 'https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip' -OutFile $zip -UseBasicParsing
    Expand-Archive -Path $zip -DestinationPath $ffDir -Force
    $inner = Get-ChildItem -Path $ffDir -Recurse -Filter ffmpeg.exe |
        Where-Object { $_.FullName -match 'essentials' } | Select-Object -First 1
    if (-not $inner) { $inner = Get-ChildItem -Path $ffDir -Recurse -Filter ffmpeg.exe | Select-Object -First 1 }
    if (-not $inner) { throw 'ffmpeg.exe nao encontrado dentro do zip baixado' }
    Copy-Item $inner.FullName $ff -Force
    Remove-Item $zip -Force -ErrorAction SilentlyContinue
}
Copy-Item $ff (Join-Path $pub 'ffmpeg.exe') -Force

$iscc = @(
    (Join-Path $here '..\..\_build_tools\innosetup\ISCC.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
    'C:\Program Files\Inno Setup 6\ISCC.exe',
    (Join-Path $env:USERPROFILE 'Documents\Qoder\2026-12-23\ec13c481\_build_tools\innosetup\ISCC.exe')
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { $iscc = $env:ISCC; if (-not $iscc -or -not (Test-Path $iscc)) { throw 'ISCC.exe do Inno Setup nao encontrado. Instale o Inno Setup 6.' } }

& $iscc "/DMyAppVersion=$ver" (Join-Path $here 'CapturaJa.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC falhou ($LASTEXITCODE)" }

$setup = Join-Path $here "Output\CapturaJa-Setup-$ver.exe"
Write-Host "Instalador gerado: $setup"
