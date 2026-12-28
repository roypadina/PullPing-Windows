using System.IO;
using PadinaKit;
using PullPing.App;

namespace PullPing.Tests;

public sealed class SetupTests
{
    [Fact]
    public void SetupUsesTheAppIdentity()
    {
        var script = File.ReadAllLines(RepoPaths.Windows("setup.iss"));
        var slug = KitParts.Slug;
        var appId = KitApps.UninstallKeys[slug][..^"_is1".Length];
        var appExe = typeof(KitParts).Assembly.GetName().Name + ".exe";
        Assert.Contains($"#define AppId \"{appId}\"", script);
        Assert.Contains($"#define AppName \"{Program.Name}\"", script);
        Assert.Contains($"#define AppSlug \"{slug}\"", script);
        Assert.Contains($"#define AppFolder \"{Program.Name}\"", script);
        Assert.Contains($"#define AppExe \"{appExe}\"", script);
        Assert.Contains($"#define DataDir \"{{localappdata}}\\{Path.GetFileName(AppHome.DefaultFolder())}\"", script);
        Assert.Contains($"#define SettingsFiles \"{Path.GetFileName(Prefs.DefaultPath)}\"", script);
    }

    [Fact]
    public void SourceAndDocsReferToTheNewSetup()
    {
        var files = SourceFiles(RepoPaths.Windows("src"))
            .Concat(SourceFiles(RepoPaths.Windows(".github")))
            .Concat(Directory.EnumerateFiles(RepoPaths.Windows(), "*.md"))
            .Concat([RepoPaths.Windows("publish.ps1"), RepoPaths.Windows("setup.iss")]);
        Assert.All(files, file => Assert.False(
            File.ReadAllText(file).Contains("install.ps1", StringComparison.OrdinalIgnoreCase),
            $"Old installer script in {Path.GetRelativePath(RepoPaths.Windows(), file)}"));
    }

    private static IEnumerable<string> SourceFiles(string folder) =>
        Directory.EnumerateFiles(folder).Concat(Directory.EnumerateDirectories(folder)
            .Where(path => Path.GetFileName(path) is not ("bin" or "obj"))
            .SelectMany(SourceFiles));
}
