using System.IO;
using Microsoft.Data.Sqlite;

namespace RE4RSaveManager;

// Each connection has its own scan cache. Only verified content enters the archive.
sealed class SaveCapture(ArchiveStore store)
{
    readonly Dictionary<int, (long, long)> seen = new();
    public bool Scan(bool force = false)
    {
        bool changed = false;
        for (int i = 0; i <= 20; i++)
            changed |= ScanSlot(i, force);
        return changed;
    }
    internal bool ScanSlot(int i, bool force)
    {
        try
        {
            var f = new FileInfo(store.Name(i));
            if (!f.Exists)
            {
                seen.Remove(i);
                store.issues.Remove(i);
                return store.current.Remove(i);
            }
            var key = (f.LastWriteTimeUtc.Ticks, f.Length);
            if (!force && seen.GetValueOrDefault(i) == key)
                return false;
            var (t, b) = Read(f.FullName, false);
            var h = Hash(b);
            var second = Read(f.FullName, false);
            if (second.stamp != t || !second.bytes.AsSpan().SequenceEqual(b))
                throw new IOException("Save in progress");
            var changed = store.current.GetValueOrDefault(i) != (t, h);
            // Two reads can agree while the game is paused halfway through a write.
            // Probe only at commit time, releasing the handle before any database work.
            if (changed)
            {
                using var probe = File.OpenHandle(f.FullName, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                if (RandomAccess.GetLength(probe) != b.Length || File.GetLastWriteTimeUtc(probe).Ticks != t)
                    throw new IOException("Save still changing");
            }
            if (changed)
            {
                store.ArchiveCurrent(i, t, b, h);
                store.current[i] = (t, h);
            }
            seen[i] = (t, b.Length);
            store.issues.Remove(i);
            return changed;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or SqliteException)
        {
            Diagnostics.Current?.Record(Operation.Capture, e);
            seen.Remove(i);
            store.issues[i] = $"Slot {i} • capture retrying • {e.Message}";
            return store.current.Remove(i);
        }
    }
}
