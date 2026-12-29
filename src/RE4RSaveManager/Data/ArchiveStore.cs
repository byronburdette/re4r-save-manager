using System.IO;
using Microsoft.Data.Sqlite;

namespace RE4RSaveManager;

sealed class ArchiveStore : IDisposable
{
    internal readonly SqliteConnection db;
    internal readonly Paths paths;
    internal BackupService Backups
    {
        get;
    }
    internal RestoreService Restores
    {
        get;
    }
    internal RecycleBinService RecycleBin
    {
        get;
    }
    internal MetadataService Metadata
    {
        get;
    }
    internal CampaignService Campaigns
    {
        get;
    }
    public void SetFavorite(long id, bool favorite) => Exec("UPDATE saves SET star=$0 WHERE id=$1", favorite ? 1 : 0, id);
    public readonly string Root;
    public SettingsStore Preferences
    {
        get;
    }
    internal string Data(string file) => Path.Combine(paths.Framework, "data", file);
    public string Name(int n) => Path.Combine(paths.Saves, n switch { 0 => "data000.bin", >= 1 and <= 20 => $"data{n:000}Slot.bin", _ => throw new InvalidDataException() });

    public ArchiveStore(string root, Paths config, Settings? settings = null)
    {
        Root = root;
        paths = config;
        Capture = new(this);
        Observer = new(root, config.Framework);
        Preferences = new(root, settings ?? Settings.Defaults(root, config));
        if (!Directory.Exists(paths.Saves))
            throw new DirectoryNotFoundException(paths.Saves);
        db = DatabaseMigrator.OpenLibrary(Preferences.Current.Storage);
        Campaigns = new(this);
        Backups = new(this);
        Restores = new(this);
        RecycleBin = new(this);
        Metadata = new(this);
    }
    public void Dispose() => db.Dispose();
    internal SqliteCommand Cmd(string sql, params object?[] a)
    {
        var c = db.CreateCommand();
        c.CommandText = sql;
        for (int i = 0; i < a.Length; i++)
            c.Parameters.AddWithValue("$" + i, a[i] ?? DBNull.Value);
        return c;
    }
    public void Exec(string sql, params object?[] a)
    {
        using var c = Cmd(sql, a);
        c.ExecuteNonQuery();
    }
    public void Annotate(long id, string label, string tags, string notes, Entry? prior = null, string? campaign = null, string? origin = null)
    {
        using var tx = db.BeginTransaction();
        using var c = Cmd("UPDATE saves SET label=$0 WHERE id=$1", label, id);
        c.Transaction = tx;
        if (c.ExecuteNonQuery() != 1)
            throw new InvalidDataException("Version unavailable");
        using var a = Cmd("INSERT OR REPLACE INTO annotations(save_id,tags,notes) VALUES($0,$1,$2)", id, tags, notes);
        a.Transaction = tx;
        a.ExecuteNonQuery();
        if (prior != null && prior.Campaign != "")
        {
            if (campaign != null && campaign != prior.CustomName)
                Campaigns.SaveName(tx, false, prior.Campaign, campaign);
            if (origin != null && origin != prior.OriginName)
                Campaigns.SaveName(tx, true, prior.Origin, origin);
        }
        tx.Commit();
    }
    public List<Entry> List(bool bin = false, Func<long, Entry?>? prior = null)
    {
        const string query = """
            SELECT id,slot,sha,stamp,detail,fields,pattern,source,label,star,tags,notes,
                   sc.guid,sc.history,cn.name,roots.name,lf.chapter,lf.save_count,lf.difficulty
            FROM saves INDEXED BY cards
            LEFT JOIN loaded_facts lf ON lf.save_id=saves.id
            LEFT JOIN annotations ON annotations.save_id=saves.id
            LEFT JOIN save_campaign sc ON sc.save_id=saves.id
            LEFT JOIN campaign_names cn ON cn.guid=sc.guid
            LEFT JOIN origin_names roots ON roots.guid=CASE WHEN sc.history='' THEN sc.guid ELSE substr(sc.history,1,32) END
            LEFT JOIN recycled b ON b.save_id=saves.id
            """;
        using var c = Cmd(query + (bin ? " WHERE b.save_id IS NOT NULL ORDER BY b.deleted_at DESC,id DESC"
            : " WHERE b.save_id IS NULL ORDER BY stamp DESC,id DESC"));
        using var r = c.ExecuteReader();
        var rows = new List<Entry>();
        while (r.Read())
        {
            var entry = new Entry(r.GetInt64(0), r.GetInt32(1), r.GetString(2), r.GetInt64(3), r.GetString(4),
                r.GetString(5), r.IsDBNull(6) ? null : r.GetInt32(6), r.GetString(7), r.GetString(8), r.GetBoolean(9))
            {
                Campaign = r.IsDBNull(12) ? "" : r.GetString(12),
                History = r.IsDBNull(13) ? "" : r.GetString(13),
                OriginName = r.IsDBNull(15) ? "" : r.GetString(15),
                CustomName = r.IsDBNull(14) ? "" : r.GetString(14),
                Tags = r.IsDBNull(10) ? "" : r.GetString(10),
                Notes = r.IsDBNull(11) ? "" : r.GetString(11)
            };
            rows.Add(r.IsDBNull(16) ? entry :
                MenuProjection.WithLoadedFacts(entry, r.GetInt32(16), r.GetInt32(17), r.GetInt32(18)));
        }
        r.Close();
        var labels = new Dictionary<(string, long), string>();
        using var names = Cmd("SELECT kind,code,label FROM native_labels");
        using var reader = names.ExecuteReader();
        while (reader.Read())
            labels[(reader.GetString(0), reader.GetInt64(1))] = reader.GetString(2);
        return MenuProjection.Apply(rows, prior, labels);
    }
    public byte[] Picture(int n)
    {
        using var c = Cmd("SELECT png,sha FROM pictures WHERE pattern=$0", n);
        using var r = c.ExecuteReader();
        if (!r.Read() || Hash((byte[])r[0]) != r.GetString(1))
            throw new InvalidDataException("Image verification failed");
        return (byte[])r[0];
    }
    internal byte[] Fetch(int slot, string sha)
    {
        using var c = Cmd("SELECT bytes FROM saves WHERE slot=$0 AND sha=$1", slot, sha);
        var b = (byte[]?)c.ExecuteScalar() ?? throw new InvalidDataException("Missing save");
        Validate(b);
        if (Hash(b) != sha)
            throw new InvalidDataException("Save checksum mismatch");
        return b;
    }
    internal void ArchiveCurrent(int slot, long stamp, byte[] bytes, string sha)
    {
        if (!Put(slot, stamp, bytes, sha))
            Fetch(slot, sha);
        // A version on disk belongs in the main library even if it had been recycled.
        Exec("DELETE FROM recycled WHERE save_id=(SELECT id FROM saves WHERE slot=$0 AND sha=$1)", slot, sha);
    }

    internal bool Put(int slot, long stamp, byte[] b, string sha)
    {
        using var c = Cmd("INSERT OR IGNORE INTO saves(slot,stamp,bytes,sha) VALUES($0,$1,$2,$3)", slot, stamp, b, sha);
        return c.ExecuteNonQuery() == 1;
    }
    internal readonly Dictionary<int, (long stamp, string sha)> current = new();
    public bool Live(Entry e) => current.TryGetValue(e.Slot, out var pair) && pair.sha == e.Sha;
    internal readonly Dictionary<int, string> issues = new();
    public string Warning => string.Join(" • ", issues.Values.Distinct().Take(3));
    public ObserverInstaller Observer
    {
        get;
    }
    public SaveCapture Capture
    {
        get;
    }
}
