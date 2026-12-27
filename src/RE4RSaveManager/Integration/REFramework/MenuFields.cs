using System.Text.Json;


namespace RE4RSaveManager;

static class MenuFields
{
    static readonly string[] NumericFields = ["SlotIndex","ChapterID","Difficulty","SaveCount",
  "MainCampaignClearCount","Stage","Purpose","SaveSlotProgressNo","LastSaveGimmickCotextID"];
    internal static bool Number(JsonElement obj, string name, out int value)
    {
        value = 0;
        return obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v) &&
         v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out value);
    }
    internal static bool ValidRow(JsonElement row, int? expected = null)
    {
        if (!Number(row, "SlotIndex", out int slot) || slot is < 0 or > 20 || expected != null && slot != expected)
            return false;
        foreach (var key in NumericFields)
        {
            if (key == "LastSaveGimmickCotextID")
            {
                if (!row.TryGetProperty(key, out var id) || id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out _))
                    return false;
            }
            else if (!Number(row, key, out _))
                return false;
        }
        return Flag("JustChapterCleared") && Flag("JustMainCampaignCleared");
        bool Flag(string key) => row.TryGetProperty(key, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False;
    }
    internal static bool TryFields(string fields, int slot, out JsonElement row)
    {
        row = default;
        if (fields == "")
            return false;
        try
        {
            row = JsonSerializer.Deserialize<JsonElement>(fields);
            return ValidRow(row, slot);
        }
        catch (JsonException) { return false; }
    }
    internal static bool ValidReport(JsonElement root, int key)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return false;
        if (key >= 300)
            return true; // Validate each menu slot independently.
        if (key >= 200)
            return ValidRow(root, key - 200);
        return Number(root, "revision", out int rev) && rev == 2 && root.TryGetProperty("row", out var row) && ValidRow(row)
         && (!root.TryGetProperty("detail", out var detail) || detail.ValueKind is JsonValueKind.String or JsonValueKind.Null);
    }
    internal static string Signature(JsonElement row) => string.Join("/", new[] { "ChapterID", "Stage", "Purpose", "SaveSlotProgressNo", "LastSaveGimmickCotextID", "JustMainCampaignCleared", "JustChapterCleared" }.Select(k => row.GetProperty(k).ToString()));
}
