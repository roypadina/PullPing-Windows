using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace PullPing.App;

/// <summary>
/// The folder of `pullping.exe` in the user's PATH, so that `pullping` works in every new terminal. The other entries, unexpanded %names% and the kind of the
/// value stay as they are.
/// </summary>
internal static class UserPath
{
    private const string Key = "Environment", Name = "Path";

    /// <summary>Where `pullping.exe` lies in an installed copy; null in a build without the plugin.</summary>
    internal static string? Tools => AgentSetup.BundledPlugin() is { } market && System.IO.Path.Combine(market, "plugin", "bin") is var bin
        && System.IO.File.Exists(System.IO.Path.Combine(bin, "pullping.exe")) ? bin : null;

    internal static bool IsIn(string folder, string program) =>
        folder.StartsWith(System.IO.Path.TrimEndingDirectorySeparator(program) + '\\', StringComparison.OrdinalIgnoreCase);

    /// <param name="root">Another place than the user's registry in tests.</param>
    internal static void Add(string folder, RegistryKey? root = null)
    {
        if (folder.Contains(';')) return;  // it would become two entries
        using var key = (root ?? Registry.CurrentUser).CreateSubKey(Key);
        var value = Read(key);
        if (Entries(value).Contains(folder, StringComparer.OrdinalIgnoreCase)) return;
        var kind = key.GetValueNames().Contains(Name, StringComparer.OrdinalIgnoreCase) ? key.GetValueKind(Name) : RegistryValueKind.ExpandString;
        key.SetValue(Name, value.Length == 0 ? folder : value.EndsWith(';') ? $"{value}{folder};" : $"{value};{folder}", kind);
        if (root is null) Tell();
    }

    internal static void Remove(string folder, RegistryKey? root = null)
    {
        using var key = (root ?? Registry.CurrentUser).OpenSubKey(Key, writable: true);
        if (key is null || Read(key) is not { Length: > 0 } value || !Entries(value).Contains(folder, StringComparer.OrdinalIgnoreCase)) return;
        var rest = string.Join(';', Entries(value).Where(x => !x.Equals(folder, StringComparison.OrdinalIgnoreCase)));
        if (rest.Length > 0) key.SetValue(Name, rest, key.GetValueKind(Name));
        else key.DeleteValue(Name);
        if (root is null) Tell();
    }

    private static string Read(RegistryKey key) => key.GetValue(Name, "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
    private static string[] Entries(string value) => value.Split(';');

    /// <summary>Explorer reads PATH again, so the next terminal has it.</summary>
    private static void Tell()
    {
        const int everybody = 0xffff, settingChanged = 0x1a, abortIfHung = 2;
        SendMessageTimeout(everybody, settingChanged, 0, "Environment", abortIfHung, 1000, out _);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SendMessageTimeout(nint window, uint message, nint wParam, string lParam, uint flags, uint timeout, out nint result);
}
