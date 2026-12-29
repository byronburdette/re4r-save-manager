using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace RE4RSaveManager;

sealed partial class MetadataService(ArchiveStore store)
{
    readonly Dictionary<string, long> feeds = new();
    internal bool ProcessReports()
    {
        bool changed = false;
        void Run(int key, string source, Func<bool> read)
        {
            try
            {
                changed |= read();
                store.issues.Remove(key);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                or InvalidDataException or SqliteException)
            {
                Diagnostics.Current?.Record(Operation.Metadata, e);
                store.issues[key] = $"Metadata retry • {source} • {e.Message}";
            }
        }
        Run(400, "save events", CaptureEvents);
        Run(401, "menu", Feed);
        Run(402, "file hashes", () => { PublishFiles(); return false; });
        Run(403, "RE4RLoadedSave", CaptureLoad);
        Run(404, "startup", CaptureStartup);
        return changed;
    }

    // A timestamp identifies a native menu second, not a unique file. Check
    // both offsets, including duplicated wall times during a fall-back transition.
    int? MatchTime(int slot, string sha, long stamp, long localTicks, long reportTicks)
    {
        var session = new DateTime(reportTicks, DateTimeKind.Utc);
        var delta = NativeTime.For(stamp, session).Delta(localTicks);
        if (delta == null)
            return null;
        using var query = store.Cmd("""
            SELECT stamp FROM saves WHERE slot=$0 AND sha<>$1 AND stamp BETWEEN $2 AND $3
            """, slot, sha, stamp - 2 * TimeSpan.TicksPerDay, stamp + 2 * TimeSpan.TicksPerDay);
        using var reader = query.ExecuteReader();
        while (reader.Read())
        {
            var other = reader.GetInt64(0);
            if (NativeTime.For(other, session).Delta(localTicks) != null ||
                (delta == 1 && Math.Abs(stamp - other) < 2 * TimeSpan.TicksPerSecond))
                return null;
        }
        return delta;
    }

    JsonDocument? Report(FileInfo file, int key)
    {
        try
        {
            var doc = JsonDocument.Parse(File.ReadAllBytes(file.FullName));
            if (File.GetLastWriteTimeUtc(file.FullName) != file.LastWriteTimeUtc || !ValidReport(doc.RootElement, key))
            {
                doc.Dispose();
                throw new JsonException();
            }
            store.issues.Remove(key);
            return doc;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Diagnostics.Current?.Record(Operation.Metadata, e);
            store.issues[key] = "Retrying incomplete metadata • " + file.Name;
            return null;
        }
    }
    public bool CaptureEvents()
    {
        var changed = CaptureJournal();
        // File details can arrive before the journal has associated an event with its save.
        if (changed)
        {
            feeds.Remove(store.Data("RE4RRows0.json"));
            feeds.Remove(store.Data("RE4RRows1.json"));
        }
        return changed;
    }
    bool CaptureJournal()
    {
        bool changed = false;
        var folder = store.Data("");
        if (!Directory.Exists(folder))
            return false;
        foreach (var key in store.issues.Keys.Where(k => k >= 100 && k < 132).ToArray())
            if (!File.Exists(store.Data($"RE4RMeta{key - 100:00}.json")))
                store.issues.Remove(key);
        foreach (var path in Directory.EnumerateFiles(folder, "RE4RMeta??.json"))
        {
            var f = new FileInfo(path);
            long tick = f.LastWriteTimeUtc.Ticks;
            if (feeds.GetValueOrDefault(path) == tick)
                continue;
            if (!int.TryParse(Path.GetFileNameWithoutExtension(path)[^2..], out var seq) || seq is < 0 or > 31)
                continue;
            using var doc = Report(f, 100 + seq);
            if (doc == null)
                continue;
            var root = doc.RootElement;
            if (root.GetProperty("revision").GetInt32() != 2)
                continue;
            var r = root.GetProperty("row");
            int slot = r.GetProperty("SlotIndex").GetInt32();
            if (MenuRow.Parse(r, slot) is not MenuRow menu)
                continue;
            // Events can precede file completion. Keep trying until the slot is stable.
            if (DateTime.UtcNow.Ticks - tick < TimeSpan.TicksPerMillisecond * 300)
                continue;
            var window = TimeSpan.TicksPerSecond;
            using var candidates = store.Cmd("""
                SELECT id, stamp, fields, detail
                FROM saves
                WHERE slot = $0 AND stamp BETWEEN $1 AND $2
                ORDER BY abs(stamp - $3)
                LIMIT 2
                """, slot, tick - window, tick + window, tick);
            long id;
            string oldFields, oldDetail;
            using (var reader = candidates.ExecuteReader())
            {
                if (!reader.Read())
                {
                    if (DateTime.UtcNow.Ticks - tick > 5 * window)
                        feeds[path] = tick;
                    continue;
                }
                id = reader.GetInt64(0);
                long distance = Math.Abs(reader.GetInt64(1) - tick);
                oldFields = reader.GetString(2);
                oldDetail = reader.GetString(3);
                if (reader.Read() && (distance > window / 5 || Math.Abs(reader.GetInt64(1) - tick) - distance < window / 5))
                {
                    feeds[path] = tick;
                    continue;
                }
            }
            if (File.GetLastWriteTimeUtc(path).Ticks != tick)
                continue;
            if (oldFields != "" && !SameRow(oldFields, r))
            {
                feeds[path] = tick;
                continue;
            }
            if (oldFields != "" || oldDetail == "")
            {
                changed |= store.Campaigns.LinkCampaign(id, root, r);
                changed |= CaptureLabels(root, menu);
            }
            if (oldDetail != "")
            {
                feeds[path] = tick;
                continue;
            }
            string detail = root.TryGetProperty("detail", out var d) ? d.GetString() ?? "" : "";
            if (FileDetail.Parse(detail) is not FileDetail file || !file.Matches(menu))
                detail = "";
            if (oldFields != "" && detail == "")
            {
                feeds[path] = tick;
                continue;
            }
            store.Exec("UPDATE saves SET fields=$0,detail=$1,pattern=COALESCE($2,pattern),source='Save event' WHERE id=$3", r.GetRawText(), detail, ThumbnailMap.Resolve(r), id);
            feeds[path] = tick;
            changed = true;
        }
        return changed;
    }
    static bool SameRow(string fields, JsonElement row)
    {
        var source = JsonSerializer.Deserialize<JsonElement>(fields);
        return source.EnumerateObject().All(p => row.TryGetProperty(p.Name, out var v) && v.GetRawText() == p.Value.GetRawText()) && source.EnumerateObject().Count() == row.EnumerateObject().Count();
    }
    List<Entry> Window(int slot, long stamp, long radius)
    {
        using var c = store.Cmd("SELECT id,sha,stamp,fields,detail,pattern,source FROM saves WHERE slot=$0 AND stamp BETWEEN $1 AND $2", slot, stamp - radius, stamp + radius);
        using var r = c.ExecuteReader();
        var rows = new List<Entry>();
        while (r.Read())
            rows.Add(new(r.GetInt64(0), slot, r.GetString(1), r.GetInt64(2), r.GetString(4), r.GetString(3), r.IsDBNull(5) ? null : r.GetInt32(5), r.GetString(6), "", false));
        return rows;
    }
    // This optional cross-check never determines save identity. Match the
    // known native second exactly and discard conflicting observations.
    internal static int? ObservedPattern(JsonElement report, DateTime stamp)
    {
        if (!report.TryGetProperty("observed", out var observations) || observations.ValueKind != JsonValueKind.Object)
            return null;
        int? result = null;
        foreach (var format in ObservationFormats)
        {
            // A day-first slash date is only distinguishable from US order after day 12.
            if (format == "dd/MM/yyyy HH:mm:ss" && stamp.Day <= 12)
                continue;
            var key = stamp.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
            if (!observations.TryGetProperty(key, out var value))
                continue;
            if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int image) ||
                image is < 0 or >= 32 || result.HasValue && result != image)
                return null;
            result = image;
        }
        return result;
    }
    static readonly string[] ObservationFormats = [
        "MM/dd/yyyy HH:mm:ss", "dd/MM/yyyy HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy/MM/dd HH:mm:ss", "dd.MM.yyyy HH:mm:ss"
    ];

    bool CaptureLabels(JsonElement report, MenuRow row)
    {
        if (row.Location.CampaignCleared || !report.TryGetProperty("labels", out var labels) ||
            !Number(labels, "purpose", out int purpose) || purpose != row.Location.Purpose ||
            !labels.TryGetProperty("point", out var point) || point.ValueKind != JsonValueKind.Number ||
            !point.TryGetInt64(out long code) || code != row.Location.Gimmick)
            return false;

        // Keep the dictionary independent of raw restore fields and file identity.
        bool Add(string key, long id)
        {
            if (id is <= 0 or >= uint.MaxValue || Value(labels, key) is not { Length: > 0 and <= 512 } text ||
                string.IsNullOrWhiteSpace(text) || text.Any(char.IsControl) || text.Contains('<') ||
                text.Contains("#Rejected#", StringComparison.OrdinalIgnoreCase))
                return false;
            using var insert = store.Cmd("INSERT OR IGNORE INTO native_labels(kind,code,label) VALUES($0,$1,$2)", key, id, text.Trim());
            return insert.ExecuteNonQuery() == 1;
        }
        return Add("area", code) | Add("goal", purpose);
    }

    public bool Feed()
    {
        bool changed = false;
        for (int n = 0; n < 2; n++)
        {
            var f = new FileInfo(store.Data($"RE4RRows{n}.json"));
            if (!f.Exists)
            {
                store.issues.Remove(300 + n);
                continue;
            }
            if (feeds.GetValueOrDefault(f.FullName) == f.LastWriteTimeUtc.Ticks)
                continue;
            using var doc = Report(f, 300 + n);
            if (doc == null)
                continue;
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                continue;
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                var x = prop.Value;
                if (!int.TryParse(prop.Name, out int i) || !store.current.TryGetValue(i, out var now))
                    continue;
                if (x.ValueKind != JsonValueKind.Object || !x.TryGetProperty("stamp", out var ts) || ts.ValueKind != JsonValueKind.String ||
                   !long.TryParse(ts.GetString(), out long stamp) || stamp < 0 || stamp > DateTime.MaxValue.Ticks ||
                   !x.TryGetProperty("row", out var incoming) || MenuRow.Parse(incoming, i) is not MenuRow menu ||
                   !x.TryGetProperty("description", out var description) || description.ValueKind != JsonValueKind.String)
                    continue;
                var delta = MatchTime(i, now.sha, now.stamp, stamp, f.LastWriteTimeUtc.Ticks);
                if (delta == null)
                    continue;
                var entries = Window(i, now.stamp, 2 * TimeSpan.TicksPerSecond);
                var rec = entries.FirstOrDefault(e => e.Slot == i && e.Sha == now.sha);
                if (rec == null)
                    continue;
                // RE4R can timestamp the menu row just before the file is committed.
                if (rec.Fields != "" && !SameRow(rec.Fields, incoming))
                    continue;
                if (delta != 0 && (delta != 1 || rec.Fields == ""))
                    continue;
                var detail = x.GetProperty("description").GetString()!;
                if (rec.Detail != "" && rec.Detail != detail)
                    continue;
                if (FileDetail.Parse(detail) is not FileDetail file || !file.Matches(menu))
                    continue;
                if (!StillCurrent(i, now.sha))
                    continue;
                // Early rows outside a save event can supply display names only.
                // Both the archived row and independent file text must already match.
                if (delta != 0 && rec.Source != "Save event")
                {
                    if (rec.Detail != "")
                        changed |= CaptureLabels(x, menu);
                    continue;
                }
                changed |= CaptureLabels(x, menu);
                var observed = ObservedPattern(x, new DateTime(stamp));
                int? mapped = menu.Pattern;
                bool mismatch = mapped.HasValue && observed.HasValue && mapped != observed;
                if (mismatch)
                {
                    store.Exec("INSERT OR IGNORE INTO thumbnail_conflicts VALUES($0,$1,$2,$3,$4)",
                     menu.Location.Chapter, menu.Location.Progress,
                     menu.Location.CampaignCleared, mapped, observed);
                }
                int? pattern = mapped ?? observed ?? rec.Pattern;
                string origin = observed.HasValue && !mismatch ? "Native menu" :
                 rec.Fields != "" ? rec.Source : mapped.HasValue ? "Game image table" : "Game metadata";
                if (rec.Fields != "" && rec.Detail == detail && rec.Pattern == pattern && rec.Source == origin)
                    continue;
                store.Exec("UPDATE saves SET detail=$0,fields=$1,pattern=$2,source=$3 WHERE id=$4",
                 detail, rec.Fields == "" ? incoming.GetRawText() : rec.Fields, pattern, origin, rec.Id);
                changed = true;
            }
            feeds[f.FullName] = f.LastWriteTimeUtc.Ticks;
        }
        return changed;
    }

}
