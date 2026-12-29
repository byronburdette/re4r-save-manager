using System.IO;
using System.Text.Json;
using Xunit;

namespace RE4RSaveManager.Tests;

public class GameBackupTests : IDisposable
{
    readonly TestWorkspace workspace = new();
    readonly Storage storage;
    readonly GameRestore restore;
    string SystemFile => Path.Combine(storage.Saves, "data00-1.bin");
    string Slot => Path.Combine(storage.Saves, "data005Slot.bin");

    public GameBackupTests()
    {
        var live = Directory.CreateDirectory(Path.Combine(workspace.Root, "win64_save"));
        storage = Settings.Defaults(workspace.Root, new Paths(live.FullName, Path.Combine(workspace.Root, "framework"))).Storage;
        restore = new(workspace.Root, storage);
        Save(SystemFile, 1);
        Save(Slot, 2);
    }

    static void Save(string file, byte value)
    {
        byte[] bytes = new byte[4796];
        "DSSS"u8.CopyTo(bytes);
        bytes[^1] = value;
        SaveFiles.Write(file, bytes);
    }

    GameBackup Snapshot()
    {
        var path = GameBackups.Create(storage);
        return GameBackups.List(storage).Single(b => b.Folder == path);
    }

    [Fact]
    public void ReplacesWholeFolderAndSafetyBackupCanUndoIt()
    {
        var extra = Directory.CreateDirectory(Path.Combine(storage.Saves, "nested"));
        File.WriteAllText(Path.Combine(extra.FullName, "example"), "original");
        var first = Snapshot();
        Assert.Equal(3, first.Files);
        Assert.NotNull(first.Digest);
        Assert.True(first.Bytes > 9500);
        File.Delete(Slot);
        Save(SystemFile, 3);
        Save(Path.Combine(storage.Saves, "data000.bin"), 4);
        File.WriteAllText(Path.Combine(extra.FullName, "example"), "later");
        var current = GameBackups.Fingerprint(storage.Saves);
        var safety = restore.Restore(restore.Prepare(first));
        Assert.Equal(current, GameBackups.Fingerprint(safety));
        Assert.Equal(first.Digest, GameBackups.Fingerprint(storage.Saves));
        Assert.Equal(first.Digest, GameBackups.Fingerprint(first.Folder));
        Assert.False(File.Exists(restore.Journal));
        var undo = GameBackups.List(storage).Single(b => b.Folder == safety);
        Assert.Equal("Before restore", undo.Kind);
        restore.Restore(restore.Prepare(undo));
        Assert.Equal(current, GameBackups.Fingerprint(storage.Saves));
        Assert.False(File.Exists(Slot));
    }

    [Fact]
    public void LegacyAndPreCloudFoldersWorkWithoutRestoringSteamCache()
    {
        var original = Snapshot();
        File.Delete(original.Folder + ".sha256");
        var pre = Directory.CreateDirectory(Path.Combine(storage.GameBackups, "PreCloud-20260101-123456"));
        File.WriteAllText(Path.Combine(pre.FullName, "remotecache.vdf"), "never restore");
        string nested = Path.Combine(pre.FullName, "win64_save");
        Directory.CreateDirectory(nested);
        Save(Path.Combine(nested, "data00-1.bin"), 9);
        Directory.CreateDirectory(original.Folder + ".partial-test");
        var entries = GameBackups.List(storage);
        Assert.Equal(2, entries.Count);
        Assert.All(entries, e => Assert.Null(e.Digest));
        restore.Restore(restore.Prepare(entries.Single(b => b.Source == nested)));
        Assert.Equal(9, File.ReadAllBytes(SystemFile)[^1]);
        Assert.False(File.Exists(Path.Combine(storage.Saves, "remotecache.vdf")));
    }

    [Fact]
    public void DeletionChecksLegacyContentsIncludingPreCloudExtras()
    {
        var backup = Snapshot();
        File.Delete(backup.Folder + ".sha256");
        var legacy = Assert.Single(GameBackups.List(storage));
        var fingerprint = GameBackups.CheckDeletion(storage, legacy);
        Save(Path.Combine(legacy.Folder, Path.GetFileName(Slot)), 9);
        Assert.NotEqual(fingerprint, GameBackups.CheckDeletion(storage, legacy));
        var pre = Directory.CreateDirectory(Path.Combine(storage.GameBackups, "PreCloud-20260101-123456"));
        Directory.Move(legacy.Folder, Path.Combine(pre.FullName, "win64_save"));
        File.WriteAllText(Path.Combine(pre.FullName, "manifest.csv"), "example");
        var snapshot = Assert.Single(GameBackups.List(storage));
        Assert.NotEmpty(GameBackups.CheckDeletion(storage, snapshot));
        File.WriteAllText(Path.Combine(pre.FullName, "notes.txt"), "keep");
        Assert.Throws<IOException>(() => GameBackups.CheckDeletion(storage, snapshot));
    }

    [Fact]
    public void CannotDeleteBackupContainingActiveDatabaseOrUnrelatedLegacyFiles()
    {
        var backup = Snapshot();
        var protectedStorage = storage with
        {
            DatabaseFile = Path.Combine(backup.Folder, "active.sqlite")
        };
        Assert.Throws<IOException>(() => GameBackups.CheckDeletion(protectedStorage, backup));
        File.Delete(backup.Folder + ".sha256");
        File.WriteAllText(Path.Combine(backup.Folder, "notes.txt"), "keep");
        var legacy = Assert.Single(GameBackups.List(storage));
        Assert.Throws<IOException>(() => GameBackups.CheckDeletion(storage, legacy));
    }

    [Fact]
    public void DetectsModifiedBackupEvenWithOriginalTimestampAndSize()
    {
        var saved = Snapshot();
        var file = Path.Combine(saved.Folder, Path.GetFileName(Slot));
        var time = File.GetLastWriteTimeUtc(file);
        Save(file, 7);
        File.SetLastWriteTimeUtc(file, time);
        Assert.Throws<InvalidDataException>(() => restore.Prepare(saved));
        Assert.Throws<IOException>(() => GameBackups.CheckDeletion(storage, saved));
        Assert.Equal(2, File.ReadAllBytes(Slot)[^1]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangesAfterConfirmationNeverClobberActiveFiles(bool changeLive)
    {
        var plan = restore.Prepare(Snapshot());
        Save(changeLive ? Slot : Path.Combine(plan.Backup.Folder, Path.GetFileName(Slot)), 8);
        var expected = GameBackups.Fingerprint(storage.Saves);
        Assert.Throws<IOException>(() => restore.Restore(plan));
        Assert.Equal(expected, GameBackups.Fingerprint(storage.Saves));
        Assert.False(File.Exists(restore.Journal));
    }

    [Fact]
    public void RejectsPartialInvalidAndPendingRestores()
    {
        var saved = Snapshot();
        var system = Path.Combine(saved.Folder, "data00-1.bin");
        File.WriteAllText(system, "truncated");
        Assert.Throws<InvalidDataException>(() => restore.Prepare(GameBackups.List(storage).Single()));
        File.Delete(system);
        Assert.Throws<InvalidDataException>(() => restore.Prepare(GameBackups.List(storage).Single()));
        File.WriteAllText(Path.Combine(workspace.Root, "restore-pending.json"), "{}");
        Assert.Throws<IOException>(() => restore.Prepare(saved));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StartupRecoversEitherSideOfDirectorySwap(bool published)
    {
        var id = Guid.NewGuid();
        var previous = storage.Saves + ".previous-" + id.ToString("N");
        var stage = storage.Saves + ".incoming-" + id.ToString("N");
        var saved = Snapshot();
        Save(SystemFile, 5);
        var outgoing = GameBackups.Fingerprint(storage.Saves);
        Snapshot();
        var incoming = GameBackups.Stage(saved.Source, stage, null, true);
        File.WriteAllBytes(restore.Journal, JsonSerializer.SerializeToUtf8Bytes(new GameRestore.Pending(id, storage.Saves, incoming, outgoing)));
        Directory.Move(storage.Saves, previous);
        if (published)
            Directory.Move(stage, storage.Saves);
        restore.Recover();
        restore.Recover();
        Assert.Equal(published ? incoming : outgoing, GameBackups.Fingerprint(storage.Saves));
        Assert.False(Directory.Exists(previous) || Directory.Exists(stage) || File.Exists(restore.Journal));
    }

    public void Dispose() => workspace.Dispose();
}
