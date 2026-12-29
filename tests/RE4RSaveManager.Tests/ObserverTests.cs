using System.IO;
using Xunit;

namespace RE4RSaveManager.Tests;

public class ObserverTests : IDisposable
{
    readonly TestWorkspace workspace = new();
    readonly byte[] old = "-- old synthetic observer"u8.ToArray();
    readonly string plugin;
    readonly ObserverInstaller installer;
    bool running;
    string Backup => Path.Combine(workspace.Root, "ObserverRollback", SaveFiles.Hash(old) + ".bak");

    public ObserverTests()
    {
        var folder = Directory.CreateDirectory(Path.Combine(workspace.Root, "autorun"));
        plugin = Path.Combine(folder.FullName, "RE4RSaveManager.lua");
        installer = Create(() => running);
    }

    ObserverInstaller Create(Func<bool> active) =>
        new(workspace.Root, workspace.Root, active, new HashSet<string> { SaveFiles.Hash(old) });

    [Fact]
    public void ExplicitInstallOnlyWithGameClosed()
    {
        Assert.Equal(ObserverState.Absent, installer.Maintain().State);
        Assert.False(File.Exists(plugin));
        running = true;
        Assert.Throws<IOException>(() => installer.Maintain(true));
        running = false;
        Assert.Equal(ObserverState.Installed, installer.Maintain(true).State);
        Assert.Equal(ObserverProtocol.Header, File.ReadLines(plugin).First());
        Assert.False(File.Exists(Backup));
    }

    [Fact]
    public void DefersThenUpdatesOnceAndKeepsVerifiedRollback()
    {
        File.WriteAllBytes(plugin, old);
        running = true;
        Assert.Equal(ObserverState.Pending, installer.Maintain().State);
        Assert.Equal(old, File.ReadAllBytes(plugin));
        Assert.False(File.Exists(Backup));
        running = false;
        Assert.Equal(ObserverState.Installed, installer.Maintain().State);
        Assert.Equal(old, File.ReadAllBytes(Backup));
        Assert.Equal(Resources.Read("Observer.lua"), File.ReadAllBytes(plugin));
        Assert.Equal(ObserverState.Installed, installer.Maintain().State);
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(plugin)!));
    }

    [Fact]
    public void ModifiedAndNewerScriptsArePreserved()
    {
        File.WriteAllText(plugin, ObserverProtocol.Header + "\n-- customized");
        Assert.Equal(ObserverState.Modified, installer.Maintain(true).State);
        Assert.EndsWith("customized", File.ReadAllText(plugin));
        File.WriteAllText(plugin, "-- RE4R Save Manager observer 9.0.0 protocol 9");
        Assert.Equal(ObserverState.Incompatible, installer.Maintain().State);
        Assert.EndsWith("protocol 9", File.ReadAllText(plugin));
    }

    [Fact]
    public void BackupConflictStopsReplacement()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Backup)!);
        File.WriteAllText(Backup, "existing");
        File.WriteAllBytes(plugin, old);
        Assert.Throws<IOException>(() => installer.Maintain());
        Assert.Equal(old, File.ReadAllBytes(plugin));
        Assert.Equal("existing", File.ReadAllText(Backup));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RechecksBeforeReplacement(bool gameStarts)
    {
        File.WriteAllBytes(plugin, old);
        int probes = 0;
        var test = Create(() =>
        {
            if (++probes == 1)
                return false;
            if (!gameStarts)
                File.WriteAllText(plugin, "custom");
            return gameStarts;
        });
        Assert.Throws<IOException>(() => test.Maintain());
        Assert.Equal(gameStarts ? old : "custom"u8.ToArray(), File.ReadAllBytes(plugin));
        Assert.Equal(old, File.ReadAllBytes(Backup));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(plugin)!));
    }

    [Fact]
    public void RollbackHoldPreventsReinstallation()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Backup)!);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(Backup)!, "HoldUpdates"), "");
        File.WriteAllBytes(plugin, old);
        Assert.Equal(ObserverState.Pending, installer.Maintain().State);
        Assert.Equal(old, File.ReadAllBytes(plugin));
        Assert.False(File.Exists(Backup));
    }

    [Fact]
    public void MissingFrameworkRecoversWithoutCreatingAnObserver()
    {
        using var session = new ObserverSession(installer, workspace.Root);
        Assert.Equal(ObserverState.MissingFramework, session.Poll(null, DateTime.UtcNow).State);
        Directory.CreateDirectory(Path.Combine(workspace.Root, "data"));
        Assert.Equal(ObserverState.Absent, session.Poll(null, DateTime.UtcNow).State);
        Assert.False(File.Exists(plugin));
        installer.Install();
        Assert.Equal(ObserverState.Installed, session.Poll(null, DateTime.UtcNow).State);
    }

    [Fact]
    public void HealthRequiresFreshResponseFromCurrentGame()
    {
        installer.Maintain(true);
        var folder = Directory.CreateDirectory(Path.Combine(workspace.Root, "data"));
        using var session = new ObserverSession(installer, workspace.Root);
        var now = DateTime.UtcNow;
        Assert.Equal(ObserverState.Installed, session.Poll(null, now).State);
        Assert.Equal(ObserverState.Starting, session.Poll(1, now).State);
        string request = Path.Combine(folder.FullName, ObserverProtocol.Request);
        var token = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(File.ReadAllBytes(request))
            .GetProperty("token").GetString();
        void Reply(int protocol = ObserverProtocol.Revision, string? failure = null)
        {
            var message = new
            {
                observer = ObserverProtocol.Version,
                protocol,
                session = "test",
                token,
                ready = true,
                failure
            };
            SaveFiles.Write(Path.Combine(folder.FullName, ObserverProtocol.Response),
                System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(message), now.Ticks);
        }
        Reply();
        Assert.Equal(ObserverState.Connected, session.Poll(1, now).State);
        Assert.Equal(ObserverState.Error, session.Poll(1, now.AddSeconds(30)).State);
        Reply(99);
        Assert.Equal(ObserverState.Incompatible, session.Poll(1, now).State);
        Reply(failure: "hook");
        Assert.Equal(ObserverState.Error, session.Poll(1, now).State);
        Reply();
        Assert.Equal(ObserverState.Starting, session.Poll(2, now).State);
        Assert.Equal(ObserverState.Error, session.Poll(2, now.AddMinutes(2)).State);
        Assert.Equal(ObserverState.Installed, session.Poll(null, now).State);
    }

    public void Dispose() => workspace.Dispose();
}
