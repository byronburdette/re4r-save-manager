using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RE4RSaveManager;

sealed record Storage(string DatabaseFile, string GameBackups, string LibraryBackups, string Saves, string Framework)
{
    internal const string DefaultName = "RE4RSaveManager.sqlite";
    internal static string DefaultFile(string folder) => Path.Combine(folder, DefaultName);

    public static bool Same(string a, string b) => string.Equals(
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
        StringComparison.OrdinalIgnoreCase);

    public bool SameLocations(Storage other) =>
        Same(DatabaseFile, other.DatabaseFile) && Same(GameBackups, other.GameBackups) &&
        Same(LibraryBackups, other.LibraryBackups) && Same(Saves, other.Saves) && Same(Framework, other.Framework);

    public static bool Inside(string path, string parent) => Same(path, parent) ||
        Path.GetFullPath(path).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    public void Validate(string application)
    {
        if (!Path.IsPathFullyQualified(DatabaseFile) || Path.GetFileName(DatabaseFile).Length == 0 || Directory.Exists(DatabaseFile))
            throw new IOException("Choose a database file.");
        string[] folders = [Path.GetDirectoryName(DatabaseFile)!, GameBackups, LibraryBackups, Saves, Framework];
        foreach (var path in folders)
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
                throw new IOException("Choose an absolute path for every folder.");
        if (!GameDiscovery.HasSaves(Saves))
            throw new IOException("Choose the RE4R win64_save folder containing the system save.");
        if (!GameDiscovery.HasFramework(Framework))
            throw new IOException("Choose the reframework folder containing autorun and data.");
        if (Inside(Saves, GameBackups))
            throw new IOException("Keep the active save folder outside RE4R Save Backups.");
        if (Same(GameBackups, LibraryBackups))
            throw new IOException("Choose separate RE4R and database backup folders.");
        foreach (var folder in folders.Take(3))
        {
            if (Inside(folder, application) || Inside(folder, Saves) || Inside(folder, Framework))
                throw new IOException("Keep the database and backups outside the application, save and REFramework directories.");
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
        var doc = JsonNode.Parse(File.ReadAllBytes(path));
        if (doc?["Storage"] is not JsonObject storage)
            throw new InvalidDataException("Invalid Settings.json");
        // Through 1.1.7 Database held a directory. Only upgrade that settings format.
        string? original = null;
        if (!storage.ContainsKey("DatabaseFile") && storage["Database"]?.GetValue<string>() is string folder)
        {
            original = Path.Combine(folder, "Library.sqlite");
            storage["DatabaseFile"] = Storage.DefaultFile(folder);
        }
        var settings = doc.Deserialize<Settings>(Json)!;
        var target = settings.Storage.DatabaseFile;
        if (string.IsNullOrWhiteSpace(target) || !Path.IsPathFullyQualified(target))
            throw new InvalidDataException("Invalid database path in Settings.json.");
        if (original == null)
            return settings;

        // A pre-existing destination must never be adopted or overwritten.
        if (BackupService.HasDatabaseFiles(target))
            return settings with
            {
                Storage = settings.Storage with
                {
                    DatabaseFile = original
                }
            };

        using var source = DatabaseMigrator.Open(original, Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly);
        DatabaseMigrator.ValidateSelection(source);
        BackupService.ExportVerified(source, target);
        settings.Save(root);
        return settings;
    }

    public void Save(string root) => SaveFiles.Write(Path.Combine(root, "Settings.json"), JsonSerializer.SerializeToUtf8Bytes(this, Json));

    public static Settings Defaults(string root, Paths paths, string? home = null) =>
        new(new Storage(Storage.DefaultFile(root), Path.Combine(home ?? root, "Backups", "Game"), Path.Combine(home ?? root, "Backups", "Library"), paths.Saves, paths.Framework));
}
