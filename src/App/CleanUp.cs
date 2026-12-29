using System.ComponentModel;
using System.IO;
using System.Security;
using PadinaKit;

namespace PullPing.App;

/// <summary>`--cleanup`, for the uninstaller: undoes what the app set up outside its own folders. Accounts, rules and history are the user's and stay.</summary>
internal static class CleanUp
{
    /// <summary>0, or 1 when an entry in Windows could not be removed: the uninstaller then says so and can be tried again.</summary>
    internal static int Run()
    {
        if (!AppHost.IsOwnCopy) return 0;  // a test folder set up nothing
        List<string> left = [];
        void Attempt(string part, Action action)
        {
            try { action(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException or Win32Exception)
            {
                EventLog.Error("app", $"cleanup: {part}", e);
                left.Add($"PullPing could not remove this: {part}. {e.Message}");
            }
        }

        var exe = Environment.ProcessPath!;
        // The plugin first: it needs the folder it came from. The uninstaller waits a minute in all, and never fails for a Claude Code that does not answer.
        if (AgentSetup.BundledPlugin() is { } plugin)
        {
            try { AgentSetup.RemoveOwnPlugin(plugin, AgentSetup.QuietClaude(Paths.Environment, timeout: 10)); }
            catch (AutomationCLI.Failure e) { EventLog.Error("app", "cleanup: the Claude Code plugin stays", e); }
        }
        Attempt("start with Windows", () =>
        {
            var start = new SignInStart(Program.Name, exe, Program.Background);
            if (start.State != SignInState.Off) start.TurnOff();  // an entry for a copy in another folder is that copy's
        });
        Attempt("links", () => LinkHandler.Unregister(exe));
        Attempt("PATH", () =>
        {
            // The folder this copy added, also when the command in it is gone. Another copy's stays.
            var kept = KitParts.Kept();
            if ((UserPath.Tools ?? kept.Text(KitParts.PathKey)) is not { } tools || !UserPath.IsIn(tools, Path.GetDirectoryName(AppHome.Resolved(exe))!)) return;
            UserPath.Remove(tools);
            kept.Remove(KitParts.PathKey);  // a new install adds it again
        });
        if (left.Count == 0) return 0;
        // The uninstaller shows it to the user.
        try { File.WriteAllLines(Path.Combine(AppHome.Folder, "uninstall-problem.txt"), left); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { EventLog.Error("app", "cleanup: the reason was not saved", e); }
        return 1;
    }
}
