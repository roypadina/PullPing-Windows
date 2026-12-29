using System.Globalization;
using System.Text.Json.Nodes;

namespace PullPing;

/// <summary>
/// A change to tracked state from `pullping pr|repos`, or an app-owned switch (`pullping settings`), which only the app itself does. The app owns state.json in memory and rewrites it whole, so the CLI
/// never writes it: it queues one file per request in `requests`, which the running app applies on its clock and deletes
/// (at the next launch when it is not running).
/// </summary>
/// <param name="Target">`owner/name#n` for an item, `owner/name` for a repository, `on` or `off` for `OpenAtLogin`.</param>
/// <param name="Snooze">`Actions.Snooze`: one of `SnoozeWords`.</param>
internal sealed record StateRequest(StateRequest.Actions Action, string Target, DateTimeOffset At, string? Snooze = null, string By = "", ValueMap<string, bool>? Switches = null)
{
    internal enum Actions { Mute, Unmute, Snooze, Dismiss, Undismiss, Read, MuteRepo, UnmuteRepo, OpenAtLogin, KitSettings }

    /// <summary>`pullping pr snooze` choices, as the pop-up's Snooze menu.</summary>
    internal static readonly ValueList<string> SnoozeWords = ["15m", "1h", "3h", "tomorrow"];

    /// <summary>`PULLPING_REQUESTS=&lt;dir&gt;` points the app and the CLI elsewhere (tests).</summary>
    internal static string DirectoryOf(IReadOnlyDictionary<string, string>? env = null) => Paths.Data(env ?? Paths.Environment, "PULLPING_REQUESTS", "requests");

    internal static StateRequest FromJson(JsonNode? node)
    {
        var o = Json.Object(node);
        // Queued by 0.15.1 or older, where Dismiss was Hide.
        var word = o.Need("action", Json.Text) switch { "hide" => "dismiss", "unhide" => "undismiss", var other => other };
        var action = RawValue.Parse<Actions>(word) ?? throw new DecodeException("unknown action");
        var switches = action == Actions.KitSettings
            ? Json.Map(o["switches"], Json.Flag)
            : null;
        return new(action, o.Need("target", Json.Text), o.Need("at", Json.IsoDate), o.Read("snooze", Json.Text),
            o.Need("by", Json.Text), switches);
    }
    internal JsonObject ToJson() => Json.Object(("action", Action.Raw()), ("target", Target), ("snooze", Snooze), ("at", At.Iso()), ("by", By),
        ("switches", Switches is null ? null : Json.Map(Switches, on => on)));

    internal static IDisposable? TryLockSettings(string folder, TimeSpan wait) =>
        Files.TryLock(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + ".settings.lock", wait);

    /// <summary>The tracked items an item request names (every account's copy); none for a repository request.</summary>
    internal ValueSet<string> Ids(TrackedState state) =>
        AutomationCLI.ParseRef(Target) is { } pr ? state.Prs.Values.Where(x => pr.Matches(x)).Select(x => x.Id).ToValueSet() : [];
    /// <summary>Writes `&lt;microseconds&gt;-&lt;uuid&gt;.json` into `folder`: the name keeps the order (`At` has whole seconds only). Returns the file.</summary>
    internal string Enqueue(string folder)
    {
        var micros = (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).Ticks / TimeSpan.TicksPerMicrosecond;
        var file = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{micros}-{Guid.NewGuid().Upper()}.json"));
        Files.Write(file, Json.Bytes(ToJson(), JsonStyle.Compact));
        return file;
    }

    /// <summary>Queued requests, oldest first. A file that doesn't decode is skipped and may be deleted by the app.</summary>
    internal static ValueList<(string File, StateRequest Request)> Pending(string folder, bool clean = true)
        => Pending(folder, out _, clean);

    internal static ValueList<(string File, StateRequest Request)> Pending(string folder, out bool complete, bool clean = false)
    {
        complete = true;
        string[] files;
        try { files = Directory.GetFiles(folder); }
        catch (DirectoryNotFoundException) when (!File.Exists(folder)) { return []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { complete = false; return []; }
        var all = new List<(string, StateRequest)>();
        foreach (var file in files.Where(x => x.EndsWith(".json", StringComparison.Ordinal)).OrderBy(x => Path.GetFileName(x), StringComparer.Ordinal))
        {
            try
            {
                if (Files.Read(file, TimeSpan.Zero) is { } data) all.Add((file, FromJson(Json.Parse(data))));
                else complete = false;
            }
            catch (Exception e) when (e is DecodeException or ArgumentException)
            {
                if (!clean) { complete = false; continue; }
                EventLog.Error("requests", $"unreadable request {Path.GetFileName(file)}");
                try { complete &= Files.Delete(file, TimeSpan.Zero); }
                catch (Exception trouble) when (trouble is IOException or UnauthorizedAccessException) { complete = false; }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { complete = false; if (clean) EventLog.Error("requests", $"request {Path.GetFileName(file)} is busy", e); }
        }
        return all.ToValueList();
    }
}
