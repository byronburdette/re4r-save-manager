using System.IO;
using System.Text.Json;

namespace RE4RSaveManager;

// The backup can be on another drive. Stage the replacement beside win64_save
// so the two directory renames never turn into cross-volume file copies.
internal sealed class GameRestore(string root, Storage storage)
{
    internal sealed record Plan(GameBackup Backup, string Incoming, string Current);
    internal sealed record Pending(Guid Id, string Saves, string Incoming, string Current);
    readonly string live = Path.TrimEndingDirectorySeparator(Path.GetFullPath(storage.Saves));
    internal string Journal => Path.Combine(root, "game-restore-pending.json");
    string Stage(Guid id) => live + ".incoming-" + id.ToString("N");
    string Previous(Guid id) => live + ".previous-" + id.ToString("N");

    internal void RequireIdle()
    {
        Closed();
        if (File.Exists(Journal) || File.Exists(Path.Combine(root, "restore-pending.json")))
            throw new IOException("Restart Save Manager with RE4R closed to finish pending restore recovery.");
        if (!Path.GetFileName(live).Equals("win64_save", StringComparison.OrdinalIgnoreCase) ||
            Storage.Inside(root, live) || Storage.Inside(storage.DatabaseFile, live) || Storage.Inside(storage.Framework, live))
            throw new IOException("Check the active win64_save folder in Storage locations before restoring.");
    }

    internal Plan Prepare(GameBackup backup)
    {
        RequireIdle();
        GameBackups.RequireUnchanged(storage, backup);
        var incoming = GameBackups.Fingerprint(backup.Source, true);
        if (backup.Digest != null && backup.Digest != incoming)
            throw new InvalidDataException("The backup no longer matches its original checksum. Nothing was restored.");
        return new(backup, incoming, GameBackups.Fingerprint(live));
    }

    internal string Restore(Plan plan, Action<string>? report = null)
    {
        RequireIdle();
        GameBackups.RequireUnchanged(storage, plan.Backup);
        var intent = new Pending(Guid.NewGuid(), live, plan.Incoming, plan.Current);
        var stage = Stage(intent.Id);
        var previous = Previous(intent.Id);
        try
        {
            report?.Invoke("Preparing selected backup…");
            if (GameBackups.Stage(plan.Backup.Source, stage, report, true) != plan.Incoming)
                throw new IOException("The selected backup changed during confirmation.");
            report?.Invoke("Backing up current saves…");
            var safety = GameBackups.Create(storage, report, beforeRestore: true);
            if (GameBackups.Fingerprint(safety) != plan.Current)
                throw new IOException("Current saves changed during confirmation. Review the backups again.");
            report?.Invoke("Restoring RE4R saves and system data…");
            RequireIdle();
            if (GameBackups.Fingerprint(live) != plan.Current || GameBackups.Fingerprint(stage) != plan.Incoming)
                throw new IOException("Files changed before replacement. Nothing was restored.");
            Closed();
            Write(Journal, JsonSerializer.SerializeToUtf8Bytes(intent), replace: false);
            try
            {
                Directory.Move(live, previous);
                if (GameBackups.Fingerprint(previous) != plan.Current)
                    throw new IOException("Current saves changed during replacement.");
                Closed();
                Directory.Move(stage, live);
                if (GameBackups.Fingerprint(live) != plan.Incoming)
                    throw new IOException("Restored files changed during verification.");
            }
            catch
            {
                if (!Directory.Exists(live) && Directory.Exists(previous))
                    Directory.Move(previous, live);
                if (Directory.Exists(live) && !Directory.Exists(previous))
                    File.Delete(Journal);
                throw;
            }
            Finish(intent);
            return safety;
        }
        finally
        {
            if (!File.Exists(Journal) && Directory.Exists(stage))
                Directory.Delete(stage, true);
        }
    }

    void Finish(Pending intent)
    {
        var previous = Previous(intent.Id);
        if (Directory.Exists(previous))
        {
            if (GameBackups.Fingerprint(previous) != intent.Current)
                throw new IOException("Previous saves changed. Both folders were preserved for review.");
        }
        // Once verification succeeds, a cleanup failure must not block future startups.
        File.Delete(Journal);
        if (Directory.Exists(previous))
        {
            try
            {
                Directory.Delete(previous, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Diagnostics.Current?.Record(Operation.Backup, ex);
            }
        }
    }

    internal void Recover()
    {
        if (!File.Exists(Journal))
            return;
        Closed();
        var intent = JsonSerializer.Deserialize<Pending>(File.ReadAllBytes(Journal));
        if (intent == null || intent.Id == Guid.Empty || !Storage.Same(intent.Saves, live) ||
            !Path.GetFileName(live).Equals("win64_save", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Check the pending RE4R backup restore and configured save path.");
        var previous = Previous(intent.Id);
        var stage = Stage(intent.Id);
        if (!Directory.Exists(live) && Directory.Exists(previous))
            Directory.Move(previous, live);
        var current = GameBackups.Fingerprint(live);
        if (current == intent.Incoming && !Directory.Exists(stage))
        {
            Finish(intent);
            return;
        }
        if (current != intent.Current || Directory.Exists(previous))
            throw new IOException("The save folder changed during an interrupted restore. Both versions were preserved for review.");
        if (Directory.Exists(stage) && GameBackups.Fingerprint(stage) == intent.Incoming)
            Directory.Delete(stage, true);
        File.Delete(Journal);
    }
}
