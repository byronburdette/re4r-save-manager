using System.IO;
using System.Text.Json;

namespace RE4RSaveManager;

sealed class RestoreService(ArchiveStore store)
{
    public record RestorePlan(Entry Incoming, string CurrentHash, long CurrentStamp, bool Archived)
    {
        public string Message => Archived
         ? "The current save is already archived. No duplicate will be created."
         : "The current save will be archived and verified before replacement.";
    }
    public RestorePlan Prepare(Entry e)
    {
        Closed();
        if (e.Slot is < 1 or > 20)
            throw new IOException("Manual slots only");
        store.Fetch(e.Slot, e.Sha);
        var old = Read(store.Name(e.Slot), true);
        var h = Hash(old.bytes);
        using var c = store.Cmd("SELECT 1 FROM saves WHERE slot=$0 AND sha=$1", e.Slot, h);
        bool archived = c.ExecuteScalar() != null;
        if (archived)
            store.Fetch(e.Slot, h);
        return new(e, h, old.stamp, archived);
    }
    public void Restore(RestorePlan plan)
    {
        try
        {
            RestoreVerified(plan);
        }
        catch (Exception error)
        {
            Diagnostics.Current?.Record(Operation.Restore, error);
            throw;
        }
    }

    void RestoreVerified(RestorePlan plan)
    {
        Closed();
        if (File.Exists(Path.Combine(store.Root, "game-restore-pending.json")))
            throw new IOException("Restart Save Manager to finish the interrupted game restore.");
        var e = plan.Incoming;
        if (e.Slot is < 1 or > 20)
            throw new IOException("Manual slots only");
        var target = store.Name(e.Slot);
        var b = store.Fetch(e.Slot, e.Sha);
        var old = Read(target, true);
        var h = Hash(old.bytes);
        if (h != plan.CurrentHash || old.stamp != plan.CurrentStamp)
            throw new IOException("The slot changed while the prompt was open. Review it again.");
        if (h == e.Sha)
            return;
        if (!plan.Archived)
            store.Put(e.Slot, old.stamp, old.bytes, h);
        store.Fetch(e.Slot, h);
        RecoverRestore();
        if (File.Exists(store.Observer.ScriptPath))
        {
            // Record the intent in the settings directory before committing the slot. Publish the menu correction
            // only after the new save is verified. A crash can be reconciled at next startup.
            Write(Pending, JsonSerializer.SerializeToUtf8Bytes(new Intent(e.Slot, e.Sha, e.Stamp)), replace: false);
        }
        try
        {
            Write(target, b, e.Stamp, () =>
            {
                Closed();
                var now = Read(target, true);
                if (now.stamp != old.stamp || Hash(now.bytes) != h)
                    throw new IOException("Slot changed during restore");
            });
            var result = Read(target, true);
            if (result.stamp != e.Stamp || Hash(result.bytes) != e.Sha)
                throw new IOException("Restore verification failed. The previous version is in the archive under " + e.SlotName + " (" + h[..12] + ").");
        }
        finally { RecoverRestore(); }
        store.Capture.ScanSlot(e.Slot, true);
    }
    record Intent(int Slot, string Sha, long Stamp);
    string Pending => Path.Combine(store.Root, "restore-pending.json");
    public void RequireResolved()
    {
        if (File.Exists(Pending) || File.Exists(Path.Combine(store.Root, "game-restore-pending.json")))
            throw new IOException("Finish the pending save recovery before restarting.");
    }

    public void RecoverRestore()
    {
        if (!File.Exists(Pending))
            return;
        Closed();
        var intent = JsonSerializer.Deserialize<Intent>(File.ReadAllBytes(Pending)) ?? throw new InvalidDataException("Restore record unreadable");
        if (intent.Slot is < 1 or > 20)
            throw new InvalidDataException("Bad restore record");
        var live = Read(store.Name(intent.Slot), true);
        if (live.stamp == intent.Stamp && Hash(live.bytes) == intent.Sha)
        {
            store.Fetch(intent.Slot, intent.Sha);
            using var cmd = store.Cmd("SELECT fields,detail FROM saves WHERE slot=$0 AND sha=$1", intent.Slot, intent.Sha);
            using var r = cmd.ExecuteReader();
            if (!r.Read())
                throw new InvalidDataException("Missing restore record");
            var fields = r.GetString(0);
            var detail = r.GetString(1);
            var time = NativeTime.For(intent.Stamp, DateTime.UtcNow);
            object payload = TryFields(fields, intent.Slot, out var validated) && detail != "" ? new
            {
                slot = intent.Slot,
                stamp = time.Saved.ToString(),
                sessionStamp = time.Session.ToString(),
                detail,
                row = validated
            } : new
            {
                slot = -1
            };
            try
            {
                Write(store.Data($"RE4RRestore{intent.Slot}.json"), JsonSerializer.SerializeToUtf8Bytes(payload));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new IOException("Save restored. Menu update pending. Close RE4R and retry the archive. " + ex.Message, ex); }
        }
        File.Delete(Pending);
    }

}
