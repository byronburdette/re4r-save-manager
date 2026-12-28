using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;


namespace RE4RSaveManager;

sealed partial class MetadataService
{

    Dictionary<int, string>? published;
    internal void PublishFiles()
    {
        if (!File.Exists(store.Observer.ScriptPath) || !Directory.Exists(store.Data("")))
            return;
        if (published != null && published.Count == store.current.Count && store.current.All(k => published.GetValueOrDefault(k.Key) == k.Value.sha))
            return;
        Write(store.Data("ONCurrentFiles.json"), JsonSerializer.SerializeToUtf8Bytes(store.current.ToDictionary(k => "s" + k.Key, k => k.Value.sha)));
        published = store.current.ToDictionary(k => k.Key, k => k.Value.sha);
    }
    internal bool CaptureLoad()
    {
        var f = new FileInfo(store.Data("ONLoadedSave.json"));
        if (!f.Exists || f.Length > 65536 || feeds.GetValueOrDefault(f.FullName) == f.LastWriteTimeUtc.Ticks)
            return false;
        long tick = f.LastWriteTimeUtc.Ticks;
        if (DateTime.UtcNow.Ticks - tick < TimeSpan.TicksPerMillisecond * 100)
            return false;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(f.FullName));
        if (File.GetLastWriteTimeUtc(f.FullName).Ticks != tick)
            return false;
        bool added = AcceptLoad(doc.RootElement);
        feeds[f.FullName] = tick;
        return added;
    }
    internal bool AcceptLoad(JsonElement e)
    {
        static string? Text(JsonElement x, string key) => x.ValueKind == JsonValueKind.Object && x.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        if (!Number(e, "slot", out int slot) || slot is < 0 or > 20 || !Number(e, "loaded", out int loaded) || slot != loaded ||
           !store.current.TryGetValue(slot, out var now) || Text(e, "sha") != now.sha ||
           !e.TryGetProperty("campaign", out var c) || Text(c, "guid") is not string guid || Text(e, "started") != guid ||
           !Number(c, "count", out int count) || count < 0 || !Number(c, "clears", out int clears) || clears is < 0 or > 1000 ||
           !Number(c, "difficulty", out int diff) || diff is < 0 or > 100 ||
           !Number(e, "chapter", out int chapter) || ThumbnailMap.Resolve(chapter, 0, false) == null)
            return false;
        var live = Read(store.Name(slot), false);
        if (live.stamp != now.stamp || Hash(live.bytes) != now.sha)
            return false;
        using var query = store.Cmd("SELECT id,fields,detail FROM saves WHERE slot=$0 AND sha=$1", slot, now.sha);
        long id;
        string fields, detail;
        using (var reader = query.ExecuteReader())
        {
            if (!reader.Read())
                return false;
            id = reader.GetInt64(0);
            fields = reader.GetString(1);
            detail = reader.GetString(2);
        }
        // Loaded values may fill a display gap, but must never become a synthetic restore row.
        var row = JsonSerializer.SerializeToElement(new
        {
            SaveCount = count,
            MainCampaignClearCount = clears,
            Difficulty = diff
        });
        if (fields != "")
        {
            if (ParseFields(fields, slot, out row) is not MenuRow menu || menu.Location.Chapter != chapter)
                return false;
        }
        if (detail != "")
        {
            var lines = detail.Replace("\r", "").Split('\n');
            if (!lines.Contains("Times Saved: " + count) || !lines.Contains("Number of Playthroughs: " + (clears + 1)))
                return false;
        }
        bool added = store.Campaigns.LinkCampaign(id, e, row);
        if (fields != "" || detail != "")
            return added;
        using var facts = store.Cmd("""
   INSERT OR IGNORE INTO loaded_facts(save_id,chapter,save_count,difficulty)
   SELECT save_id,$1,$2,$3 FROM save_campaign WHERE save_id=$0 AND guid=$4 AND history=$5
   """, id, chapter, count, diff, guid, Text(c, "history") ?? "!");
        return facts.ExecuteNonQuery() == 1 || added;
    }

}
