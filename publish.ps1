#Requires -Version 7.2
[CmdletBinding()]
param(
    [ValidatePattern('\A[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?\z')][string]$Version,
    [Parameter(Mandatory)][string]$Out,
    [string[]]$Properties = @()
)

$ErrorActionPreference = 'Stop'
$Out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
# Setup would pick up files left by an earlier build.
if ([IO.Directory]::Exists($Out) -and (Get-ChildItem -LiteralPath $Out -Force | Select-Object -First 1)) {
    throw "The output folder must be empty: $Out"
}

$work = Join-Path $Out ".publish-$([Guid]::NewGuid().ToString('N'))"
$build = @('-c', 'Release', '-r', 'win-x64', '--self-contained', '-p:DebugType=None', '-p:DebugSymbols=false',
    '-p:CopyOutputSymbolsToPublishDirectory=false', '--artifacts-path', $work)
if ($Version) { $build += "-p:Version=$Version" }

Push-Location $PSScriptRoot
try {
    if (-not $Version) { $Version = ([xml](Get-Content -LiteralPath Directory.Build.props -Raw)).Project.PropertyGroup.Version }
    if (-not $Version) { throw 'No <Version> in Directory.Build.props.' }

    $market = Join-Path $Out 'claude-marketplace'
    $manifest = Join-Path $market '.claude-plugin/marketplace.json'
    $marketplace = (Get-Content -LiteralPath external/PullPing/plugin/.claude-plugin/marketplace.json -Raw) -creplace '"source": *"\./pullping"', '"source": "./plugin"'
    if (-not $marketplace.Contains('"./plugin"')) { throw "The Mac's marketplace.json changed its source." }

    $plugin = Join-Path $market 'plugin'
    New-Item -ItemType Directory -Path (Split-Path -Parent $manifest) -Force | Out-Null
    [IO.File]::WriteAllText($manifest, $marketplace.ReplaceLineEndings("`n"))
    Copy-Item -LiteralPath plugin -Destination $plugin -Recurse -Force
    $pluginManifest = Join-Path $plugin '.claude-plugin/plugin.json'
    $pluginText = [IO.File]::ReadAllText($pluginManifest) -creplace '"version": *"[^"]*"', ('"version": "{0}"' -f $Version)
    if (-not $pluginText.Contains(('"version": "{0}"' -f $Version))) { throw 'No version in plugin.json.' }
    [IO.File]::WriteAllText($pluginManifest, $pluginText)

    # Keep plugin text identical on Windows and macOS checkouts.
    Get-ChildItem -LiteralPath $plugin -File -Recurse -Force | ForEach-Object {
        [IO.File]::WriteAllText($_.FullName, [IO.File]::ReadAllText($_.FullName).ReplaceLineEndings("`n"))
    }

    dotnet publish src/App/App.csproj @build @Properties -p:PublishSingleFile=false -p:PublishTrimmed=false -o $Out
    if ($LASTEXITCODE -ne 0) { throw 'App publish failed.' }

    # Every hook starts the CLI anew, and listeners can run for days.
    $bin = Join-Path $plugin 'bin'
    dotnet publish src/Cli/Cli.csproj @build @Properties -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=true -p:PublishReadyToRun=true -o $bin
    if ($LASTEXITCODE -ne 0) { throw 'CLI publish failed.' }
    $cli = @(Get-ChildItem -LiteralPath $bin -Force)
    if ($cli.Count -ne 1 -or $cli[0].PSIsContainer -or $cli[0].Name -cne 'pullping.exe') {
        throw 'The plugin bin folder must contain only pullping.exe.'
    }
} finally {
    Pop-Location
    if ([IO.Directory]::Exists($work)) { [IO.Directory]::Delete($work, $true) }
}

Get-ChildItem -LiteralPath $Out -Filter '*.pdb' -File -Recurse | Remove-Item -Force
