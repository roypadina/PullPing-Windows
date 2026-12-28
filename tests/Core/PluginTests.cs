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
    public void TheSkillIsTheMacsButForWindowsWords()
    {
        var skill = Mac("skills", "pullping", "SKILL.md")
            .Replace($"[PullPing]({MacRepo})", $"[PullPing]({WindowsRepo})", StringComparison.Ordinal);
        var (mac, pc) = (Text.Lines(skill), Text.Lines(Pc("skills", "pullping", "SKILL.md")));
        Assert.StartsWith("- Told that the PullPing monitor stopped:", Assert.Single(mac.Except(pc)), StringComparison.Ordinal);
        Assert.Collection(pc.Except(mac), x => Assert.Contains("$env:CLAUDE_CODE_SESSION_ID", x, StringComparison.Ordinal),
            x => Assert.StartsWith("- Told that the PullPing monitor stopped: run `pullping live status` first.", x, StringComparison.Ordinal));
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
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the package is made on the Mac");
        using var folder = new TestFolder();
        using var make = Process.Start("/bin/sh", [RepoPaths.Windows("Scripts", "make-plugin.sh"), folder["market"]]);
        make.WaitForExit();
        Assert.Equal(0, make.ExitCode);
        var market = Json.Object(Json.Parse(folder.Text("market", ".claude-plugin", "marketplace.json")));
        var plugin = Assert.Single(market.Need("plugins", Json.Array))!.AsObject();
        Assert.Equal(("pullping", "pullping", "./plugin"), (Json.AsText(market["name"]), Json.AsText(plugin["name"]), Json.AsText(plugin["source"])));
        foreach (var file in new[] { ".claude-plugin/plugin.json", "hooks/hooks.json", "monitors/monitors.json", "skills/pullping/SKILL.md" }) Assert.True(folder.Has("market", "plugin", file), file);
    }
}
