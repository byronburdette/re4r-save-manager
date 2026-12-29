using System.IO;
using System.Text.Json;
using Xunit;

namespace RE4RSaveManager.Tests;

public class RestoreTests
{
    static byte[] Buffer(byte marker)
    {
        var bytes = new byte[4796];
        "DSSS"u8.CopyTo(bytes);
        bytes[^1] = marker;
        return bytes;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RestoreRejectsChangesDuringConfirmation(bool changeBytes)
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        using var workspace = new TestWorkspace();
        var root = workspace.Root;
        Bootstrap.Create(root, SyntheticArchive.Seed);
        using var store = new ArchiveStore(root, new Paths(root, Path.Combine(root, "framework")));
        var incoming = store.List().First();
        var target = store.Name(incoming.Slot);
        SaveFiles.Write(target, Buffer(1));
        var plan = store.Restores.Prepare(incoming);
        var latest = Buffer(changeBytes ? (byte)2 : (byte)1);
        var stamp = changeBytes ? plan.CurrentStamp : plan.CurrentStamp + TimeSpan.TicksPerSecond;
        SaveFiles.Write(target, latest, stamp);

        Assert.Throws<IOException>(() => store.Restores.Restore(plan));
        Assert.Equal(latest, File.ReadAllBytes(target));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(target).Ticks);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(350, true)]
    public void DelayedJournalRequiresUnambiguousTiming(int offsetMs, bool expectedMatch)
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        using var workspace = new TestWorkspace();
        var root = workspace.Root;
        Bootstrap.Create(root, SyntheticArchive.Seed);
        using var store = new ArchiveStore(root, new Paths(root, root));
        var sample = store.List().First();
        var when = DateTime.UtcNow.AddMinutes(-1).Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond;
        var first = Buffer(1);
        var second = Buffer(2);
        void Add(byte[] bytes, int ms) =>
            store.Put(sample.Slot, when + ms * TimeSpan.TicksPerMillisecond, bytes, SaveFiles.Hash(bytes));
        Add(first, 100);
        Add(second, 900);
        var report = JsonSerializer.SerializeToUtf8Bytes(new
        {
            revision = 2,
            row = JsonSerializer.Deserialize<JsonElement>(sample.Fields),
            detail = sample.Detail
        });
        var data = Directory.CreateDirectory(Path.Combine(root, "data"));
        SaveFiles.Write(Path.Combine(data.FullName, "RE4RMeta01.json"),
            report, when + (500 + offsetMs) * TimeSpan.TicksPerMillisecond);

        Assert.Equal(expectedMatch, store.Metadata.CaptureEvents());
        Assert.False(store.Metadata.CaptureEvents());
        var rows = store.List();
        Assert.Empty(rows.Single(x => x.Sha == SaveFiles.Hash(first)).Fields);
        Assert.Equal(expectedMatch ? sample.Detail : "", rows.Single(x => x.Sha == SaveFiles.Hash(second)).Detail);
    }

    [Fact]
    public void RestorePreservesOtherSlotsAndRejectsAutosaves()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        using var workspace = new TestWorkspace();
        var root = workspace.Root;
        var saves = Directory.CreateDirectory(Path.Combine(root, "saves")).FullName;
        Bootstrap.Create(root);
        using var store = new ArchiveStore(root, new Paths(saves, Path.Combine(root, "framework")));
        SaveFiles.Write(store.Name(0), Buffer(1));
        SaveFiles.Write(store.Name(1), Buffer(2));
        SaveFiles.Write(store.Name(2), Buffer(3));
        store.Capture.Scan(true);
        var first = store.List().Single(e => e.Slot == 1);
        var auto = store.List().Single(e => e.Slot == 0);
        Assert.Throws<IOException>(() => store.Restores.Prepare(auto));
        SaveFiles.Write(store.Name(1), Buffer(4));
        var plan = store.Restores.Prepare(first);
        Assert.False(plan.Archived);
        store.Restores.Restore(plan);
        Assert.Equal(Buffer(1), File.ReadAllBytes(store.Name(0)));
        Assert.Equal(Buffer(2), File.ReadAllBytes(store.Name(1)));
        Assert.Equal(Buffer(3), File.ReadAllBytes(store.Name(2)));
        Assert.Contains(store.List(), e => e.Slot == 1 && e.Sha == SaveFiles.Hash(Buffer(4)));
    }

    [Fact]
    public void SwitchingDatabasePreservesDataAndRejectsCollisions()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        using var workspace = new TestWorkspace();
        var root = workspace.Root;
        var paths = new Paths(Directory.CreateDirectory(Path.Combine(root, "saves")).FullName, Path.Combine(root, "framework"));
        Bootstrap.Create(root, SyntheticArchive.Seed);
        using var source = new ArchiveStore(root, paths);
        source.Preferences.Save(source.Preferences.Current with
        {
            StartHidden = true,
            Sort = 2
        });
        var next = source.Preferences.Current.Storage with
        {
            DatabaseFile = Storage.DefaultFile(Path.Combine(root, "new"))
        };
        Directory.CreateDirectory(Path.GetDirectoryName(next.DatabaseFile)!);
        var marker = next.DatabaseFile + "-wal";
        File.WriteAllText(marker, "unrelated");
        Assert.Throws<IOException>(() => source.Backups.SwitchStorage(next));
        Assert.Equal(Storage.DefaultFile(root), Settings.Load(root).Storage.DatabaseFile);
        Assert.Equal("unrelated", File.ReadAllText(marker));
        next = next with
        {
            DatabaseFile = Path.Combine(root, "clean", "custom.sqlite")
        };
        source.Backups.SwitchStorage(next);
        var settings = Settings.Load(root);
        Assert.True(settings.StartHidden);
        Assert.Equal(2, settings.Sort);
        using var migrated = new ArchiveStore(root, paths, settings);
        Assert.Equal(source.List(), migrated.List());
        Assert.True(File.Exists(Storage.DefaultFile(root)));
        Assert.Throws<IOException>(() => BackupService.RequireNewDatabase(next.DatabaseFile));
    }
}
