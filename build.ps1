<#
.SYNOPSIS
  Publie MremoteLP en exécutable unique (win-x64, autonome) dans dist\Thor.exe.
  -Bump patch|minor|major incrémente <Version> de Directory.Build.props avant la publication.
.NOTES
  -Release publie ensuite la release GitHub (tag vX.Y.Z, assets Thor.exe et MremoteLP.exe pour les 1.2.x, notes extraites de CHANGELOG.md).
  Codes de sortie : 0 OK, 1 dotnet introuvable, 2 tests KO, 3 publish KO, 4 exe absent,
  5 gh absent ou non authentifie, 6 section CHANGELOG introuvable ou vide,
  7 tag/release existant ou echec git push / gh release create.
.EXAMPLE
  .\build.ps1 -Bump minor -Release
#>
param(
    [string]$Configuration = 'Release',
    [ValidateSet('', 'patch', 'minor', 'major')]
    [string]$Bump = '',
    [switch]$RunTests,
    [switch]$DryRun,
    [switch]$Release,
    [string]$Repo = 'ludoangelinks/thor'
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
$builtExe    = Join-Path $dist 'MremoteLP.exe'
$exe         = Join-Path $dist 'Thor.exe'
# Nom de l'asset attendu par les versions 1.2.x (MremoteLP.exe) : publié en plus de Thor.exe pour qu'elles se mettent à jour.
$legacyAsset = 'MremoteLP.exe'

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

# -Release : la release doit correspondre à un commit qui contient la version. Avant la compilation (l'exe embarque
# le sha), on commite Directory.Build.props et CHANGELOG.md s'ils ont changé ; tout autre fichier modifié bloque.
if ($Release -and (Get-Command git -ErrorAction SilentlyContinue)) {
    $inRepo = (& git -C $root rev-parse --is-inside-work-tree 2>$null) -eq 'true'
    if ($inRepo) {
        $dirty = @(& git -C $root status --porcelain | ForEach-Object { $_.Substring(3).Trim('"') })
        $releaseFiles = @('Directory.Build.props', 'CHANGELOG.md')
        $others = @($dirty | Where-Object { $releaseFiles -notcontains $_ })
        if ($others.Count -gt 0 -and -not $DryRun) {
            Write-Host "Modifications non commitées hors version/CHANGELOG : $($others -join ', '). Commitez-les avant -Release." -ForegroundColor Red
            exit 7
        }
        if ($dirty.Count -gt 0) {
            if ($DryRun) {
                Write-Host "[DryRun] git add Directory.Build.props CHANGELOG.md ; git commit -m `"MremoteLP $version`""
            } else {
                & git -C $root add -- $releaseFiles
                & git -C $root commit -q -m "MremoteLP $version"
                if ($LASTEXITCODE -ne 0) { Write-Host "Commit de la version $version impossible." -ForegroundColor Red; exit 7 }
                & git -C $root push origin HEAD
                if ($LASTEXITCODE -ne 0) { Write-Host "git push de la branche a échoué." -ForegroundColor Red; exit 7 }
            }
        }
    }
}

function Publish-GitHubRelease {
    param([bool]$Simulate)

    $tag = "v$version"
    $prefix = if ($Simulate) { '[DryRun] ' } else { '' }

    # Notes : lignes de CHANGELOG.md entre "## <version>" et le "## " suivant (UTF-8 explicite).
    $changelog = Join-Path $root 'CHANGELOG.md'
    $notes = ''
    if (Test-Path -LiteralPath $changelog) {
        $lines = [System.IO.File]::ReadAllLines($changelog, [System.Text.Encoding]::UTF8)
        $header = '^##\s+' + [regex]::Escape($version) + '(\s|$)'
        $collected = New-Object System.Collections.Generic.List[string]
        $inSection = $false
        foreach ($l in $lines) {
            if ($inSection) {
                if ($l -match '^##\s') { break }
                $collected.Add($l)
            } elseif ($l -match $header) {
                $inSection = $true
            }
        }
        $notes = (($collected -join "`n")).Trim()
    }
    if ([string]::IsNullOrWhiteSpace($notes)) {
        Write-Host "Section '## $version' introuvable ou vide dans CHANGELOG.md" -ForegroundColor Red
        exit 6
    }
    $notesFile = Join-Path ([System.IO.Path]::GetTempPath()) ("mremotelp-notes-$version.md")
    [System.IO.File]::WriteAllText($notesFile, $notes, (New-Object System.Text.UTF8Encoding($false)))
    if ($Simulate) {
        Write-Host "[DryRun] Notes de la release $tag :"
        Write-Host $notes
    }

    # Contrôles gh (lecture seule).
    $gh = Get-Command gh -ErrorAction SilentlyContinue
    $ghOk = $false
    if (-not $gh) {
        Write-Host 'gh CLI introuvable : winget install --id GitHub.cli puis gh auth login' -ForegroundColor Yellow
        if (-not $Simulate) { exit 5 }
    } else {
        $prev = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
        & gh auth status *> $null
        $authCode = $LASTEXITCODE
        $ErrorActionPreference = $prev
        if ($authCode -ne 0) {
            Write-Host ('gh non authentifi' + [char]0xE9 + ' : gh auth login') -ForegroundColor Yellow
            if (-not $Simulate) { exit 5 }
        } else {
            $ghOk = $true
            $prev = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
            & gh release view $tag --repo $Repo *> $null
            $viewCode = $LASTEXITCODE
            $ErrorActionPreference = $prev
            if ($viewCode -eq 0) {
                Write-Host "La release $tag existe déjà sur $Repo : refus." -ForegroundColor Red
                exit 7
            }
        }
    }

    # Tag git (si dépôt git), sinon gh crée le tag.
    $inRepo = $false
    if (Get-Command git -ErrorAction SilentlyContinue) {
        $prev = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
        $inside = & git -C $root rev-parse --is-inside-work-tree 2>$null
        $insideCode = $LASTEXITCODE
        $ErrorActionPreference = $prev
        $inRepo = ($insideCode -eq 0 -and "$inside".Trim() -eq 'true')
    }
    if ($inRepo) {
        $prev = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
        & git -C $root rev-parse -q --verify "refs/tags/$tag" *> $null
        $tagExists = ($LASTEXITCODE -eq 0)
        $ErrorActionPreference = $prev
        if (-not $tagExists) {
            if ($Simulate) {
                Write-Host "[DryRun] git -C `"$root`" tag -a $tag -m `"MremoteLP $version`""
            } else {
                & git -C $root tag -a $tag -m "MremoteLP $version"
                if ($LASTEXITCODE -ne 0) { Write-Host "git tag $tag a échoué." -ForegroundColor Red; exit 7 }
            }
        }
        if ($Simulate) {
            Write-Host "[DryRun] git -C `"$root`" push origin $tag"
        } else {
            & git -C $root push origin $tag
            if ($LASTEXITCODE -ne 0) { Write-Host "git push origin $tag a échoué." -ForegroundColor Red; exit 7 }
        }
    } else {
        Write-Host "${prefix}Pas de dépôt git : gh créera le tag $tag."
    }

    $legacyDir = Join-Path ([IO.Path]::GetTempPath()) "thor-release-$version"
    $legacyExe = Join-Path $legacyDir $legacyAsset
    if ($Simulate) {
        Write-Host "[DryRun] copie $exe -> $legacyExe"
        Write-Host "[DryRun] gh release create $tag `"$exe`" `"$legacyExe`" --repo $Repo --title `"Thor $version`" --notes-file `"$notesFile`" --latest"
        return
    }
    New-Item -ItemType Directory -Force -Path $legacyDir | Out-Null
    Copy-Item -LiteralPath $exe -Destination $legacyExe -Force
    & gh release create $tag $exe $legacyExe --repo $Repo --title "Thor $version" --notes-file $notesFile --latest
    $releaseExit = $LASTEXITCODE
    Remove-Item -LiteralPath $legacyDir -Recurse -Force -ErrorAction SilentlyContinue
    if ($releaseExit -ne 0) {
        Write-Host "gh release create $tag a échoué." -ForegroundColor Red
        exit 7
    }
    Remove-Item -LiteralPath $notesFile -ErrorAction SilentlyContinue
    Write-Host "Release $tag publiée sur $Repo."
}

if ($DryRun) {
    Write-Host "[DryRun] dotnet : $dotnet"
    if ($RunTests) { Write-Host "[DryRun] `"$dotnet`" $($testArgs -join ' ')" }
    Write-Host "[DryRun] `"$dotnet`" $($publishArgs -join ' ')"
    Write-Host "[DryRun] Vérification : $exe"
    if ($Release) { Publish-GitHubRelease -Simulate $true }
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

if (-not (Test-Path -LiteralPath $builtExe)) {
    Write-Error "Fichier attendu absent : $builtExe"
    exit 4
}
Move-Item -LiteralPath $builtExe -Destination $exe -Force

$size = [math]::Round((Get-Item -LiteralPath $exe).Length / 1MB, 1)
Write-Host "OK : $exe ($size Mio) - version $version"
if ($Release) { Publish-GitHubRelease -Simulate $false }
exit 0
