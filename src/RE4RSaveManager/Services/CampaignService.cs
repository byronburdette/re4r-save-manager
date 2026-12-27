using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;


namespace RE4RSaveManager;

sealed class CampaignService(ArchiveStore store)
{

    internal void EnsureCampaigns() => store.Exec("""
CREATE TABLE IF NOT EXISTS origin_names(guid TEXT PRIMARY KEY, name TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS campaign_names(guid TEXT PRIMARY KEY, name TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS save_campaign(save_id INTEGER PRIMARY KEY REFERENCES saves(id), guid TEXT NOT NULL, history TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS loaded_facts(save_id INTEGER PRIMARY KEY REFERENCES saves(id) ON DELETE CASCADE, chapter INTEGER NOT NULL, save_count INTEGER NOT NULL, difficulty INTEGER NOT NULL);
CREATE INDEX IF NOT EXISTS by_campaign ON save_campaign(guid);
""");
    internal void SaveName(Microsoft.Data.Sqlite.SqliteTransaction tx, bool origin, string guid, string name)
    {
        string table = origin ? "origin_names" : "campaign_names";
        using var cmd = name.Length == 0 ? store.Cmd($"DELETE FROM {table} WHERE guid=$0", guid)
         : store.Cmd($"INSERT OR REPLACE INTO {table}(guid,name) VALUES($0,$1)", guid, name);
        cmd.Transaction = tx;
        cmd.ExecuteNonQuery();
    }
    internal bool LinkCampaign(long id, JsonElement root, JsonElement row)
    {
        if (!root.TryGetProperty("campaign", out var c) || c.ValueKind != JsonValueKind.Object)
            return false;
        bool Same(string key, string field) => c.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number &&
         v.TryGetInt32(out var n) && row.GetProperty(field).GetInt32() == n;
        if (!Same("count", "SaveCount") || !Same("difficulty", "Difficulty") || !Same("clears", "MainCampaignClearCount"))
            return false;
        string? Text(string k) => c.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        if (Text("guid") is not string guid || Text("history") is not string history)
            return false;
        var chain = history.Length == 0 ? Array.Empty<string>() : history.Split(',');
        if (chain.Length != c.GetProperty("clears").GetInt32())
            return false;
        // RE4R adds the just-completed campaign to the clear list before saving.
        // Keep the original clear count for the menu, but store ancestors only.
        if (row.TryGetProperty("JustMainCampaignCleared", out var completed) && completed.ValueKind == JsonValueKind.True &&
           chain.Length > 0 && StringComparer.OrdinalIgnoreCase.Equals(chain[^1], guid))
        {
            chain = chain[..^1];
            history = string.Join(",", chain);
        }
        var unique = new HashSet<Guid>();
        foreach (var s in chain.Append(guid))
            if (!Guid.TryParseExact(s, "N", out var key) || key == Guid.Empty || !unique.Add(key))
                return false;
        using var cmd = store.Cmd("INSERT OR IGNORE INTO save_campaign(save_id,guid,history) VALUES($0,$1,$2)", id, guid.ToLowerInvariant(), history.ToLowerInvariant());
        return cmd.ExecuteNonQuery() == 1;
    }

}
