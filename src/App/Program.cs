using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using PadinaKit;

namespace PullPing.App;

internal static class Program
{
    internal const string Quit = "--quit", Background = "--background", CleanUp = "--cleanup", InstallUpdate = "--install-update", Name = "PullPing";
    private const string UpdatedFrom = "--updated-from", UpdateFailed = "--update-failed";

    /// <summary>
    /// `--quit` closes the running copy and `--cleanup` undoes what the app set up in Windows (both for the setup), `--install-update` gets the newest version now,
    /// `--background` is the start at sign-in, a `pullping://` link does what it says, and `--updated-from X` or `--update-failed X` is the setup's news. Anything
    /// else, and nothing, shows the main window: the way in when the tray icon is hidden.
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        if (args is [CleanUp]) return App.CleanUp.Run();
        var message = Message(args);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var host = new AppHost(app, message);
        SingleInstance? claim;
        try { claim = SingleInstance.Claim(InstanceName(), message, text => app.Dispatcher.BeginInvoke(() => host.Receive(text))); }
        catch (TimeoutException)
        {
            // The setup watches these starts and reads the exit code; a box would hold it up.
            if (message != Quit && Outcome(message) is null)
                MessageBox.Show("PullPing is running but does not answer. End it in Task Manager, then start it again.", Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return 1;
        }
        if (claim is null) return 0;
        using (claim)
        {
            if (message == Quit) return 0;
            host.Ending = claim.StopTaking;
            app.Startup += (_, _) => host.Start();
            return app.Run();
        }
    }

    /// <summary>The one line a start hands on: a known word, a link or the setup's news; "" = show the window. A link from a web page can bring more arguments, so the first one decides.</summary>
    internal static string Message(string[] args) => args switch
    {
        [Quit] or [Background] or [InstallUpdate] => args[0],
        [UpdatedFrom or UpdateFailed, _] or [UpdatedFrom or UpdateFailed, _, Background] when UpdateOutcome.From(args) is not null => string.Join(' ', args),
        _ => Links.Of(args) is not null ? args[0] : "",
    };

    /// <summary>What the setup said about the update it just did. Any program of this user can send a text, so it is read again.</summary>
    internal static UpdateOutcome? Outcome(string message) =>
        message.Split(' ') is [UpdatedFrom or UpdateFailed, ..] words && Message(words) == message ? UpdateOutcome.From(words) : null;

    /// <summary>Windows, or an update while nobody was at the PC, started the app: no window comes up.</summary>
    internal static bool IsSilent(string message) => message == Background || (Outcome(message) is not null && message.EndsWith(' ' + Background, StringComparison.Ordinal));

    /// <summary>A copy with a test folder, and the demo, run beside the user's own.</summary>
    private static string InstanceName()
    {
        if (AppHost.IsDemo) return Name + "-demo";
        if (!AppHome.IsTest) return Name;
        var folder = Path.TrimEndingDirectorySeparator(AppHome.Resolved(AppHome.Folder)).ToUpperInvariant();
        return $"{Name}-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder)))[..12]}";
    }
}
