using System.Text.Json;
using System.Text.Json.Nodes;

namespace PullPing;

/// <summary>The CLI's read-only view of switches owned by the app's kit.</summary>
internal static class KitSettings
{
    internal const string Usage = "app.usageData", Checks = "app.updateChecks", Install = "app.updateInstall";
    internal const string Ready = "pullping.settingsReady", UsageState = "usage.state", Applied = "pullping.settingsApplied";

    internal static readonly ValueList<string> Keys = [Usage, Checks, Install];

#if PULLPING_UPDATER
    private const bool HasUpdates = true;
#else
    private const bool HasUpdates = false;
#endif
#if PULLPING_USAGE_DATA
    private const bool HasUsage = true;
#else
    private const bool HasUsage = false;
#endif

    internal static string StoredKey(string key) => key switch
    {
        Checks => "updates.autoCheck",
        Install => "updates.autoInstall",
        _ => UsageState,
    };

    internal static bool Supports(string key) => key == Usage ? HasUsage : HasUpdates;

    internal static ValueSet<string> Unavailable => Keys.Where(key => !Supports(key)).ToValueSet();

    internal static bool WasApplied(JsonObject? receipts, string file, string key) =>
        receipts?[Path.GetFileName(file)] is JsonArray keys && Json.Texts(keys).Contains(key);

    internal static JsonObject? Read(string folder, string file = "kit.json") => Read(folder, file, out _);

    private static JsonObject? Read(string folder, string file, out bool absent)
    {
        absent = false;
        try
        {
            var bytes = Files.Read(Path.Combine(folder, file));
            absent = bytes is null;
            if (absent) return new();
            if (JsonNode.Parse(bytes!) is not JsonObject data) return null;
            _ = data.Count;
            return data;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException) { return null; }
    }

    internal static bool? Effective(string key, string folder, JsonObject? kit)
    {
        if (kit is null) return null;
        var node = kit[StoredKey(key)];
        if (key != Usage) return node is null ? key == Checks : Json.AsFlag(node);
        if (node is not null && node is not JsonObject) return null;
        var state = node as JsonObject;
        var enabled = state?["Enabled"] is { } flag ? Json.AsFlag(flag) : true;
        if (state?["SetupRead"] is { } read && Json.AsFlag(read) is null) return null;
        if (Json.AsFlag(state?["SetupRead"]) == true) return enabled;

        var setup = Read(folder, "setup.json", out var absent);
        if (setup is null) return null;
        // A missing setup leaves the kit's default. An existing setup opts in only with a true choice.
        return absent ? enabled : Json.AsFlag(setup["usageData"]) == true;
    }

    internal static bool Saved(string key, bool on, JsonObject? kit) =>
        key == Usage
            ? kit?[UsageState] is JsonObject state && Json.AsFlag(state["SetupRead"]) == true && Json.AsFlag(state["Enabled"]) == on
            : Json.AsFlag(kit?[StoredKey(key)]) == on;
}
