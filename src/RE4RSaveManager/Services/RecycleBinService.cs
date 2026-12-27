using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;


namespace RE4RSaveManager;

sealed class RecycleBinService(ArchiveStore store)
{

    public int BinCount()
    {
        using var c = store.Cmd("SELECT COUNT(*) FROM recycled");
        return Convert.ToInt32(c.ExecuteScalar());
    }
    // A notification or a UI badge may be stale. Recheck after any confirmation,
    // without taking a write lock on the game file or changing it.
    void GuardSlot(int slot, IEnumerable<Entry> candidates)
    {
        var path = store.Name(slot);
        var first = Read(path, false);
        var next = Read(path, false);
        if (first.stamp != next.stamp || !first.bytes.AsSpan().SequenceEqual(next.bytes))
            throw new IOException("The slot is changing. Try again after the save finishes.");
        var hash = Hash(first.bytes);
        if (candidates.Any(e => e.Sha == hash))
            throw new IOException("This version is currently in the game and is protected.");
    }
    public void Recycle(Entry e)
    {
        GuardSlot(e.Slot, [e]);
        using var c = store.Cmd("INSERT OR IGNORE INTO recycled SELECT id,$3 FROM saves WHERE id=$0 AND slot=$1 AND sha=$2", e.Id, e.Slot, e.Sha, DateTime.UtcNow.Ticks);
        if (c.ExecuteNonQuery() != 1)
            throw new IOException("That version is no longer available in the archive.");
    }
    public void Recover(Entry e)
    {
        using var c = store.Cmd("DELETE FROM recycled WHERE save_id IN (SELECT id FROM saves WHERE id=$0 AND slot=$1 AND sha=$2)", e.Id, e.Slot, e.Sha);
        c.ExecuteNonQuery();
    }
    public void Purge(IReadOnlyList<Entry> items)
    {
        // Only the exact versions in the confirmed snapshot can be removed.
        foreach (var group in items.GroupBy(e => e.Slot))
            GuardSlot(group.Key, group);
        using var tx = store.db.BeginTransaction();
        foreach (var e in items)
        {
            using var check = store.Cmd("SELECT 1 FROM saves JOIN recycled ON id=save_id WHERE id=$0 AND slot=$1 AND sha=$2", e.Id, e.Slot, e.Sha);
            check.Transaction = tx;
            if (check.ExecuteScalar() == null)
                throw new IOException("The Recycle Bin changed. Review it again.");
            using var del = store.Cmd("DELETE FROM loaded_facts WHERE save_id=$0; DELETE FROM annotations WHERE save_id=$0; DELETE FROM save_campaign WHERE save_id=$0; DELETE FROM recycled WHERE save_id=$0; DELETE FROM saves WHERE id=$0", e.Id);
            del.Transaction = tx;
            del.ExecuteNonQuery();
        }
        tx.Commit();
    }

}
