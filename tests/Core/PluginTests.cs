using System.Diagnostics;

namespace PullPing.Tests;

/// <summary>
/// Compares the Windows Claude Code plugin with the Mac plugin's hooks, monitor and skill.
/// </summary>
public sealed class PluginTests
{
    private const string MacRepo = "https://github.com/roypadina/PullPing";
    private const string WindowsRepo = "https://github.com/roypadina/PullPing-Windows";

    private static string Mac(params string[] name) => File.ReadAllText(RepoPaths.Mac(["plugin", "pullping", .. name])).ReplaceLineEndings("\n");
    private static string Pc(params string[] name) => File.ReadAllText(RepoPaths.Windows(["plugin", .. name])).ReplaceLineEndings("\n");

    /// <summary>The hooks start the program itself, without a shell: that is the only difference.</summary>
    [Fact]
    public void HooksAreTheMacsInExecForm()
    {
        const string program = "${CLAUDE_PLUGIN_ROOT}/bin/pullping";
        var (mac, pc) = (Json.Object(Json.Parse(Mac("hooks", "hooks.json"))), Json.Object(Json.Parse(Pc("hooks", "hooks.json"))));
        var count = 0;
        foreach (var hook in pc["hooks"]!.AsObject().SelectMany(x => x.Value!.AsArray()).SelectMany(x => x!["hooks"]!.AsArray()).Select(x => x!.AsObject()))
        {
            Assert.Equal(program, Json.AsText(hook["command"]));
            var args = Json.Texts(hook["args"]);
            Assert.Equal(["live", "hook"], args.Take(2));
            // What the program answers to: an unknown name would be silent.
            Assert.Contains(args[2], new[] { "session-start", "stop", "ask-open", "ask-closed", "session-end" });
            hook["command"] = $"\"{program}\" {string.Join(" ", args)}";
            hook.Remove("args");
            count++;
        }
        Assert.Equal(6, count);
        Assert.Equal(Json.Write(mac, JsonStyle.Pretties), Json.Write(pc, JsonStyle.Pretties));
    }

    [Fact]
    public void MonitorAndNameAreTheMacs()
    {
        Assert.Equal(Mac("monitors", "monitors.json"), Pc("monitors", "monitors.json"));
        var manifest = Mac(".claude-plugin", "plugin.json")
            .Replace($"\"homepage\": \"{MacRepo}\"", $"\"homepage\": \"{WindowsRepo}\"", StringComparison.Ordinal);
        Assert.Equal(manifest, Pc(".claude-plugin", "plugin.json"));
    }

    [Fact]
    public void TheSkillKeepsTheMacInstructionsAndDocumentsWindowsSettings()
    {
        var skill = Mac("skills", "pullping", "SKILL.md")
            .Replace($"[PullPing]({MacRepo})", $"[PullPing]({WindowsRepo})", StringComparison.Ordinal);
        var (mac, pc) = (Text.Lines(skill), Text.Lines(Pc("skills", "pullping", "SKILL.md")));
        Assert.Collection(mac.Except(pc),
            x => Assert.StartsWith("- Told that the PullPing monitor stopped:", x, StringComparison.Ordinal),
            x => Assert.StartsWith("- `import` applies the whole file or nothing;", x, StringComparison.Ordinal));
        Assert.Collection(pc.Except(mac),
            x => Assert.Contains("$env:CLAUDE_CODE_SESSION_ID", x, StringComparison.Ordinal),
            x => Assert.StartsWith("- Told that the PullPing monitor stopped: run `pullping live status` first.", x, StringComparison.Ordinal),
            x => Assert.Equal("On Windows, changes to `app.usageData`, `app.updateChecks` and `app.updateInstall`", x),
            x => Assert.Equal("wait until the next start when the app is closed. Reads show the latest queued choice.", x),
            x => Assert.StartsWith("Windows PowerShell 5.1 needs stop-parsing", x, StringComparison.Ordinal),
            x => Assert.Equal("```powershell", x),
            x => Assert.StartsWith("pullping --% settings set updateKindsByRepo", x, StringComparison.Ordinal),
            x =>
            {
                Assert.Contains("Ask before changing `app.usageData`, `app.updateChecks` or `app.updateInstall`.", x, StringComparison.Ordinal);
                Assert.Contains("export and import skip `app.usageData`", x, StringComparison.Ordinal);
            });
        Assert.DoesNotContain("Mac", string.Join("\n", pc).Replace("macOS", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    /// <summary>The Mac's shell script has no place here: the packaging step puts the program into `bin`.</summary>
    [Fact]
    public void ItHoldsNoProgramOfItsOwn()
    {
        Assert.True(Directory.Exists(RepoPaths.Windows("plugin")));
        Assert.False(Directory.Exists(RepoPaths.Windows("plugin", "bin")));
    }

    [Fact]
    public void ThePackageHasAMarketplaceThatFindsThePlugin()
    {
        using var folder = new TestFolder();
        var result = Publish(folder);
        Assert.True(result.Status == 0, result.Error);
        const string marketFolder = "claude-marketplace";
        var market = Json.Object(Json.Parse(folder.Text("program", marketFolder, ".claude-plugin", "marketplace.json")));
        var plugin = Assert.Single(market.Need("plugins", Json.Array))!.AsObject();
        Assert.Equal(("pullping", "pullping", "./plugin"), (Json.AsText(market["name"]), Json.AsText(plugin["name"]), Json.AsText(plugin["source"])));
        foreach (var file in new[] { ".claude-plugin/plugin.json", "hooks/hooks.json", "monitors/monitors.json", "skills/pullping/SKILL.md" })
            Assert.True(folder.Has("program", marketFolder, "plugin", file), file);

        var bin = folder["program", marketFolder, "plugin", "bin"];
        Assert.Equal(Path.Combine(bin, "pullping.exe"), Assert.Single(Directory.EnumerateFileSystemEntries(bin)));
        Assert.Empty(Directory.EnumerateFiles(folder["program"], "*.pdb", SearchOption.AllDirectories));
    }

    [Fact]
    public void PublishRejectsExtraFilesBesideTheCommand()
    {
        using var folder = new TestFolder();
        var result = Publish(folder, extraCliFile: true);
        Assert.NotEqual(0, result.Status);
        Assert.Contains("The plugin bin folder must contain only pullping.exe.", result.Error);
    }

    // Run the real packaging script with stand-ins for the compiler outputs.
    internal static (int Status, string Output, string Error) Publish(TestFolder folder, string? version = null, bool extraCliFile = false)
    {
        var script = folder.Write("""
            param($Publish, $Out, $Version, [switch]$ExtraCliFile)
            $ErrorActionPreference = 'Stop'
            function dotnet {
                $target = $args[1]
                $output = $args[-1]
                $versionArg = $args | Where-Object { $_ -clike '-p:Version=*' }
                "version:$($versionArg -creplace '^-p:Version=', '')"
                New-Item -ItemType Directory -Path $output -Force | Out-Null
                switch ($target) {
                    'src/App/App.csproj' {
                        if ($args -cnotcontains 'PublishSingleFile=false') { throw 'Expected a multi-file app.' }
                        foreach ($name in 'PullPingApp.exe', 'PullPingApp.dll', 'PullPingApp.pdb') {
                            [IO.File]::WriteAllText((Join-Path $output $name), '')
                        }
                    }
                    'src/Cli/Cli.csproj' {
                        foreach ($flag in 'PublishSingleFile=true', 'PublishTrimmed=true', 'PublishReadyToRun=true') {
                            if ($args -cnotcontains $flag) { throw "Expected $flag for the CLI." }
                        }
                        [IO.File]::WriteAllText((Join-Path $output 'pullping.exe'), '')
                        if ($ExtraCliFile) { [IO.File]::WriteAllText((Join-Path $output 'extra.dll'), '') }
                    }
                    default { throw "Unexpected project: $target" }
                }
                $global:LASTEXITCODE = 0
            }
            $options = @{ Out = $Out }
            if ($Version) { $options.Version = $Version }
            & $Publish @options
            """, "publish-test.ps1");
        var start = new ProcessStartInfo("pwsh", ["-NoProfile", "-NonInteractive", "-File", script,
            "-Publish", RepoPaths.Windows("publish.ps1"), "-Out", folder["program"]])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = folder.Path,
        };
        if (version is not null)
        {
            start.ArgumentList.Add("-Version");
            start.ArgumentList.Add(version);
        }
        if (extraCliFile) start.ArgumentList.Add("-ExtraCliFile");
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output, error.GetAwaiter().GetResult());
    }
}
