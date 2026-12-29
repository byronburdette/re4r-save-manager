using System.IO;
using System.Text.Json;

namespace RE4RSaveManager;

sealed record Storage(string Database, string GameBackups, string LibraryBackups, string Saves, string Framework)
{
    public static bool Same(string a, string b) => string.Equals(
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
        StringComparison.OrdinalIgnoreCase);

    public bool SameLocations(Storage other) =>
        Same(Database, other.Database) && Same(GameBackups, other.GameBackups) &&
        Same(LibraryBackups, other.LibraryBackups) && Same(Saves, other.Saves) && Same(Framework, other.Framework);

    public static bool Inside(string path, string parent) => Same(path, parent) ||
        Path.GetFullPath(path).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    public void Validate(string application)
    {
        string[] folders = [Database, GameBackups, LibraryBackups, Saves, Framework];
        foreach (var path in folders)
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
                throw new IOException("Choose an absolute path for every folder.");
        if (!Directory.Exists(Saves) || !File.Exists(Path.Combine(Saves, "data00-1.bin")))
            throw new IOException("Choose the RE4R win64_save folder containing the system save.");
        if (!Directory.Exists(Path.Combine(Framework, "autorun")) || !Directory.Exists(Path.Combine(Framework, "data")))
            throw new IOException("Choose the reframework folder containing autorun and data.");
        if (Same(GameBackups, LibraryBackups))
            throw new IOException("Choose separate game and library backup folders.");
        foreach (var folder in folders.Take(3))
        {
            if (Inside(folder, application) || Inside(folder, Saves) || Inside(folder, Framework))
                throw new IOException("Keep your library and backups outside the application, save and REFramework directories.");
        }
    }
}

sealed record Settings(Storage Storage, bool CloseToTray = true, bool StartHidden = false, bool Explained = false,
    bool List = false, double Size = 253, int Sort = 0)
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    public static Settings Load(string root)
    {
        var path = Path.Combine(root, "Settings.json");
        return JsonSerializer.Deserialize<Settings>(File.ReadAllBytes(path), Json) is { Storage: not null } settings
            ? settings : throw new InvalidDataException("Invalid Settings.json");
    }

    public void Save(string root) => SaveFiles.Write(Path.Combine(root, "Settings.json"), JsonSerializer.SerializeToUtf8Bytes(this, Json));

    public static Settings Defaults(string root, Paths paths, string? home = null) =>
        new(new Storage(root, Path.Combine(home ?? root, "Backups", "Game"), Path.Combine(home ?? root, "Backups", "Library"), paths.Saves, paths.Framework));
}
