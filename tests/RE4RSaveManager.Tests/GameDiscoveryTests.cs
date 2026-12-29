using System.IO;
using Xunit;

namespace RE4RSaveManager.Tests;

public class GameDiscoveryTests
{
    [Fact]
    public void FindsGameInAnotherLibraryAndSavesInSteamFolder()
    {
        using var workspace = new TestWorkspace();
        var steam = Path.Combine(workspace.Root, "Steam");
        var library = Path.Combine(workspace.Root, "Second library");
        var apps = Directory.CreateDirectory(Path.Combine(steam, "steamapps")).FullName;
        File.WriteAllText(Path.Combine(apps, "libraryfolders.vdf"),
            $"  \"path\"  \"{library.Replace(@"\", @"\\")}\"");
        var game = CreateGame(library);
        var saves = CreateSaves(steam, "123");
        var framework = Path.Combine(game, "reframework");
        Assert.Equal(new Paths(saves, framework), GameDiscovery.Find(steam));
        Assert.Equal(framework, GameDiscovery.FrameworkFolder(game));
        Assert.False(GameDiscovery.HasFramework(framework));
        Directory.CreateDirectory(Path.Combine(framework, "autorun"));
        Assert.False(GameDiscovery.HasFramework(framework));
        Directory.CreateDirectory(Path.Combine(framework, "data"));
        Assert.True(GameDiscovery.HasFramework(framework));
        Assert.Equal(framework, GameDiscovery.FrameworkFolder(framework));
    }

    [Fact]
    public void LeavesAmbiguousAccountsAndInstallationsForManualSelection()
    {
        using var workspace = new TestWorkspace();
        string steam = workspace.Root;
        var game = CreateGame(steam);
        CreateSaves(steam, "101");
        CreateSaves(steam, "102");
        Assert.Equal(new Paths("", Path.Combine(game, "reframework")), GameDiscovery.Find(steam));
        var second = Path.Combine(steam, "Other");
        CreateGame(second);
        File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"), $"\"path\" \"{second}\"");
        Assert.Equal(new Paths("", ""), GameDiscovery.Find(steam));
    }

    [Fact]
    public void MissingOrStaleSteamFilesFallBackToManualSetup()
    {
        using var workspace = new TestWorkspace();
        var steam = workspace.Root;
        Assert.Equal(new Paths("", ""), GameDiscovery.Find(steam));
        var game = CreateGame(steam);
        File.Delete(Path.Combine(game, "re4.exe"));
        File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"), "unfinished");
        var saves = CreateSaves(steam, "456");
        Assert.Equal(new Paths(saves, ""), GameDiscovery.Find(steam));
    }

    static string CreateGame(string library)
    {
        var apps = Path.Combine(library, "steamapps");
        var game = Directory.CreateDirectory(Path.Combine(apps, "common", "Game Name")).FullName;
        File.WriteAllText(Path.Combine(apps, "appmanifest_2050650.acf"), "\"installdir\"  \"Game Name\"");
        File.WriteAllText(Path.Combine(game, "re4.exe"), "");
        return game;
    }

    static string CreateSaves(string steam, string account)
    {
        var dir = Directory.CreateDirectory(Path.Combine(steam, "userdata", account, "2050650", "remote", "win64_save"));
        File.WriteAllText(Path.Combine(dir.FullName, "data00-1.bin"), "");
        return dir.FullName;
    }
}
