using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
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
    public Settings Settings
    {
        get; private set;
    }
    public void SaveSettings(Settings next)
    {
        next.Save(Root);
        Settings = next;
    }
    public string Plugin => Path.Combine(paths.Framework, "autorun", "RE4RSaveManager.lua");
    internal string Data(string file) => Path.Combine(paths.Framework, "data", file);
    public string Name(int n) => Path.Combine(paths.Saves, n switch { 0 => "data000.bin", >= 1 and <= 20 => $"data{n:000}Slot.bin", _ => throw new InvalidDataException() });

    public ArchiveStore(string root, Paths config, Settings? settings = null)
    {
        Root = root;
        paths = config;
        Settings = settings ?? Settings.Defaults(root, config);
        if (!Directory.Exists(paths.Saves))
            throw new DirectoryNotFoundException(paths.Saves);
        db = Open(Path.Combine(Settings.Storage.Database, "Library.sqlite"));
        Campaigns = new(this);
        Backups = new(this);
        Restores = new(this);
        RecycleBin = new(this);
        Metadata = new(this);
        Campaigns.EnsureCampaigns();
        Exec("CREATE TABLE IF NOT EXISTS thumbnail_conflicts(chapter INTEGER,progress INTEGER,complete INTEGER,expected INTEGER,observed INTEGER,PRIMARY KEY(chapter,progress,complete,expected,observed));");
        Exec("CREATE TABLE IF NOT EXISTS recycled(save_id INTEGER PRIMARY KEY REFERENCES saves(id),deleted_at INTEGER NOT NULL);");
        Exec("CREATE TABLE IF NOT EXISTS annotations(save_id INTEGER PRIMARY KEY REFERENCES saves(id), tags TEXT NOT NULL, notes TEXT NOT NULL)");
        Exec("PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; CREATE INDEX IF NOT EXISTS slot_time ON saves(slot,stamp); CREATE INDEX IF NOT EXISTS cards ON saves(stamp DESC,id DESC,slot,sha,detail,fields,pattern,source,label,star)");
    }
    internal static SqliteConnection Open(string f)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = f, Pooling = false, Mode = SqliteOpenMode.ReadWrite }.ToString());
        c.Open();
        return c;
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
    public List<Entry> List(bool bin = false)
    {
        using var c = Cmd("SELECT id,slot,sha,stamp,detail,fields,pattern,source,label,star, tags, notes, sc.guid, sc.history, cn.name, roots.name,lf.chapter,lf.save_count,lf.difficulty FROM saves INDEXED BY cards LEFT JOIN loaded_facts lf ON lf.save_id=saves.id LEFT JOIN annotations ON annotations.save_id=saves.id LEFT JOIN save_campaign sc ON sc.save_id=saves.id LEFT JOIN campaign_names cn ON cn.guid=sc.guid LEFT JOIN origin_names roots ON roots.guid=CASE WHEN sc.history='' THEN sc.guid ELSE substr(sc.history,1,32) END LEFT JOIN recycled b ON b.save_id=saves.id " + (bin ? "WHERE b.save_id IS NOT NULL ORDER BY b.deleted_at DESC,id DESC" : "WHERE b.save_id IS NULL ORDER BY stamp DESC,id DESC"));
        using var r = c.ExecuteReader();
        var rows = new List<Entry>();
        while (r.Read())
        {
            bool recovered = !r.IsDBNull(16) && r.GetString(4) == "" && r.GetString(5) == "" && !r.IsDBNull(12);
            int number = recovered ? Array.IndexOf(new[] { 21100, 21200, 21300, 22100, 22200, 22300, 23100, 23200, 23300, 24100, 24200, 24300, 25100, 25200, 25300, 25400 }, r.GetInt32(16)) + 1 : 0;
            rows.Add(new(r.GetInt64(0), r.GetInt32(1), r.GetString(2), r.GetInt64(3), r.GetString(4), r.GetString(5), r.IsDBNull(6) ? null : r.GetInt32(6), r.GetString(7), r.GetString(8), r.GetBoolean(9))
            {
                LoadedCount = recovered ? r.GetInt32(17) : null,
                MatchedChapter = number > 0 ? "Chapter " + number : null,
                MatchedMode = recovered && r.GetInt32(18) == 40 ? "PROFESSIONAL" : null,
                Campaign = r.IsDBNull(12) ? "" : r.GetString(12),
                History = r.IsDBNull(13) ? "" : r.GetString(13),
                OriginName = r.IsDBNull(15) ? "" : r.GetString(15),
                CustomName = r.IsDBNull(14) ? "" : r.GetString(14),
                Tags = r.IsDBNull(10) ? "" : r.GetString(10),
                Notes = r.IsDBNull(11) ? "" : r.GetString(11)
            });
        }
        r.Close();
        // Older libraries may have fields but no stored thumbnail.
        for (int i = 0; i < rows.Count; i++)
        {
            var e = rows[i];
            if (e.Fields == "")
                continue;
            if (!TryFields(e.Fields, e.Slot, out var parsed))
            {
                rows[i] = e with
                {
                    Fields = ""
                };
                continue;
            }
            if (ThumbnailMap.Resolve(parsed) is int id && id != e.Pattern)
                rows[i] = e with
                {
                    Pattern = id
                };
        }
        // Derive only evidence-backed display values. Keep the exact file description separate.
        if (!rows.Any(e => e.Detail == "" && e.Fields != ""))
            return rows;
        var places = new Dictionary<string, HashSet<(string place, string chapter, string goal)>>();
        var modes = new Dictionary<int, HashSet<string>>();
        foreach (var e in rows.Where(e => e.Fields != "" && e.Detail != "").DistinctBy(e => (e.Fields, e.Detail)))
        {
            var row = JsonSerializer.Deserialize<JsonElement>(e.Fields);
            int id = row.GetProperty("Difficulty").GetInt32();
            if (!modes.TryGetValue(id, out var names))
                modes[id] = names = new();
            if (e.Mode != "")
                names.Add(e.Mode);
            if (e.Part("Area:") == "")
                continue;
            string key = Signature(row);
            if (!places.TryGetValue(key, out var choices))
                places[key] = choices = new();
            choices.Add((e.Place, e.Chapter, e.Part("Goal:")));
        }
        for (int i = 0; i < rows.Count; i++)
        {
            var e = rows[i];
            if (e.Fields == "" || e.Detail != "")
                continue;
            var row = JsonSerializer.Deserialize<JsonElement>(e.Fields);
            if (places.TryGetValue(Signature(row), out var choices) && choices.Count == 1)
            {
                var choice = choices.First();
                e = e with
                {
                    MatchedPlace = choice.place,
                    MatchedChapter = choice.chapter,
                    MatchedGoal = choice.goal
                };
            }
            if (modes.TryGetValue(row.GetProperty("Difficulty").GetInt32(), out var names) && names.Count == 1)
                e = e with
                {
                    MatchedMode = names.First()
                };
            rows[i] = e;
        }
        return rows;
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
    internal bool Put(int slot, long stamp, byte[] b, string sha)
    {
        using var c = Cmd("INSERT OR IGNORE INTO saves(slot,stamp,bytes,sha) VALUES($0,$1,$2,$3)", slot, stamp, b, sha);
        return c.ExecuteNonQuery() == 1;
    }
    readonly Dictionary<int, (long, long)> seen = new();
    internal readonly Dictionary<int, (long stamp, string sha)> current = new();
    public bool Live(Entry e) => current.TryGetValue(e.Slot, out var pair) && pair.sha == e.Sha;
    internal readonly Dictionary<int, string> issues = new();
    public string Warning => string.Join(" • ", issues.Values.Distinct().Take(3));
    public bool Scan(bool force = false)
    {
        bool changed = false;
        for (int i = 0; i <= 20; i++)
            changed |= ScanSlot(i, force);
        return changed;
    }
    internal bool ScanSlot(int i, bool force)
    {
        try
        {
            var f = new FileInfo(Name(i));
            if (!f.Exists)
            {
                seen.Remove(i);
                issues.Remove(i);
                return current.Remove(i);
            }
            var key = (f.LastWriteTimeUtc.Ticks, f.Length);
            if (!force && seen.GetValueOrDefault(i) == key)
                return false;
            var (t, b) = Read(f.FullName, false);
            var h = Hash(b);
            var second = Read(f.FullName, false);
            if (second.stamp != t || !second.bytes.AsSpan().SequenceEqual(b))
                throw new IOException("Save in progress");
            var changed = current.GetValueOrDefault(i) != (t, h);
            // Two reads can agree while the game is paused halfway through a write.
            // Probe only at commit time, releasing the handle before any database work.
            if (changed)
            {
                using var probe = File.OpenHandle(f.FullName, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                if (RandomAccess.GetLength(probe) != b.Length || File.GetLastWriteTimeUtc(probe).Ticks != t)
                    throw new IOException("Save still changing");
            }
            if (changed)
            {
                if (!Put(i, t, b, h))
                    Fetch(i, h);
                // If this version has returned to disk, put it back in the main library.
                Exec("DELETE FROM recycled WHERE save_id=(SELECT id FROM saves WHERE slot=$0 AND sha=$1)", i, h);
                current[i] = (t, h);
            }
            seen[i] = (t, b.Length);
            issues.Remove(i);
            return changed;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or SqliteException)
        {
            seen.Remove(i);
            issues[i] = $"Slot {i} • capture retrying • {e.Message}";
            return current.Remove(i);
        }
    }
    public void Install()
    {
        Closed();
        var b = Resources.Read("Observer.lua");
        if (File.Exists(Path.Combine(paths.Framework, "autorun", "ONArchive.lua")))
            throw new IOException("An older ONArchive.lua is still installed. Move it out of autorun before enabling this version.");
        if (File.Exists(Plugin))
        {
            if (!File.ReadAllBytes(Plugin).SequenceEqual(b))
                throw new IOException("Different RE4RSaveManager.lua already installed");
            return;
        }
        Write(Plugin, b, replace: false);
    }
}
