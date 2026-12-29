using System.IO;
using System.Text;
using Microsoft.Data.Sqlite;

namespace RE4RSaveManager;

internal static class DatabaseMigrator
{
    const int ApplicationId = 0x52453452; // RE4R
    const int CurrentVersion = 2;

    internal static SqliteConnection Open(string f, SqliteOpenMode mode = SqliteOpenMode.ReadWrite)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = f, Pooling = false, ForeignKeys = true, Mode = mode }.ToString());
        c.Open();
        return c;
    }

    public static SqliteConnection OpenLibrary(Storage storage)
    {
        var db = Open(Path.Combine(storage.Database, "Library.sqlite"));
        try
        {
            using var cmd = db.CreateCommand();
            long Scalar(string sql)
            {
                cmd.CommandText = sql;
                return Convert.ToInt64(cmd.ExecuteScalar());
            }

            long revision = Scalar("PRAGMA data_version");
            long version = Scalar("PRAGMA user_version");
            long owner = Scalar("PRAGMA application_id");
            if (version > CurrentVersion)
                throw new InvalidDataException("This library requires a newer RE4R Save Manager.");
            if ((version == 0 && owner == 0) || (version == 1 && owner == ApplicationId))
            {
                ValidateLegacy(db);
                Directory.CreateDirectory(storage.LibraryBackups);
                var path = Path.Combine(storage.LibraryBackups,
                    $"RE4RSaveManager-before-schema-{CurrentVersion}-{Guid.NewGuid():N}.sqlite");
                BackupService.ExportVerified(db, path);
                Initialize(db, revision);
            }
            else if (version != CurrentVersion || owner != ApplicationId)
                throw new InvalidDataException("Unrecognized library identity or version.");

            cmd.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL";
            cmd.ExecuteNonQuery();
            return db;
        }
        catch (Exception error)
        {
            Diagnostics.Current?.Record(Operation.Migration, error);
            db.Dispose();
            throw;
        }
    }

    // A legacy library may lack tables added after the initial release. Compare
    // table layouts with the embedded baseline before writing anything to it.
    static void ValidateLegacy(SqliteConnection db)
    {
        using var model = new SqliteConnection("Data Source=:memory:");
        model.Open();
        Initialize(model);
        static Dictionary<string, string> Layout(SqliteConnection connection)
        {
            using var query = connection.CreateCommand();
            query.CommandText = """
                SELECT m.name, p.name, upper(p.type), p.pk, f."table", f."to"
                FROM sqlite_master m LEFT JOIN pragma_table_info(m.name) p
                LEFT JOIN pragma_foreign_key_list(m.name) f ON f."from"=p.name
                WHERE m.type IN ('table','trigger','view') AND m.name NOT LIKE 'sqlite_%'
                ORDER BY m.name, p.name
                """;
            using var reader = query.ExecuteReader();
            var tables = new Dictionary<string, string>();
            while (reader.Read())
            {
                var table = reader.GetString(0);
                if (reader.IsDBNull(1))
                    throw new InvalidDataException("Unexpected object in legacy library.");
                tables[table] = tables.GetValueOrDefault(table) + $"{reader[1]}:{reader[2]}:{reader[3]}:{reader[4]}:{reader[5]};";
            }
            return tables;
        }
        var expected = Layout(model);
        var actual = Layout(db);
        if (!actual.ContainsKey("saves") || !actual.ContainsKey("pictures") ||
            actual.Any(pair => expected.GetValueOrDefault(pair.Key) != pair.Value))
            throw new InvalidDataException("Unrecognized legacy library. Check the database folder.");

        using var index = db.CreateCommand();
        index.CommandText = """
            SELECT 1 FROM pragma_index_list('saves') i
            WHERE i."unique"=1 AND i.partial=0
            AND (SELECT count(*) FROM pragma_index_info(i.name))=2
            AND (SELECT name FROM pragma_index_info(i.name) WHERE seqno=0)='slot'
            AND (SELECT name FROM pragma_index_info(i.name) WHERE seqno=1)='sha'
            """;
        if (index.ExecuteScalar() == null)
            throw new InvalidDataException("Missing save version uniqueness constraint.");
    }

    // Fresh libraries are created in a temporary file. Existing libraries must
    // pass validation and backup before entering this transaction.
    internal static void Initialize(SqliteConnection db, long? revision = null)
    {
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "PRAGMA data_version";
        if (revision.HasValue && Convert.ToInt64(cmd.ExecuteScalar()) != revision.Value)
            throw new IOException("Library changed during migration backup. Retry with other writers closed.");
        cmd.CommandText = Encoding.UTF8.GetString(Resources.Read("Schema.sql"));
        cmd.ExecuteNonQuery();
        CheckRelationships(db, tx);
        cmd.CommandText = $"PRAGMA application_id={ApplicationId}; PRAGMA user_version={CurrentVersion}";
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    internal static void CheckRelationships(SqliteConnection db, SqliteTransaction? tx = null)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "PRAGMA foreign_key_check";
        if (cmd.ExecuteScalar() != null)
            throw new InvalidDataException("The library contains broken save references.");
    }
}
