namespace PullPing;

/// <summary>What the anonymous usage report and a bug report say about this app. Names and values as on the Mac (UsageSettings.swift).</summary>
internal static class UsageFacts
{
    internal static IReadOnlyDictionary<string, string> Settings(Store store) => new Dictionary<string, string>();

    internal static IReadOnlyList<string> Diagnostics(Store store) => [];
}
