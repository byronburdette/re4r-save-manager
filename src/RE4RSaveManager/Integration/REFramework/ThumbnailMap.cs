using System.Text.Json;


namespace RE4RSaveManager;

// Main Story only. Measured by setChapterImage on this installation.
// Research/ThumbnailTrial/Result.json records both starting-texture checks.
// Normal and chapter-clear returned identical IDs. Zero is a real pattern.
static class ThumbnailMap
{
    public static int? Resolve(JsonElement row)
    {
        if (!row.TryGetProperty("ChapterID", out var ch) || !ch.TryGetInt32(out int chapter) ||
           !row.TryGetProperty("SaveSlotProgressNo", out var p) || !p.TryGetInt32(out int progress) ||
           !row.TryGetProperty("JustMainCampaignCleared", out var clear))
            return null;
        return Resolve(chapter, progress, clear.GetBoolean());
    }
    public static int? Resolve(int chapter, int progress, bool complete)
    {
        // Main Story on the verified PC build. The completion slot bypasses
        // both lookups and uses the menu's GameClearDataUVPatternNo.
        if (complete)
            return 16;
        // LoadingTipsMessageUseData.ChapterTextureParams, keyed by _Chapter.
        // Each array is indexed by _ParamSortIndex and contains TipsTextureIDs.
        ReadOnlySpan<int> textures = chapter switch
        {
            21100 => [21101, 21100],
            21200 => [21202, 21200, 21201],
            21300 => [21301, 21302, 21300],
            22100 => [22100, 22101],
            22200 => [22200],
            22300 => [22300],
            23100 => [23100, 23101],
            23200 => [23201, 23200],
            23300 => [23300, 23301, 23302],
            24100 => [24100, 24101],
            24200 => [24201, 24200, 24202],
            24300 => [24300],
            25100 => [25101, 25100],
            25200 => [25200, 25201],
            25300 => [25300],
            25400 => [25400],
            _ => []
        };
        // Keep unknown chapters open for future builds and other campaigns.
        if (textures.IsEmpty)
            return null;
        // RE4R returns an invalid texture key for an unmatched progress number.
        // setChapterImage leaves the pattern at zero on a dictionary miss.
        if ((uint)progress >= (uint)textures.Length)
            return 0;
        return textures[progress] switch
        {
            21100 => 0,
            21200 => 1,
            21300 => 2,
            22100 => 3,
            22200 => 4,
            22300 => 5,
            23100 => 6,
            23200 => 7,
            23300 => 8,
            24100 => 9,
            24200 => 10,
            24300 => 11,
            25100 => 12,
            25200 => 13,
            25300 => 14,
            25400 => 15,
            21101 => 17,
            21202 => 18,
            21201 => 19,
            21301 => 20,
            21302 => 21,
            22101 => 22,
            23101 => 23,
            23201 => 24,
            23301 => 25,
            23302 => 26,
            24101 => 27,
            24201 => 28,
            24202 => 29,
            25101 => 30,
            25201 => 31,
            _ => 0
        };
    }
}
