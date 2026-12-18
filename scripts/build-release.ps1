param(
    [string]$Version = "0.1.17-beta",
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

if ($Version -notmatch '^\d+\.\d+\.\d+(-[A-Za-z0-9.]+)?$') {
    throw "Versão inválida: $Version"
}

$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $root "publish\$Version"
$releaseDir = Join-Path $root "Releases\$Version"

if (Test-Path $publishDir) {
    $resolvedRoot = [System.IO.Path]::GetFullPath((Join-Path $root 'publish')).TrimEnd('\') + '\'
    $resolvedPublishDir = [System.IO.Path]::GetFullPath($publishDir).TrimEnd('\') + '\'
    if (-not $resolvedPublishDir.StartsWith($resolvedRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Diretório de publicação fora do projeto: $publishDir"
    }
    Remove-Item -LiteralPath $publishDir -Recurse -Force
}

New-Item -ItemType Directory -Path $publishDir -Force | Out-Null
New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null

dotnet publish (Join-Path $root "PresentationApp.csproj") `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -o $publishDir `
    /p:PublishSingleFile=true `
    /p:UseAppHost=true `
    /p:Version=$Version

if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) {
    throw "Velopack CLI 'vpk' nao encontrado. Instale com: dotnet tool install -g vpk"
}

vpk pack `
    --packId "Contracena" `
    --packTitle "Contracena" `
    --packAuthors "Estúdio Pequeno Cavaleiro" `
    --packVersion $Version `
    --packDir $publishDir `
    --icon (Join-Path $root "Assets\ContracenaLogo.ico") `
    --mainExe "Contracena.exe" `
    --outputDir $releaseDir

Write-Host "Release gerada em: $releaseDir"

