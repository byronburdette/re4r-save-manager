using System.Text.Json;

namespace RE4RSaveManager;

static class MenuFields
{
    internal static bool Number(JsonElement obj, string name, out int value)
    {
        value = 0;
        return obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v) &&
         v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out value);
    }
    internal static bool ValidRow(JsonElement row, int? expected = null) => MenuRow.Parse(row, expected) != null;

    internal static bool TryFields(string fields, int slot, out JsonElement row)
    {
        return ParseFields(fields, slot, out row) != null;
    }
    internal static MenuRow? ParseFields(string fields, int slot, out JsonElement row)
    {
        row = default;
        if (fields == "")
            return null;
        try
        {
            row = JsonSerializer.Deserialize<JsonElement>(fields);
            return MenuRow.Parse(row, slot);
        }
        catch (JsonException) { return null; }
    }
    internal static bool ValidReport(JsonElement root, int key)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return false;
        if (key >= 300)
            return true; // Validate each menu slot independently.
        return Number(root, "revision", out int rev) && rev == 2 && root.TryGetProperty("row", out var row) && ValidRow(row)
         && (!root.TryGetProperty("detail", out var detail) || detail.ValueKind is JsonValueKind.String or JsonValueKind.Null);
    }
}

// Keep the raw JSON for exact restore comparisons, including future game fields.
readonly record struct MenuLocation(int Chapter, int Stage, int Purpose, int Progress, long Gimmick,
    bool CampaignCleared, bool ChapterCleared);

readonly record struct MenuRow(MenuLocation Location, int Difficulty, int SaveCount, int Clears)
{
    public static string? DifficultyName(int? id) => id switch
    {
        10 => "ASSISTED",
        20 => "STANDARD",
        30 => "HARDCORE",
        40 => "PROFESSIONAL",
        _ => null
    };

    public int? Pattern => ThumbnailMap.Resolve(Location.Chapter, Location.Progress, Location.CampaignCleared);

    public static MenuRow? Parse(JsonElement row, int? expected = null)
    {
        if (!Number(row, "SlotIndex", out int slot) || slot is < 0 or > 20 || expected != null && expected != slot ||
            !Number(row, "ChapterID", out int chapter) || !Number(row, "Stage", out int stage) ||
            !Number(row, "Purpose", out int purpose) || !Number(row, "SaveSlotProgressNo", out int progress) ||
            !Number(row, "Difficulty", out int difficulty) || !Number(row, "SaveCount", out int count) ||
            !Number(row, "MainCampaignClearCount", out int clears) ||
            !row.TryGetProperty("LastSaveGimmickCotextID", out var id) || id.ValueKind != JsonValueKind.Number ||
            !id.TryGetInt64(out long gimmick) || !Flag("JustMainCampaignCleared", out var complete) ||
            !Flag("JustChapterCleared", out var end))
            return null;
        return new(new(chapter, stage, purpose, progress, gimmick, complete.GetBoolean(), end.GetBoolean()),
            difficulty, count, clears);

        bool Flag(string key, out JsonElement value) => row.TryGetProperty(key, out value) &&
            value.ValueKind is JsonValueKind.True or JsonValueKind.False;
    }
}
