using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PullPing.Tests;

/// <summary>The real Windows Terminal: a new window opens minimized and the focus stays where it is.</summary>
public sealed class QuietTerminalTests
{
    [Fact]
    public async Task WindowsTerminalOpensWithoutShowing()
    {
        var found = AgentProgram.Locate("wt.exe", Paths.Environment) ?? Path(@"Microsoft\WindowsApps\wt.exe");
        Assert.SkipWhen(found is null, "Windows Terminal is not on this PC");
        var before = Terminals();
        var focus = GetForegroundWindow();
        using var folder = new TestFolder();
        using var starter = StartedProgram.Start([found!, "-w", "new", "new-tab", "--title", "quiet-test", "cmd.exe", "/c", "ping -n 15 127.0.0.1 >nul"], folder.Path, Paths.Environment, keep: true);

        nint window = 0;
        for (var clock = Stopwatch.StartNew(); window == 0 && clock.Elapsed < TimeSpan.FromSeconds(12); await Task.Delay(50, TestContext.Current.CancellationToken))
            window = Terminals().Except(before).FirstOrDefault();
        Assert.True(window != 0, "no window of Windows Terminal came");
        for (var i = 0; i < 20; i++)
        {
            Assert.True(IsIconic(window) || !IsWindowVisible(window), "it shows");
            Assert.NotEqual(window, GetForegroundWindow());
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
        Assert.True(IsIconic(window), "it never came to the taskbar");
        Assert.Equal(focus, GetForegroundWindow());
        PostMessage(window, 0x0010, 0, 0);  // WM_CLOSE

        static string? Path(string tail) => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), tail) is var path && File.Exists(path) ? path : null;
    }

    private static HashSet<nint> Terminals()
    {
        HashSet<nint> found = [];
        EnumWindows((window, _) =>
        {
            var name = new StringBuilder(64);
            _ = GetClassName(window, name, name.Capacity);
            if (name.ToString() == "CASCADIA_HOSTING_WINDOW_CLASS") found.Add(window);
            return true;
        }, 0);
        return found;
    }

    private delegate bool Each(nint window, nint data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Each each, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder name, int length);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);
}
