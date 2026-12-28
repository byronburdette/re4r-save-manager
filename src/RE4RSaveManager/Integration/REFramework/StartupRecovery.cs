using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;


namespace RE4RSaveManager;

sealed partial class MetadataService
{

    string session = "", ticket = "";
    Dictionary<int, string> requested = new();
    long expires;
    static string? Value(JsonElement x, string name) => x.ValueKind == JsonValueKind.Object &&
     x.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    bool StillCurrent(int slot, string sha)
    {
        if (!store.current.TryGetValue(slot, out var now) || now.sha != sha)
            return false;
        try
        {
            var live = Read(store.Name(slot), false);
            return live.stamp == now.stamp && Hash(live.bytes) == sha;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // The watcher owns slot retries. A transient writer cannot vouch for this report.
            return false;
        }
    }
    // System rows can belong to the previous contents of a restored slot. Require
    // independent file information and retain any previously verified fields.
    bool MergeStartup(int slot, string sha, JsonElement item, long id, string fields, string detail, long reportTicks)
    {
        if (!item.TryGetProperty("row", out var row) || !ValidRow(row, slot) ||
           !item.TryGetProperty("restored", out var restored) || restored.ValueKind != JsonValueKind.False ||
           fields != "" && !SameRow(fields, row))
            return false;
        var text = Value(item, "detail");
        bool exactFile = false;
        if (!string.IsNullOrEmpty(text))
        {
            if (!long.TryParse(Value(item, "stamp"), out var stamp) || stamp < 0 || stamp > DateTime.MaxValue.Ticks)
                return false;
            var delta = MatchTime(slot, sha, store.current[slot].stamp, stamp, reportTicks);
            exactFile = delta == 0;
            if (delta == null || detail != "" && detail != text)
                return false;
        }
        else
            text = detail;
        if (string.IsNullOrEmpty(text) || fields != "" && detail != "")
            return false;
        var lines = text.Replace("\r", "").Split('\n');
        int chapter = row.GetProperty("ChapterID").GetInt32();
        // Chapter groups start at 21100, 22100, ... with three chapters per group until the final group.
        int number = (chapter / 1000 - 21) * 3 + chapter / 100 % 10;
        if (!lines.Contains("CHAPTER " + number) || !lines.Contains("Times Saved: " + row.GetProperty("SaveCount")) ||
           !lines.Contains("Number of Playthroughs: " + (row.GetProperty("MainCampaignClearCount").GetInt32() + 1)) ||
           ThumbnailMap.Resolve(row) is not int image)
            return false;
        if (fields == "")
        {
            // Match the description to previously confirmed native metadata. Reject
            // ambiguous objectives (e.g. two Merchant Hideout progress numbers).
            var labels = lines.Where(x => x.StartsWith("Area: ") || x.StartsWith("Goal: ") || x.StartsWith("Game Mode: ")).ToArray();
            if (labels.Length < 3 && !row.GetProperty("JustMainCampaignCleared").GetBoolean())
                return false;
            if (!labels.Any(x => x.StartsWith("Game Mode: ")))
                return false;
            using var peers = store.Cmd("SELECT fields,detail,slot FROM saves WHERE fields<>'' AND detail<>'' AND detail LIKE $0",
              "%CHAPTER " + number + "%");
            using var reader = peers.ExecuteReader();
            bool found = false;
            while (reader.Read())
            {
                var other = reader.GetString(1).Replace("\r", "").Split('\n');
                if (!other.Contains("CHAPTER " + number) || !labels.All(other.Contains))
                    continue;
                if (!TryFields(reader.GetString(0), reader.GetInt32(2), out var prior))
                    continue;
                if (Signature(prior) != Signature(row) || prior.GetProperty("Difficulty").GetInt32() != row.GetProperty("Difficulty").GetInt32())
                    return false;
                found = true;
            }
            reader.Close();
            if (!found)
            {
                // A first visit has no location peer. Require an exact native file
                // timestamp, a single version in this slot and a known difficulty label.
                if (!exactFile)
                    return false;
                using var versions = store.Cmd("SELECT COUNT(*) FROM saves WHERE slot=$0", slot);
                if (Convert.ToInt64(versions.ExecuteScalar()) != 1)
                    return false;
                using var modes = store.Cmd("SELECT fields,slot,detail FROM saves WHERE fields<>'' AND detail<>''");
                using var modeReader = modes.ExecuteReader();
                string mode = labels.First(x => x.StartsWith("Game Mode: "));
                bool verified = false;
                while (modeReader.Read())
                {
                    if (!modeReader.GetString(2).Replace("\r", "").Split('\n').Contains(mode))
                        continue;
                    if (!TryFields(modeReader.GetString(0), modeReader.GetInt32(1), out var example))
                        continue;
                    if (example.GetProperty("Difficulty").GetInt32() != row.GetProperty("Difficulty").GetInt32())
                        return false;
                    verified = true;
                }
                if (!verified)
                    return false;
            }
        }
        if (!StillCurrent(slot, sha))
            return false;
        using var update = store.Cmd("""
   UPDATE saves SET detail=$0,fields=$1,pattern=$2,source=CASE WHEN fields='' THEN 'Startup menu' ELSE source END
   WHERE id=$3 AND sha=$4 AND fields=$5 AND detail=$6 AND (pattern IS NULL OR pattern=$2)
   """, text, fields == "" ? row.GetRawText() : fields, image, id, sha, fields, detail);
        return update.ExecuteNonQuery() == 1;
    }
    // The game's file description can be timestamped one second before the
    // final write. Only attest that exact second for this launch's verified file.
    string? ConfirmMenuTime(int slot, JsonElement item, string fields, string detail, long archived, long report)
    {
        var now = store.current[slot];
        if (slot == 0 || archived != now.stamp || detail.Length == 0 || Value(item, "detail") != detail ||
            !item.TryGetProperty("restored", out var restored) || restored.ValueKind != JsonValueKind.True ||
            !long.TryParse(Value(item, "stamp"), out var local) || local < 0 || local > DateTime.MaxValue.Ticks ||
            !TryFields(fields, slot, out _) || MatchTime(slot, now.sha, now.stamp, local, report) != 1)
            return null;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(store.Data($"ONArchive{slot}.json")));
            var plan = doc.RootElement;
            if (!Number(plan, "slot", out var expected) || expected != slot || Value(plan, "detail") != detail ||
                !plan.TryGetProperty("row", out var row) || !ValidRow(row, slot) || !SameRow(fields, row) ||
                !long.TryParse(Value(plan, "stamp"), out var second) ||
                NativeTime.For(archived, new DateTime(report, DateTimeKind.Utc)).Saved != second ||
                !StillCurrent(slot, now.sha))
                return null;
            return (local / TimeSpan.TicksPerSecond).ToString();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    internal bool CaptureStartup()
    {
        foreach (var key in store.issues.Keys.Where(k => k is >= 500 and <= 520).ToArray())
            if (Environment.TickCount64 > expires || !File.Exists(store.Data($"ONRecovered{key - 500}.json")))
                store.issues.Remove(key);
        var file = new FileInfo(store.Data("ONStartup.json"));
        if (!file.Exists || file.Length > 262144)
            return false;
        long tick = file.LastWriteTimeUtc.Ticks;
        var age = DateTime.UtcNow.Ticks - tick;
        if (age < TimeSpan.TicksPerMillisecond * 100 || age > TimeSpan.TicksPerMinute * 5)
            return false;
        bool changed = false;
        if (feeds.GetValueOrDefault(file.FullName) != tick)
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file.FullName));
            var root = doc.RootElement;
            if (Value(root, "session") is not { Length: > 0 and < 160 } token ||
               !root.TryGetProperty("slots", out var boot) || boot.ValueKind != JsonValueKind.Object)
                return false;
            var jobs = new Dictionary<int, string>();
            var confirmed = new Dictionary<string, object>();
            foreach (var (slot, now) in store.current)
            {
                if (now.stamp > tick)
                    continue;
                using var cmd = store.Cmd("""
     SELECT id,fields,detail,sc.guid,stamp FROM saves LEFT JOIN save_campaign sc ON sc.save_id=saves.id
     WHERE slot=$0 AND sha=$1
     """, slot, now.sha);
                using var rd = cmd.ExecuteReader();
                if (!rd.Read())
                    continue;
                long id = rd.GetInt64(0);
                string fields = rd.GetString(1), detail = rd.GetString(2);
                bool missing = rd.IsDBNull(3);
                long archived = rd.GetInt64(4);
                rd.Close();
                if (boot.TryGetProperty("s" + slot, out var item) && item.ValueKind == JsonValueKind.Object)
                {
                    if (fields == "" || detail == "")
                        changed |= MergeStartup(slot, now.sha, item, id, fields, detail, tick);
                    else if (ConfirmMenuTime(slot, item, fields, detail, archived, tick) is string stamp)
                        confirmed["s" + slot] = new { stamp, now.sha };
                }
                if (missing && StillCurrent(slot, now.sha))
                    jobs[slot] = now.sha;
            }
            ticket = Guid.NewGuid().ToString("N");
            session = token;
            requested = jobs;
            expires = Environment.TickCount64 + 300000;
            Write(store.Data("ONMissing.json"), JsonSerializer.SerializeToUtf8Bytes(new
            {
                session,
                ticket,
                confirmed,
                slots = jobs.ToDictionary(x => "s" + x.Key, x => x.Value)
            }));
            feeds[file.FullName] = tick;
        }
        if (Environment.TickCount64 > expires)
            return changed;
        foreach (var (slot, sha) in requested.ToArray())
        {
            var f = new FileInfo(store.Data($"ONRecovered{slot}.json"));
            if (!f.Exists || f.Length > 65536 || f.LastWriteTimeUtc.Ticks < tick || DateTime.UtcNow.Ticks - f.LastWriteTimeUtc.Ticks < TimeSpan.TicksPerMillisecond * 100)
                continue;
            using var doc = Report(f, 500 + slot);
            if (doc == null)
                continue;
            var e = doc.RootElement;
            if (Value(e, "ticket") != ticket || Value(e, "session") != session || Value(e, "sha") != sha ||
               !Number(e, "slot", out int actual) || actual != slot || !e.TryGetProperty("completed", out var ok) || ok.ValueKind != JsonValueKind.True)
                continue;
            if (StillCurrent(slot, sha))
                changed |= AcceptRecovery(e, slot, sha);
            requested.Remove(slot);
        }
        return changed;
    }
    bool AcceptRecovery(JsonElement e, int slot, string sha)
    {
        using var cmd = store.Cmd("SELECT id,fields,detail FROM saves WHERE slot=$0 AND sha=$1 AND id NOT IN (SELECT save_id FROM save_campaign)", slot, sha);
        using var rd = cmd.ExecuteReader();
        if (!rd.Read())
            return false;
        long id = rd.GetInt64(0);
        string fields = rd.GetString(1), detail = rd.GetString(2);
        rd.Close();
        if (!e.TryGetProperty("campaign", out var c) || !Number(c, "count", out int count) || count < 0 ||
           !Number(c, "clears", out int clears) || clears is < 0 or > 1000 || !Number(c, "difficulty", out int diff) || diff is < 0 or > 100)
            return false;
        if (detail != "")
        {
            var lines = detail.Replace("\r", "").Split('\n');
            if (!lines.Contains("Times Saved: " + count) || !lines.Contains("Number of Playthroughs: " + (clears + 1)))
                return false;
        }
        // A missing menu row cannot attest completion. Never infer a self-link.
        if (fields == "")
            return store.Campaigns.LinkCampaign(id, e, JsonSerializer.SerializeToElement(new
            {
                SaveCount = count,
                MainCampaignClearCount = clears,
                Difficulty = diff
            }));
        return TryFields(fields, slot, out var row) && store.Campaigns.LinkCampaign(id, e, row);
    }

}
