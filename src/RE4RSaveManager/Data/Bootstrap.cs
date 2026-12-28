using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;


namespace RE4RSaveManager;

static class Bootstrap
{
    public static void Create(string app, string root, Action<SqliteCommand>? seed = null)
    {
        var target = Path.Combine(root, "Library.sqlite");
        if (File.Exists(target))
            throw new IOException("Library.sqlite already exists");
        var temp = target + "." + Guid.NewGuid() + ".tmp";
        try
        {
            using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temp, Pooling = false }.ToString()))
            {
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = System.Text.Encoding.UTF8.GetString(Resources.Read("Schema.sql"));
                cmd.ExecuteNonQuery();
                if (seed != null)
                {
                    seed(cmd);
                }
                else
                {
                    for (int i = 0; i < 32; i++)
                    {
                        var path = Path.Combine(app, "Pictures", $"{i:00}.png");
                        if (!File.Exists(path))
                            continue;
                        var png = File.ReadAllBytes(path);
                        cmd.Parameters.Clear();
                        cmd.CommandText = "INSERT INTO pictures VALUES($i,$png,$sha)";
                        cmd.Parameters.AddWithValue("$i", i);
                        cmd.Parameters.AddWithValue("$png", png);
                        cmd.Parameters.AddWithValue("$sha", SaveFiles.Hash(png));
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            File.Move(temp, target);
        }
        finally { File.Delete(temp); }
    }
}
