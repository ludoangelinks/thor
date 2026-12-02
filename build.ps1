<#
.SYNOPSIS
  Publie MremoteLP en exécutable unique (win-x64, autonome) dans dist\MremoteLP.exe.
  -Bump patch|minor|major incrémente <Version> de Directory.Build.props avant la publication.
.NOTES
  Codes de sortie : 0 OK, 1 dotnet introuvable, 2 tests KO, 3 publish KO, 4 exe absent.
#>
param(
    [string]$Configuration = 'Release',
    [ValidateSet('', 'patch', 'minor', 'major')]
    [string]$Bump = '',
    [switch]$RunTests,
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
if ([string]::IsNullOrEmpty($root)) { $root = (Get-Location).Path }

# Localisation de dotnet : installation utilisateur puis PATH.
$dotnet = $null
$local = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
if (Test-Path -LiteralPath $local) {
    $dotnet = $local
} else {
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { $dotnet = $cmd.Source }
}
if (-not $dotnet) {
    Write-Error "dotnet est introuvable (ni dans '$local', ni dans le PATH). Installez le SDK .NET 10."
    exit 1
}

$testProject = Join-Path $root 'tests\MremoteLP.Tests\MremoteLP.Tests.csproj'
$appProject  = Join-Path $root 'src\MremoteLP.App\MremoteLP.App.csproj'
$dist        = Join-Path $root 'dist'
$exe         = Join-Path $dist 'MremoteLP.exe'

$testArgs = @('test', $testProject, '-c', $Configuration)
$publishArgs = @(
    'publish', $appProject,
    '-c', $Configuration,
    '-r', 'win-x64',
    '--self-contained', 'true',
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:DebugType=embedded',
    '-p:PublishReadyToRun=true',
    '-p:PublishReferencesDocumentationFiles=false',
    '-p:PublishDocumentationFiles=false',
    '-o', $dist
)

$props = Join-Path $root 'Directory.Build.props'
$propsText = Get-Content -LiteralPath $props -Raw
$versionMatch = [regex]::Match($propsText, '<Version>(\d+)\.(\d+)\.(\d+)</Version>')
if (-not $versionMatch.Success) {
    Write-Error "Balise <Version>x.y.z</Version> introuvable dans $props"
    exit 3
}
$major = [int]$versionMatch.Groups[1].Value; $minor = [int]$versionMatch.Groups[2].Value; $patch = [int]$versionMatch.Groups[3].Value
switch ($Bump) {
    'major' { $major++; $minor = 0; $patch = 0 }
    'minor' { $minor++; $patch = 0 }
    'patch' { $patch++ }
}
$version = "$major.$minor.$patch"
if ($Bump -and -not $DryRun) {
    $propsText = $propsText.Remove($versionMatch.Index, $versionMatch.Length).Insert($versionMatch.Index, "<Version>$version</Version>")
    Set-Content -LiteralPath $props -Value $propsText -NoNewline -Encoding utf8
    Write-Host "Version passée à $version"
}

if ($DryRun) {
    Write-Host "[DryRun] dotnet : $dotnet"
    if ($RunTests) { Write-Host "[DryRun] `"$dotnet`" $($testArgs -join ' ')" }
    Write-Host "[DryRun] `"$dotnet`" $($publishArgs -join ' ')"
    Write-Host "[DryRun] Vérification : $exe"
    exit 0
}

if ($RunTests) {
    Write-Host '== Tests =='
    & $dotnet @testArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Error 'Les tests ont échoué.'
        exit 2
    }
}

Write-Host '== Publication =='
& $dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error 'La publication a échoué.'
    exit 3
}

if (-not (Test-Path -LiteralPath $exe)) {
    Write-Error "Fichier attendu absent : $exe"
    exit 4
}

$size = [math]::Round((Get-Item -LiteralPath $exe).Length / 1MB, 1)
Write-Host "OK : $exe ($size Mio) - version $version"
exit 0
