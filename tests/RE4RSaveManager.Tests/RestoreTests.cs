using System.IO;
using Xunit;


namespace RE4RSaveManager.Tests;

public class RestoreTests
{
    [Fact]
    public void RestorePreservesOtherSlotsAndRejectsAutosaves()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        var root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Tests", Guid.NewGuid().ToString("N"))).FullName;
        var saves = Directory.CreateDirectory(Path.Combine(root, "saves")).FullName;
        Bootstrap.Create(AppContext.BaseDirectory, root);
        using var store = new ArchiveStore(root, new Paths(saves, Path.Combine(root, "framework")));
        byte[] Buffer(byte marker)
        {
            var bytes = new byte[4796];
            "DSSS"u8.CopyTo(bytes);
            bytes[^1] = marker;
            return bytes;
        }
        SaveFiles.Write(store.Name(0), Buffer(1));
        SaveFiles.Write(store.Name(1), Buffer(2));
        SaveFiles.Write(store.Name(2), Buffer(3));
        store.Scan(true);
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
}
