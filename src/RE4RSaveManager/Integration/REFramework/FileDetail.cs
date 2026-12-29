using System.Globalization;

namespace RE4RSaveManager;

// The file's own description is independent of the system menu cache.
// Only recognize the two measured layouts. Never extract arbitrary numbers
// from a location, objective, duration or other translated text.
internal readonly record struct FileDetail(string Mode, int Count, int Chapter, string Area, string Goal, int Run)
{
    public bool Matches(int count, int clears) => Count == count && Run == (long)clears + 1;

    public bool Matches(MenuRow row) => Matches(row.SaveCount, row.Clears)
        && Chapter == StoryChapters.Number(row.Location.Chapter)
        && (Area.Length == 0) == row.Location.CampaignCleared;

    public static FileDetail? Parse(string text)
    {
        if (text.Length is 0 or > 2048)
            return null;
        var lines = text.TrimEnd('\r', '\n').Split('\n', StringSplitOptions.TrimEntries);
        if (lines.Length is not (6 or 8))
            return null;

        static string Field(string line)
        {
            int separator = line.AsSpan().IndexOfAny(':', '：');
            return separator > 0 ? line[(separator + 1)..].Trim() : "";
        }
        static bool Number(string value, out int n) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out n);

        string mode = Field(lines[0]), area = lines.Length == 8 ? Field(lines[4]) : "",
            goal = lines.Length == 8 ? Field(lines[5]) : "";
        var duration = lines[2].Split(':');
        var chapter = lines[3].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (mode == "" || Field(lines[^1]) == "" || !Number(Field(lines[1]), out int count) ||
            duration.Length != 3 || !Number(duration[0], out _) ||
            !Number(duration[1], out int minutes) || minutes > 59 ||
            !Number(duration[2], out int seconds) || seconds > 59 ||
            chapter.Length < 2 || !Number(chapter[^1], out int number) || number is < 1 or > 16 ||
            lines.Length == 8 && (area == "" || goal == "") ||
            !Number(Field(lines[^2]), out int run) || run < 1)
            return null;
        return new(mode, count, number, area, goal, run);
    }
}
