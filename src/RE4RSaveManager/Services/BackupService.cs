using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;


namespace RE4RSaveManager;

sealed class BackupService(ArchiveStore store)
{
    public void Export(string path)
    {
        if (File.Exists(path))
            throw new IOException("Choose a new filename.");
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            using (File.Create(temp))
            {
            }
            using (var copy = ArchiveStore.Open(temp))
            {
                store.db.BackupDatabase(copy);
                using var c = copy.CreateCommand();
                c.CommandText = "PRAGMA journal_mode=DELETE";
                c.ExecuteScalar();
                c.CommandText = "PRAGMA integrity_check";
                if ((string?)c.ExecuteScalar() != "ok")
                    throw new InvalidDataException("SQLite verification failed");
                c.CommandText = "SELECT sha,bytes FROM saves UNION ALL SELECT sha,png FROM pictures";
                using var r = c.ExecuteReader();
                while (r.Read())
                if (Hash((byte[])r[1]) != r.GetString(0))
                    throw new InvalidDataException("Backup checksum mismatch");
            }
            File.Move(temp, path);
        }
        finally { File.Delete(temp); }
    }
    public string FullBackup()
    {
        Closed();
        string source = Path.GetFullPath(store.paths.Saves);
        string parent = Path.GetFullPath(Path.Combine(store.Root, "Backups"));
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
