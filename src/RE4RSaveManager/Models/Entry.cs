namespace RE4RSaveManager;

record Paths(string Saves, string Framework);
record Entry(long Id, int Slot, string Sha, long Stamp, string Detail, string Fields, int? Pattern, string Source, string Label, bool Star)
{
    public MenuRow? Menu
    {
        get; init;
    }
    public int? LoadedCount
    {
        get; init;
    }
    public string Campaign { get; init; } = "";
    public string History { get; init; } = "";
    public string OriginName { get; init; } = "";
    public string CustomName { get; init; } = "";
    public int CampaignRound => History.Length == 0 ? 1 : History.Count(c => c == ',') + 2;
    public string Origin => History.Length == 0 ? Campaign : History.Split(',')[0];
    public string CampaignTitle => Campaign == "" ? "Unclassified" : CustomName != "" ? CustomName : "Campaign " + Campaign[..8];
    public string Tags { get; init; } = "";
    public string Notes { get; init; } = "";
    public string? MatchedGoal
    {
        get; init;
    }
    public string? MatchedMode
    {
        get; init;
    }
    public string Mode => Part("Game Mode:") is { Length: > 0 } m ? m : MatchedMode ?? "";
    public string EventSummary()
    {
        if (Menu is not MenuRow row)
            return Summary + "\n" + Date + "\nMenu details pending";
        return string.Join("\n", new[] { Summary, Place, MatchedGoal, $"Times saved   {row.SaveCount}",
            $"Playthrough   {row.Clears + 1}", Date, "Full menu description pending" }.Where(t => !string.IsNullOrEmpty(t)));
    }
    public string? MatchedPlace
    {
        get; init;
    }
    public string? MatchedChapter
    {
        get; init;
    }
    public string Part(string start)
    {
        foreach (var range in Detail.AsSpan().Split('\n'))
        {
            var line = Detail.AsSpan(range);
            if (line.StartsWith(start, StringComparison.Ordinal))
                return line[start.Length..].Trim().ToString();
        }
        return "";
    }
    public bool Completed => Menu?.Location.CampaignCleared == true;
    public string Place => Completed ? "New Playthrough" : Part("Area:") is { Length: > 0 } area ? area : Detail.Contains("CHAPTER 16") ? "Chapter 16" : MatchedPlace ?? "Location pending";
    public string Title => Label.Length > 0 ? Label : Place;
    public string Chapter => Part("CHAPTER ") is { Length: > 0 } n ? "Chapter " + n : MatchedChapter ?? "";
    public string SlotName => Slot == 0 ? "Autosave" : $"Slot {Slot:00}";
    public string Date => new DateTime(Stamp, DateTimeKind.Utc).ToLocalTime().ToString("MMM d, yyyy    HH:mm:ss");
    public string Summary => string.Join("   /   ", new[] { SlotName, Completed ? "Completed" : Chapter, Mode }.Where(x => x != ""));
    public string Search => $"{Label} {Summary} {Place} {MatchedGoal} {Detail} {Date} {Sha} Slot {Slot}";
}
