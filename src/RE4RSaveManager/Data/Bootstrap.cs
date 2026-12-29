using System.IO;
using Microsoft.Data.Sqlite;

namespace RE4RSaveManager;

static class Bootstrap
{
    public static void Create(string root, Action<SqliteCommand>? seed = null)
    {
        CreateFile(Storage.DefaultFile(root), seed);
    }

    internal static void CreateFile(string target, Action<SqliteCommand>? seed = null)
    {
        BackupService.RequireNewDatabase(target);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temp = target + "." + Guid.NewGuid() + ".tmp";
        try
        {
            using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temp, Pooling = false, ForeignKeys = true }.ToString()))
            {
                db.Open();
                DatabaseMigrator.Initialize(db);
                if (seed == null)
                    EnsureThumbnails(db);
                else
                {
                    using var cmd = db.CreateCommand();
                    seed(cmd);
                }
            }
            BackupService.RequireNewDatabase(target);
            File.Move(temp, target);
        }
        finally { File.Delete(temp); }
    }

    // Older libraries may have imported only part of the native set.
    internal static void EnsureThumbnails(SqliteConnection db)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT pattern FROM pictures WHERE pattern BETWEEN 0 AND 31";
        var missing = Enumerable.Range(0, 32).ToHashSet();
        using (var reader = cmd.ExecuteReader())
            while (reader.Read())
                missing.Remove(reader.GetInt32(0));
        if (missing.Count == 0)
            return;

        using var tx = db.BeginTransaction();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO pictures(pattern,png,sha) VALUES($i,$png,$sha) ON CONFLICT(pattern) DO NOTHING";
        foreach (int index in missing)
        {
            using var image = typeof(Bootstrap).Assembly.GetManifestResourceStream($"Thumbnails.{index:00}.png")
                ?? throw new InvalidDataException($"Missing bundled thumbnail {index:00}.");
            using var buffer = new MemoryStream();
            image.CopyTo(buffer);
            byte[] png = buffer.ToArray();
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("$i", index);
            cmd.Parameters.AddWithValue("$png", png);
            cmd.Parameters.AddWithValue("$sha", SaveFiles.Hash(png));
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
}
