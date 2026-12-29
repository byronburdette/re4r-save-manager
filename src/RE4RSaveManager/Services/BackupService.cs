using System.IO;
using Microsoft.Data.Sqlite;

namespace RE4RSaveManager;

sealed class BackupService(ArchiveStore store)
{
    internal static bool HasDatabaseFiles(string path) =>
        new[] { "", "-shm", "-wal", "-journal" }.Any(suffix => File.Exists(path + suffix));

    internal static void RequireNewDatabase(string path)
    {
        if (Directory.Exists(path) || HasDatabaseFiles(path))
            throw new IOException("A database or recovery files already exist there. Choose a new filename.");
    }

    // Caller has stopped the worker and committed any edits.
    internal void SwitchStorage(Storage next, bool openExisting = false)
    {
        var previous = store.Preferences.Current.Storage;
        store.Restores.RequireResolved();
        foreach (var dir in new[] { next.GameBackups, next.LibraryBackups })
            Directory.CreateDirectory(dir);
        if (!Storage.Same(previous.DatabaseFile, next.DatabaseFile))
        {
            if (openExisting)
                VerifyExisting(next);
            else
            {
                RequireNewDatabase(next.DatabaseFile);
                Directory.CreateDirectory(Path.GetDirectoryName(next.DatabaseFile)!);
                Export(next.DatabaseFile);
            }
        }
        store.Preferences.Save(store.Preferences.Current with
        {
            Storage = next
        });
    }

    internal static void VerifyExisting(Storage storage)
    {
        using var db = DatabaseMigrator.OpenLibrary(storage, verify: true);
        Bootstrap.EnsureThumbnails(db);
    }

    public void Export(string path) => ExportVerified(store.db, path);

    // Worker owns its connection. Never share the window or monitor connection across threads.
    internal static string Copy(Storage storage, string? destination, Action<string> report)
    {
        if (destination == null)
            return GameBackups.Create(storage, report);
        if (Storage.Inside(destination, storage.Saves) || Storage.Inside(destination, storage.Framework))
            throw new IOException("Choose a destination outside the game save and REFramework folders.");
        using var source = DatabaseMigrator.Open(storage.DatabaseFile, SqliteOpenMode.ReadOnly);
        ExportVerified(source, destination, report);
        return destination;
    }

    internal static void ExportVerified(SqliteConnection source, string path, Action<string>? report = null)
    {
        if (HasDatabaseFiles(path))
            throw new IOException("Choose a new filename.");
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            using (File.Create(temp))
            {
            }
            using (var copy = DatabaseMigrator.Open(temp))
            {
                report?.Invoke("Copying database…");
                source.BackupDatabase(copy);
                report?.Invoke("Checking database integrity…");
                using var c = copy.CreateCommand();
                c.CommandText = "PRAGMA journal_mode=DELETE";
                if ((string?)c.ExecuteScalar() != "delete")
                    throw new InvalidDataException("Could not make the backup self-contained.");
                Verify(copy, report);
            }
            if (HasDatabaseFiles(path))
                throw new IOException("The backup destination changed during verification.");
            File.Move(temp, path);
        }
        finally { File.Delete(temp); }
    }

    internal static void Verify(SqliteConnection copy, Action<string>? report = null)
    {
        using var c = copy.CreateCommand();
        c.CommandText = "PRAGMA integrity_check";
        if ((string?)c.ExecuteScalar() != "ok")
            throw new InvalidDataException("SQLite verification failed");
        DatabaseMigrator.CheckRelationships(copy);
        c.CommandText = "SELECT (SELECT count(*) FROM saves) + (SELECT count(*) FROM pictures)";
        long total = Convert.ToInt64(c.ExecuteScalar());
        long done = 0;
        c.CommandText = "SELECT sha,bytes FROM saves UNION ALL SELECT sha,png FROM pictures";
        using var r = c.ExecuteReader();
        while (r.Read())
        {
            if (Hash((byte[])r[1]) != r.GetString(0))
                throw new InvalidDataException("Save or thumbnail checksum mismatch");
            if (++done % 64 == 0 || done == total)
                report?.Invoke($"Verifying database • {done:N0} of {total:N0}");
        }
    }

    public string FullBackup() => GameBackups.Create(store.Preferences.Current.Storage);
}
