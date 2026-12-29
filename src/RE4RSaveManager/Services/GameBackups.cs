using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace RE4RSaveManager;

internal sealed record GameBackup(string Folder, string Source, DateTime Created, long Bytes, int Files, string? Digest)
{
    public string Date => Created.ToString("G");
    public string Size => Bytes < 1048576 ? $"{Bytes / 1024d:N1} KB" : $"{Bytes / 1048576d:N1} MB";
    public string Kind => Name.StartsWith("BeforeRestore-", StringComparison.Ordinal) ? "Before restore" : Digest == null ? "Legacy" : "Manual";
    public string Name => Path.GetFileName(Folder);
}

internal static class GameBackups
{
    const string Format = "yyyyMMdd-HHmmss-fffffff";

    static void CheckFolder(string path)
    {
        if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
            throw new IOException("Expected a local folder without links: " + path);
    }

    internal static void Separate(Storage storage)
    {
        if (Storage.Inside(storage.GameBackups, storage.Saves) || Storage.Inside(storage.Saves, storage.GameBackups))
            throw new IOException("Choose separate, non-overlapping RE4R save and backup folders.");
    }

    static FileSystemInfo[] Inventory(string root)
    {
        CheckFolder(root);
        var items = new List<FileSystemInfo>();
        void Visit(DirectoryInfo dir)
        {
            foreach (var item in dir.EnumerateFileSystemInfos())
            {
                if (item.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    throw new IOException("Cannot copy links in a game save folder.");
                items.Add(item);
                if (item is DirectoryInfo child)
                    Visit(child);
            }
        }
        Visit(new DirectoryInfo(root));
        return items.OrderBy(i => i.FullName, StringComparer.Ordinal).ToArray();
    }

    static GameBackup? Describe(string folder)
    {
        var name = Path.GetFileName(folder);
        bool nested = name.StartsWith("PreCloud-", StringComparison.Ordinal);
        var format = nested ? "'PreCloud-'yyyyMMdd-HHmmss" :
            name.StartsWith("BeforeRestore-", StringComparison.Ordinal) ? "'BeforeRestore-'" + Format : Format;
        if (!DateTime.TryParseExact(name, format,
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var created))
            return null;
        CheckFolder(folder);
        string source = nested ? Path.Combine(folder, "win64_save") : folder;
        var files = Inventory(source).OfType<FileInfo>().ToArray();
        string? digest = null;
        var checksum = new FileInfo(folder + ".sha256");
        if (checksum.Exists)
        {
            if (checksum.Length != 64 || checksum.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Invalid backup checksum file.");
            digest = File.ReadAllText(checksum.FullName);
        }
        return new(folder, source, created, files.Sum(f => f.Length), files.Length, digest);
    }

    internal static List<GameBackup> List(Storage storage)
    {
        Separate(storage);
        var list = new List<GameBackup>();
        if (!Directory.Exists(storage.GameBackups))
            return list;
        CheckFolder(storage.GameBackups);
        foreach (var folder in Directory.EnumerateDirectories(storage.GameBackups))
        {
            try
            {
                if (Describe(folder) is { } backup)
                    list.Add(backup);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException or InvalidDataException)
            {
                Diagnostics.Current?.Record(Operation.Backup, e);
            }
        }
        return list.OrderByDescending(b => b.Created).ToList();
    }

    // Include relative names, empty directories, file timestamps and contents.
    internal static string Fingerprint(string root, bool validate = false)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        bool system = false;
        foreach (var item in Inventory(root))
        {
            var name = Path.GetRelativePath(root, item.FullName);
            hash.AppendData(Encoding.UTF8.GetBytes(name + "\0"));
            if (item is not FileInfo file)
                continue;
            if (validate && name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
            {
                Read(file.FullName, true);
                system |= name.Equals("data00-1.bin", StringComparison.OrdinalIgnoreCase);
            }
            using var stream = file.OpenRead();
            hash.AppendData(BitConverter.GetBytes(file.LastWriteTimeUtc.Ticks));
            hash.AppendData(SHA256.HashData(stream));
        }
        if (validate && !system)
            throw new InvalidDataException("This backup is missing RE4R system data (data00-1.bin).");
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    internal static string Stage(string source, string stage, Action<string>? report, bool restoring)
    {
        var items = Inventory(source);
        if (!items.OfType<FileInfo>().Any(f => f.Extension.Equals(".bin", StringComparison.OrdinalIgnoreCase)))
            throw new IOException("No game save files found.");
        Directory.CreateDirectory(stage);
        int done = 0;
        foreach (var item in items)
        {
            report?.Invoke($"Copying game files • {++done} of {items.Length}");
            var target = Path.Combine(stage, Path.GetRelativePath(source, item.FullName));
            if (item is DirectoryInfo)
                Directory.CreateDirectory(target);
            else
                File.Copy(item.FullName, target);
        }
        report?.Invoke("Verifying game files…");
        var digest = Fingerprint(stage, restoring);
        if (digest != Fingerprint(source))
            throw new IOException("The source changed or files did not copy correctly.");
        Closed();
        return digest;
    }

    internal static string Create(Storage storage, Action<string>? report = null, bool beforeRestore = false)
    {
        Closed();
        Separate(storage);
        Directory.CreateDirectory(storage.GameBackups);
        CheckFolder(storage.GameBackups);
        var name = (beforeRestore ? "BeforeRestore-" : "") + DateTime.Now.ToString(Format, CultureInfo.InvariantCulture);
        var folder = Path.Combine(storage.GameBackups, name);
        var stage = folder + ".partial-" + Guid.NewGuid().ToString("N");
        try
        {
            var digest = Stage(storage.Saves, stage, report, false);
            Write(folder + ".sha256", Encoding.ASCII.GetBytes(digest), replace: false);
            Directory.Move(stage, folder);
            return folder;
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
    }

    internal static string CheckDeletion(Storage storage, GameBackup backup)
    {
        RequireUnchanged(storage, backup);
        var folder = backup.Folder;
        if (Storage.Inside(storage.DatabaseFile, folder) || Storage.Inside(storage.Framework, folder) ||
            Storage.Inside(storage.LibraryBackups, folder) || Storage.Same(storage.DatabaseFile, folder + ".sha256"))
            throw new IOException("This folder is in use by Save Manager.");

        // Old PreCloud snapshots wrap win64_save with two related files.
        // Never recycle an unrelated directory just because its name looks like a date.
        if (backup.Source != folder)
        {
            foreach (var item in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                if (item is DirectoryInfo ? item.Name != "win64_save" : item.Name is not ("manifest.csv" or "remotecache.vdf"))
                    throw new IOException("Unexpected files in this snapshot. Review it in the backup folder.");
        }
        if (backup.Digest == null)
        {
            var files = Inventory(backup.Source);
            if (!files.Any(f => f.Name == "data00-1.bin") || files.Any(f => f is not FileInfo ||
                !f.Name.StartsWith("data", StringComparison.OrdinalIgnoreCase) ||
                !f.Extension.Equals(".bin", StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Unrecognized legacy backup contents. Review them in the backup folder.");
        }
        else if (Fingerprint(backup.Source) != backup.Digest)
            throw new IOException("The backup no longer matches its checksum. Review it in the backup folder.");
        return backup.Source == folder && backup.Digest != null ? backup.Digest : Fingerprint(folder);
    }

    internal static void RequireUnchanged(Storage storage, GameBackup chosen)
    {
        Separate(storage);
        CheckFolder(storage.GameBackups);
        if (!Storage.Same(Path.GetDirectoryName(chosen.Folder)!, storage.GameBackups) || Describe(chosen.Folder) != chosen)
            throw new IOException("This backup changed. Reopen RE4R Backups and review it again.");
    }
}
