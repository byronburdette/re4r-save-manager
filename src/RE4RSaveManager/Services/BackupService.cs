using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;


namespace RE4RSaveManager;

sealed class BackupService(ArchiveStore store)
{
    static bool HasDatabaseFiles(string path) =>
        new[] { "", "-shm", "-wal", "-journal" }.Any(suffix => File.Exists(path + suffix));

    internal static void RequireNewDatabase(string directory)
    {
        if (HasDatabaseFiles(Path.Combine(directory, "Library.sqlite")))
            throw new IOException("A library or recovery files already exist there. Select a different folder.");
    }

    // Caller has stopped the worker and committed any edits.
    internal void SwitchStorage(Storage next)
    {
        var previous = store.Settings.Storage;
        if (File.Exists(Path.Combine(store.Root, "restore-pending.json")))
            throw new IOException("Complete the pending restore before changing folders.");
        foreach (var dir in new[] { next.Database, next.GameBackups, next.LibraryBackups })
            Directory.CreateDirectory(dir);
        if (!Storage.Same(previous.Database, next.Database))
        {
            RequireNewDatabase(next.Database);
            Export(Path.Combine(next.Database, "Library.sqlite"));
        }
        store.SaveSettings(store.Settings with
        {
            Storage = next
        });
    }

    public void Export(string path) => ExportVerified(store.db, path);

    internal static void ExportVerified(SqliteConnection source, string path)
    {
        if (HasDatabaseFiles(path))
            throw new IOException("Choose a new filename.");
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            using (File.Create(temp))
            {
            }
            using (var copy = ArchiveStore.Open(temp))
            {
                source.BackupDatabase(copy);
                using var c = copy.CreateCommand();
                c.CommandText = "PRAGMA journal_mode=DELETE";
                if ((string?)c.ExecuteScalar() != "delete")
                    throw new InvalidDataException("Could not make the backup self-contained.");
                c.CommandText = "PRAGMA integrity_check";
                if ((string?)c.ExecuteScalar() != "ok")
                    throw new InvalidDataException("SQLite verification failed");
                DatabaseMigrator.CheckRelationships(copy);
                c.CommandText = "SELECT sha,bytes FROM saves UNION ALL SELECT sha,png FROM pictures";
                using var r = c.ExecuteReader();
                while (r.Read())
                    if (Hash((byte[])r[1]) != r.GetString(0))
                        throw new InvalidDataException("Backup checksum mismatch");
            }
            if (HasDatabaseFiles(path))
                throw new IOException("The backup destination changed during verification.");
            File.Move(temp, path);
        }
        finally { File.Delete(temp); }
    }
    public string FullBackup()
    {
        Closed();
        string source = Path.GetFullPath(store.paths.Saves);
        string parent = Path.GetFullPath(store.Settings.Storage.GameBackups);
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
            foreach (var name in files)
            {
                var from = Path.Combine(source, name);
                var to = Path.Combine(stage, name);
                if (Directory.Exists(from))
                    Directory.CreateDirectory(to);
                else
                    File.Copy(from, to);
            }
            if (!files.SequenceEqual(Inventory(stage)))
                throw new IOException("Incomplete backup.");
            foreach (var name in files)
            {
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
