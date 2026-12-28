using Microsoft.Win32;
using PadinaKit;
using PullPing.App;

namespace PullPing.Tests;

/// <summary>What the setup, Windows and a web page may start the app with, and what the app leaves in the user's registry.</summary>
public sealed class StartTests : IDisposable
{
    private readonly string name = $@"Software\PullPing-test-{Guid.NewGuid():N}";
    private readonly RegistryKey root;

    public StartTests() => root = Registry.CurrentUser.CreateSubKey(name);

    public void Dispose()
    {
        root.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(name, throwOnMissingSubKey: false);
    }

    [Fact]
    public void KnownWordsAreHandedOnAndNothingElse()
    {
        foreach (var word in new[] { "--quit", "--background", "--install-update", "pullping://refresh" }) Assert.Equal(word, Program.Message([word]));
        Assert.Equal("--updated-from 0.18.0", Program.Message(["--updated-from", "0.18.0"]));
        Assert.Equal("--updated-from 0.18.0 --background", Program.Message(["--updated-from", "0.18.0", "--background"]));
        Assert.Equal("--update-failed 0.19.0", Program.Message(["--update-failed", "0.19.0"]));
        foreach (var args in new string[][] { [], ["--what"], ["--updated-from"], ["--updated-from", "new"], ["--updated-from", "0.18.0", "--quit"], ["--quit", "now"] })
            Assert.Equal("", Program.Message(args));
    }

    /// <summary>A quote in a link from a web page makes more arguments of it.</summary>
    [Fact]
    public void ALinkBringsNoOrders()
    {
        foreach (var args in new string[][] { ["pullping://open", "--quit"], ["pullping://open", "--update-failed", "0.19.0"], ["pullping://open", "--cleanup"] })
            Assert.Equal("", Program.Message(args));
        Assert.Null(Program.Outcome("pullping://open --update-failed 0.19.0"));
    }

    [Fact]
    public void TheSetupsNewsIsReadBack()
    {
        Assert.Equal(new UpdateOutcome("0.18.0", Failed: false), Program.Outcome("--updated-from 0.18.0 --background"));
        Assert.Equal(new UpdateOutcome("0.19.0", Failed: true), Program.Outcome("--update-failed 0.19.0"));
        foreach (var text in new[] { "", "--quit", "--background", "--updated-from", "--updated-from new", "--updated-from 0.18.0 and more" }) Assert.Null(Program.Outcome(text));
        Assert.True(Program.IsSilent("--background"));
        Assert.True(Program.IsSilent("--updated-from 0.18.0 --background"));
        Assert.False(Program.IsSilent("--updated-from 0.18.0"));
        Assert.False(Program.IsSilent(""));
    }

    private const string Tools = @"C:\Users\me\AppData\Local\Programs\PullPing\claude-marketplace\plugin\bin";

    private void SetPath(string value, RegistryValueKind kind) { using var key = root.CreateSubKey("Environment"); key.SetValue("Path", value, kind); }
    private (string? Value, RegistryValueKind? Kind) PathNow()
    {
        using var key = root.OpenSubKey("Environment");
        return key?.GetValue("Path", null, RegistryValueOptions.DoNotExpandEnvironmentNames) is string value ? (value, key.GetValueKind("Path")) : (null, null);
    }

    [Fact]
    public void PathGetsTheFolderOnceAndGivesItBack()
    {
        foreach (var (before, kind) in new[] { (@"%USERPROFILE%\bin;C:\tools", RegistryValueKind.ExpandString), (@"C:\tools", RegistryValueKind.String) })
        {
            SetPath(before, kind);
            UserPath.Add(Tools, root);
            UserPath.Add(Tools.ToUpperInvariant(), root);
            Assert.Equal(($"{before};{Tools}", kind), PathNow());
            UserPath.Remove(Tools, root);
            Assert.Equal((before, kind), PathNow());
            UserPath.Remove(Tools, root);
            Assert.Equal((before, kind), PathNow());
        }
        SetPath(@"C:\tools;", RegistryValueKind.ExpandString);
        UserPath.Add(Tools, root);
        Assert.Equal($@"C:\tools;{Tools};", PathNow().Value);
    }

    [Fact]
    public void PathThatWasNotThereGoesAgain()
    {
        UserPath.Remove(Tools, root);
        UserPath.Add(Tools, root);
        Assert.Equal((Tools, RegistryValueKind.ExpandString), PathNow());
        UserPath.Remove(Tools, root);
        Assert.Null(PathNow().Value);
    }
}
