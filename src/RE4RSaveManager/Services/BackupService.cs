using System.IO;
using System.Security.Cryptography;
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
            return FullBackup(storage, report);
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

    public string FullBackup() => FullBackup(store.Preferences.Current.Storage, null);

    static string FullBackup(Storage storage, Action<string>? report)
    {
        Closed();
        string source = Path.GetFullPath(storage.Saves);
        string parent = Path.GetFullPath(storage.GameBackups);
        if ((parent + Path.DirectorySeparatorChar).StartsWith(Path.TrimEndingDirectorySeparator(source) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Backup destination is inside the save folder.");
        string[] Inventory(string dir)
        {
            var names = new List<string>();
            void Visit(string folder)
            {
                foreach (var item in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                {
                    if (item.Attributes.HasFlag(FileAttributes.ReparsePoint))
                        throw new IOException("Cannot safely copy link " + item.Name);
                    names.Add(Path.GetRelativePath(dir, item.FullName));
                    if (item is DirectoryInfo sub)
                        Visit(sub.FullName);
                }
            }
            Visit(dir);
            return names.Order(StringComparer.Ordinal).ToArray();
        }
        var files = Inventory(source);
        if (!files.Any(f => f.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)))
            throw new IOException("No game save files found.");
        var folder = Path.Combine(parent, DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff"));
        var stage = folder + ".partial-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(stage);
        try
        {
            int done = 0;
            foreach (var name in files)
            {
                report?.Invoke($"Copying game files • {++done} of {files.Length}");
                var from = Path.Combine(source, name);
                var to = Path.Combine(stage, name);
                if (Directory.Exists(from))
                    Directory.CreateDirectory(to);
                else
                    File.Copy(from, to);
            }
            if (!files.SequenceEqual(Inventory(stage)))
                throw new IOException("Incomplete backup.");
            done = 0;
            foreach (var name in files)
            {
                report?.Invoke($"Verifying game files • {++done} of {files.Length}");
                var from = Path.Combine(source, name);
                var to = Path.Combine(stage, name);
                if (Directory.Exists(to))
                    continue;
                using var input = File.OpenRead(from);
                using var output = File.OpenRead(to);
                if (!SHA256.HashData(input).SequenceEqual(SHA256.HashData(output)) || File.GetLastWriteTimeUtc(from) != File.GetLastWriteTimeUtc(to))
                    throw new IOException("Backup verification failed for " + name);
            }
            if (!files.SequenceEqual(Inventory(source)))
                throw new IOException("The save directory changed during backup.");
            Closed();
            Directory.Move(stage, folder);
            return folder;
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
    }

}
