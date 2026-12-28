using System.Runtime.CompilerServices;

namespace PullPing;

/// <summary>Source paths stay the same when the test binaries are built elsewhere.</summary>
internal static class RepoPaths
{
    private static readonly string Root = SourceRoot();

    private static string SourceRoot([CallerFilePath] string file = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));

    internal static string Windows(params string[] path) => Path.Combine([Root, .. path]);
    internal static string Mac(params string[] path) => Windows("external", "PullPing", Path.Combine(path));
}
