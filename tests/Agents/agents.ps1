#Requires -Version 7.2
param([switch]$OutsideCi)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

# Everything this check starts goes through here first, also when someone runs only a copy of its functions.
# Such a copy once ran on a Mac, found the real app's `pullping` on PATH and wrote test data into it.
function Assert-TestHome {
    if (-not $IsWindows) { throw 'REFUSED: this check runs only on Windows.' }
    if ($env:CI -ne 'true' -and -not $OutsideCi) { throw 'REFUSED: this check runs in CI. On a test PC, never your own, add -OutsideCi.' }
    foreach ($name in 'PULLPING_HOME', 'PULLPING_LIVE_DIR') {
        $folder = [Environment]::GetEnvironmentVariable($name)
        if (-not $scratch -or -not $folder -or -not $folder.StartsWith($scratch + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw "REFUSED: $name must be a made-up folder of this check, not '$folder'."
        }
    }
}

function Start-Native($program, [string[]]$arguments, [switch]$keepInput, $workingDirectory = $scratch) {
    Assert-TestHome
    $info = [Diagnostics.ProcessStartInfo]::new($program)
    $info.UseShellExecute = $false
    $info.WorkingDirectory = $workingDirectory
    $info.RedirectStandardInput = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.StandardOutputEncoding = [Text.Encoding]::UTF8
    $info.StandardErrorEncoding = [Text.Encoding]::UTF8
    foreach ($argument in $arguments) { $info.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($info)
    if (-not $keepInput) { $process.StandardInput.Close() }
    @{
        Process = $process
        Out = $process.StandardOutput.ReadToEndAsync()
        Err = $process.StandardError.ReadToEndAsync()
    }
}

function Finish-Native($run, [int]$seconds = 60) {
    try {
        if (-not $run.Process.WaitForExit($seconds * 1000)) {
            $run.Process.Kill($true)
            throw "Timed out waiting for $($run.Process.StartInfo.FileName)"
        }
        if (-not [Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]@($run.Out, $run.Err), 5000)) {
            throw "Output did not close after $($run.Process.StartInfo.FileName) ended"
        }
        $output = $run.Out.Result.TrimEnd()
        $errors = $run.Err.Result.TrimEnd()
        if ($run.Process.ExitCode -ne 0) {
            throw "$($run.Process.StartInfo.FileName) exited $($run.Process.ExitCode): $output $errors"
        }
        $output
    } finally {
        $run.Process.Dispose()
    }
}

function Invoke-Native($program, [string[]]$arguments, $workingDirectory = $scratch) {
    Finish-Native (Start-Native $program $arguments -workingDirectory $workingDirectory)
}

function Publish-PullPing {
    $output = [Collections.Generic.List[string]]::new()
    try {
        & (Join-Path $repo 'publish.ps1') -Out $programFolder 2>&1 | ForEach-Object { $output.Add([string]$_) }
    } catch {
        throw "Publish failed: $_ $($output -join [Environment]::NewLine)"
    }
    if (-not (Test-Path -LiteralPath $cli -PathType Leaf)) { throw "Publish did not produce pullping.exe: $output" }
    Write-Host 'ok: published PullPing to a folder with spaces'
}

function Install-Agents {
    $output = & npm.cmd install -g --prefix $prefix '@anthropic-ai/claude-code@2.1.358' '@openai/codex@0.180.0' 2>&1
    if ($LASTEXITCODE -ne 0) { throw "npm install exited $($LASTEXITCODE): $output" }
    Write-Host 'ok: installed pinned Claude Code and Codex into a temporary npm prefix'
}

function Npm-Entry($package, $name) {
    $folder = Join-Path $prefix "node_modules/$package"
    $manifest = Get-Content -LiteralPath (Join-Path $folder 'package.json') -Raw | ConvertFrom-Json
    $entry = Join-Path $folder $manifest.bin.$name
    if (-not (Test-Path -LiteralPath $entry -PathType Leaf)) { throw "$package has no $name entry at $entry" }
    if ($entry.EndsWith('.exe', [StringComparison]::OrdinalIgnoreCase)) { return ,@($entry) }
    return ,@($node, $entry)
}

function Test-AgentVersion($entry, $name, $version) {
    $output = Invoke-Native $entry[0] (@($entry | Select-Object -Skip 1) + '--version')
    if ($output -notmatch [regex]::Escape($version)) { throw "Expected $name $version, got: $output" }
    Write-Host "ok: $name $version starts"
}

function Test-CodexMcp {
    $output = Invoke-Native $codex[0] (@($codex | Select-Object -Skip 1) + @('mcp', 'list'))
    if ($output -notmatch 'No MCP servers configured') { throw "Expected an empty Codex MCP list, got: $output" }
    Write-Host 'ok: Codex reads the temporary MCP configuration'
}

function Test-Shell($name, $program, $arguments, $repoName, $textField) {
    $output = Invoke-Native $program $arguments
    $sections = $output -split '(?m)^SETTINGS\r?$', 2
    if ($sections.Count -ne 2) { throw "$name returned: $output" }
    $rule = $sections[0] | ConvertFrom-Json
    $settings = $sections[1] | ConvertFrom-Json
    if ($rule.$textField -cne $sample -or @($settings.$repoName).Count -ne 1 -or $settings.$repoName[0] -cne 'merged') {
        throw "$name changed text or JSON: $output"
    }
    Write-Host "ok: $name round-trips text and JSON and returns exit codes 0, 1 and 2"
}

function Test-WindowsPowerShell {
    # 5.1 drops embedded native double quotes. Read the UTF-8 text from a file and
    # use --% with Windows argv escaping for the JSON that must be an argument.
    Write-Script 'windows-powershell.ps1' @'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$added = pullping rule add --name 'Windows PowerShell fixture' --on merged --prompt-file "$PSScriptRoot\shell-text.txt"
if ($LASTEXITCODE -ne 0) { throw $added }
$id = ($added -split ' ')[2].TrimEnd(':')
pullping rule show $id --json
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$merged = pullping --% settings set updateKindsByRepo "{\"octo-org/legacy\":[\"merged\"]}" --merge
if ($LASTEXITCODE -ne 0) { throw $merged }
'@ -shellTail $powerShellTail
    Test-Shell 'Windows PowerShell 5.1' $windowsPowerShell @('-NoProfile', '-NonInteractive', '-File', 'windows-powershell.ps1') 'octo-org/legacy' 'prompt'
}

function Test-PowerShell {
    Write-Script 'powershell.ps1' @'
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$added = pullping rule add --name 'Two  "double" and ''single'' & % $ שלום' --on merged
if ($LASTEXITCODE -ne 0) { throw $added }
$id = ($added -split ' ')[2].TrimEnd(':')
pullping rule show $id --json
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$merged = pullping settings set updateKindsByRepo '{"octo-org/powershell":["merged"]}' --merge
if ($LASTEXITCODE -ne 0) { throw $merged }
'@ -shellTail $powerShellTail
    Test-Shell 'PowerShell 7' $pwsh @('-NoProfile', '-NonInteractive', '-File', 'powershell.ps1') 'octo-org/powershell' 'name'
}

function Test-Cmd {
    Write-Script 'cmd-shell.cmd' @'
@echo off
chcp 65001 >nul
pullping rule add --name "Two  \"double\" and 'single' & %% $ שלום" --on merged > cmd-rule.txt
if not "%errorlevel%"=="0" exit /b %errorlevel%
for /f "usebackq tokens=3" %%i in ("cmd-rule.txt") do set "rule=%%i"
pullping rule show %rule:~0,-1% --json
if not "%errorlevel%"=="0" exit /b %errorlevel%
pullping settings set updateKindsByRepo "{\"octo-org/cmd\":[\"merged\"]}" --merge >nul
if not "%errorlevel%"=="0" exit /b %errorlevel%
pullping settings get missingSetting >nul 2>nul
if not "%errorlevel%"=="1" exit /b 90
pullping settings get >nul 2>nul
if not "%errorlevel%"=="2" exit /b 91
echo SETTINGS
pullping settings get updateKindsByRepo --json
exit /b %errorlevel%
'@ -crlf
    Test-Shell 'cmd.exe' $cmd @('/d', '/s', '/c', 'cmd-shell.cmd') 'octo-org/cmd' 'name'
}

function Test-GitBash {
    Write-Script 'git-bash.sh' @'
set -e
added=$(pullping rule add --name 'Two  "double" and '\''single'\'' & % $ שלום' --on merged)
IFS=' :' read -r _ _ rule _ <<< "$added"
pullping rule show "$rule" --json
pullping settings set updateKindsByRepo '{"octo-org/bash":["merged"]}' --merge >/dev/null
status=0
pullping settings get missingSetting >/dev/null 2>&1 || status=$?
test "$status" = 1
status=0
pullping settings get >/dev/null 2>&1 || status=$?
test "$status" = 2
echo SETTINGS
pullping settings get updateKindsByRepo --json
'@
    Test-Shell 'Git Bash' $bash @('--noprofile', '--norc', 'git-bash.sh') 'octo-org/bash' 'name'
}

function Write-Script($name, $content, $shellTail = '', [switch]$crlf) {
    $lines = ($content + [Environment]::NewLine + $shellTail).ReplaceLineEndings($(if ($crlf) { [string][char]13 + [char]10 } else { [string][char]10 }))
    [IO.File]::WriteAllText((Join-Path $scratch $name), $lines, [Text.UTF8Encoding]::new($name -eq 'windows-powershell.ps1'))
}

function Invoke-Claude([string[]]$arguments) {
    Invoke-Native $claude[0] (@($claude | Select-Object -Skip 1) + $arguments)
}

function Install-Plugin {
    $output = Invoke-Claude @('plugin', 'validate', $bundled)
    if ($output -notmatch 'valid') { throw "Plugin validation returned: $output" }
    Write-Host 'ok: Claude Code validates the bundled plugin'
    $output = Invoke-Native $cli @('setup', 'install', '--claude') $setupProject
    $script:installedBySetup = $true
    $entries = Invoke-Claude @('plugin', 'list', '--json') | ConvertFrom-Json
    $plugin = @($entries | Where-Object { $_.id -ceq 'pullping@pullping' -and $_.scope -ceq 'user' })
    if ($plugin.Count -ne 1) { throw "Plugin was not installed: $output $($entries | ConvertTo-Json -Depth 10 -Compress)" }
    Write-Host 'ok: PullPing setup installed the plugin for the npm Claude Code'
    $details = Invoke-Claude @('plugin', 'details', 'pullping@pullping')
    if ($details -notmatch 'pullping' -or $details -match 'not found|not installed') { throw "Plugin details returned: $details" }
    Write-Host 'ok: Claude Code describes the installed plugin'

    $installed = $plugin[0].installPath
    if (-not $installed) {
        $record = Get-Content -LiteralPath (Join-Path $env:CLAUDE_CONFIG_DIR 'plugins/installed_plugins.json') -Raw | ConvertFrom-Json
        $installed = ($record.plugins.'pullping@pullping' | Where-Object { $_.scope -ceq 'user' }).installPath
    }
    if (-not $installed -or -not (Test-Path -LiteralPath (Join-Path $installed 'bin/pullping.exe') -PathType Leaf)) {
        throw "The installed plugin has no pullping.exe at $installed"
    }
    $installed
}

function Test-InstalledHooks {
    # The Node stand-in is the parent of each hook, as Claude Code would be. Hooks start
    # from the manifest's executable and arguments, with a JSON payload on stdin.
    $output = Invoke-Native $node @($standIn, 'hooks')
    if (@($output -split '\r?\n' | Where-Object { $_ -like 'ok: hook *' }).Count -lt 6) { throw "Hook checks returned: $output" }
    Write-Host $output
}

function Test-InstalledMonitor {
    $run = Start-Native $node @($standIn, 'monitor', $bash) -keepInput
    $holder = $run.Process.Id
    try {
        $until = [Diagnostics.Stopwatch]::StartNew()
        do {
            if ($run.Process.HasExited) { throw "Monitor parent ended: $($run.Out.Result) $($run.Err.Result)" }
            $output = Invoke-Native $cli @('live', 'status', '--session', 'monitor-fixture', '--json')
            $status = $output | ConvertFrom-Json
            if ($status.state -eq 'connected') { break }
            Start-Sleep -Milliseconds 300
        } while ($until.Elapsed.TotalSeconds -lt 30)
        if ($status.state -ne 'connected' -or $status.pid -ne $holder) { throw "Monitor did not connect: $output" }
        Write-Host 'ok: the installed monitor starts under Git Bash and live status sees it'

        $output = Invoke-Native $cli @('live', 'test', '--session', 'monitor-fixture', '--text', 'monitor received this')
        if ($output -cne 'delivered') { throw "Live test returned: $output" }
        $lineFile = Join-Path $scratch 'monitor-output.txt'
        $until.Restart()
        do {
            $line = [string](Get-Content -LiteralPath $lineFile -Raw)
            if ($line.Trim() -ceq 'monitor received this') { break }
            Start-Sleep -Milliseconds 100
        } while ($until.Elapsed.TotalSeconds -lt 10)
        if ($line.Trim() -cne 'monitor received this') { throw "Monitor output was: $line" }
        Write-Host 'ok: live test delivers a line to the installed monitor'

        $listenerFile = Join-Path $env:PULLPING_LIVE_DIR "agents/$holder.listener.json"
        $listenerId = (Get-Content -LiteralPath $listenerFile -Raw | ConvertFrom-Json).pid
        $listener = [Diagnostics.Process]::GetProcessById($listenerId)
        try {
            $null = $listener.Handle
            $run.Process.StandardInput.Close()
            if (-not $run.Process.WaitForExit(5000)) { throw 'The stand-in parent did not end' }
            if (-not $listener.WaitForExit(10000)) {
                $listener.Kill()
                throw "The monitor stayed alive after its parent ended: $listenerId"
            }
            if ($listener.ExitCode -ne 0) { throw "Monitor exited $($listener.ExitCode): $(Get-Content -LiteralPath (Join-Path $scratch 'monitor-error.txt') -Raw)" }
        } finally {
            $listener.Dispose()
        }
        Write-Host 'ok: the installed monitor exits when its parent ends'
    } finally {
        if (-not $run.Process.HasExited) { $run.Process.Kill($true) }
        $run.Process.Dispose()
    }
}

function Uninstall-Plugin {
    $output = Invoke-Native $cli @('setup', 'uninstall', '--claude') $setupProject
    $entries = Invoke-Claude @('plugin', 'list', '--json') | ConvertFrom-Json
    if ($entries | Where-Object { $_.id -ceq 'pullping@pullping' }) { throw "Plugin stayed installed: $output" }
    $markets = Invoke-Claude @('plugin', 'marketplace', 'list', '--json') | ConvertFrom-Json
    if ($markets | Where-Object { $_.name -ceq 'pullping' }) { throw "Marketplace stayed installed: $output" }
    Write-Host 'ok: PullPing setup uninstalled the Claude Code plugin'
}

if (-not $env:RUNNER_TEMP) { throw 'Set RUNNER_TEMP to a temporary folder before running this check.' }
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$scratch = Join-Path $env:RUNNER_TEMP "PullPing agents $([guid]::NewGuid().ToString('N'))"
$programFolder = Join-Path $scratch 'published program'
$prefix = Join-Path $scratch 'npm tools'
$setupProject = Join-Path $scratch 'fixture project'
$bundled = Join-Path $programFolder 'claude-marketplace/plugin'
$cli = Join-Path $bundled 'bin/pullping.exe'
$env:PULLPING_HOME = Join-Path $scratch 'app home'
$env:PULLPING_LIVE_DIR = Join-Path $env:PULLPING_HOME 'live'
Assert-TestHome
$env:CLAUDE_CONFIG_DIR = Join-Path $scratch 'claude config'
$env:CODEX_HOME = Join-Path $scratch 'codex config'
$env:DISABLE_AUTOUPDATER = '1'
$env:DISABLE_UPDATES = '1'
$env:CLAUDE_CODE_SESSION_ID = $null
$env:CODEX_THREAD_ID = $null
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = Join-Path $scratch 'dotnet bundles'
$node = (Get-Command node.exe -CommandType Application | Select-Object -First 1).Source
$git = (Get-Command git.exe -CommandType Application | Select-Object -First 1).Source
$gitFolder = Split-Path $git
$bash = @('bash.exe', '../bin/bash.exe', '../../bin/bash.exe') |
    ForEach-Object { Join-Path $gitFolder $_ } |
    Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (-not $bash) { throw "No Git Bash beside $git" }
$bash = (Resolve-Path -LiteralPath $bash).Path
$env:CLAUDE_CODE_GIT_BASH_PATH = $bash
$pwsh = Join-Path $PSHOME 'pwsh.exe'
$windowsPowerShell = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'
$cmd = Join-Path $env:SystemRoot 'System32/cmd.exe'
$sample = 'Two  "double" and ''single'' & % $ שלום'
$powerShellTail = @'
pullping settings get missingSetting 2>$null
if ($LASTEXITCODE -ne 1) { throw "Expected exit 1, got $LASTEXITCODE" }
pullping settings get 2>$null
if ($LASTEXITCODE -ne 2) { throw "Expected exit 2, got $LASTEXITCODE" }
Write-Output 'SETTINGS'
pullping settings get updateKindsByRepo --json
exit $LASTEXITCODE
'@

New-Item -ItemType Directory -Path $scratch, $setupProject, $env:CLAUDE_CONFIG_DIR, $env:CODEX_HOME, $env:PULLPING_HOME | Out-Null
Publish-PullPing
Install-Agents
$claude = Npm-Entry '@anthropic-ai/claude-code' 'claude'
$codex = Npm-Entry '@openai/codex' 'codex'
# Agent discovery looks for executables before npm shims. Keep global agent programs out of the test.
$env:Path = [string]::Join(';', @((Split-Path $cli), $prefix, (Split-Path $node), (Split-Path $git), "$env:SystemRoot\System32", $env:SystemRoot))
Test-AgentVersion $claude 'Claude Code' '2.1.358'
Test-AgentVersion $codex 'Codex' '0.180.0'
Test-CodexMcp
[IO.File]::WriteAllText((Join-Path $scratch 'shell-text.txt'), $sample)
Test-WindowsPowerShell
Test-PowerShell
Test-Cmd
Test-GitBash

$standIn = Join-Path (New-Item -ItemType Directory -Path (Join-Path $scratch 'stand-in/@anthropic-ai/claude-code')) 'fixture.cjs'
[IO.File]::WriteAllText($standIn, @'
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { spawn, spawnSync } = require('node:child_process');
const root = process.env.CLAUDE_PLUGIN_ROOT;
const agentFile = path.join(process.env.PULLPING_LIVE_DIR, 'agents', process.pid + '.json');
const read = (...parts) => JSON.parse(fs.readFileSync(path.join(...parts), 'utf8'));

if (process.argv[2] === 'hooks') {
    const events = read(root, 'hooks', 'hooks.json').hooks;
    const expected = ['SessionStart', 'Stop', 'PreToolUse', 'PostToolUse', 'PostToolUseFailure', 'SessionEnd'];
    assert.deepEqual(Object.keys(events).sort(), [...expected].sort());
    for (const event of expected) {
        // Change the session on each event to tell a fresh registration from a hook that did nothing.
        const session = event === 'SessionEnd' ? 'hook-PostToolUseFailure' : 'hook-' + event;
        for (const group of events[event]) {
            for (const hook of group.hooks) {
                const exe = hook.command.replace('$' + '{CLAUDE_PLUGIN_ROOT}', root) + '.exe';
                const input = JSON.stringify({
                    session_id: session, cwd: process.cwd(), hook_event_name: event,
                    tool_name: 'AskUserQuestion', transcript_path: path.resolve('fixture.jsonl'), source: 'startup'
                });
                const result = spawnSync(exe, hook.args, { input, encoding: 'utf8', timeout: 10000 });
                assert.equal(result.status, 0, JSON.stringify(result));
                if (event === 'SessionEnd') {
                    assert.equal(fs.existsSync(agentFile), false);
                } else {
                    const agent = read(agentFile);
                    assert.equal(agent.conversation, session);
                    assert.equal(agent.asking, event === 'PreToolUse');
                    assert.ok(agent.pluginVersion, JSON.stringify(agent));
                }
                if (result.stdout.trim()) JSON.parse(result.stdout);
                console.log('ok: hook ' + event);
            }
        }
    }
} else {
    const monitors = read(root, 'monitors', 'monitors.json');
    assert.equal(monitors.length, 1);
    assert.equal(monitors[0].name, 'pullping-events');
    const env = {
        ...process.env, CLAUDE_PLUGIN_ROOT: root.replaceAll('\\', '/'),
        CLAUDE_CODE_SESSION_ID: 'monitor-fixture', CODEX_THREAD_ID: ''
    };
    const monitor = spawn(process.argv[3], ['--noprofile', '--norc', '-c', monitors[0].command],
        { env, stdio: ['ignore', fs.openSync('monitor-output.txt', 'w'), fs.openSync('monitor-error.txt', 'w')] });
    monitor.on('error', error => { throw error; });
    monitor.on('exit', code => { throw new Error('Monitor ended early: ' + code + ' ' + fs.readFileSync('monitor-error.txt', 'utf8')); });
    process.stdin.resume();
    process.stdin.on('end', () => process.exit(0));
}
'@)
$script:installedBySetup = $false
try {
    $env:CLAUDE_PLUGIN_ROOT = Install-Plugin
    Test-InstalledHooks
    Test-InstalledMonitor
} finally {
    if ($script:installedBySetup) { Uninstall-Plugin }
}
