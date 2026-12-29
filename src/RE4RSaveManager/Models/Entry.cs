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
    public string Mode => MenuRow.DifficultyName(Menu?.Difficulty) ??
        Description?.Mode ?? MatchedMode ?? "";
    public string EventSummary()
    {
        if (Menu is not MenuRow row)
            return Summary + "\n" + Date + "\nMenu details pending";
        return string.Join("\n", new[] { Summary, Place, Goal, $"Times saved   {row.SaveCount}",
            $"Playthrough   {row.Clears + 1}", Date, "Full menu description pending" }.Where(t => !string.IsNullOrEmpty(t)));
    }
    public string? MatchedPlace
    {
        get; init;
    }
    public int? MatchedChapter
    {
        get; init;
    }
    public FileDetail? Description { get; private init; } = FileDetail.Parse(Detail);
    public string Detail
    {
        get;
        init
        {
            field = value;
            Description = FileDetail.Parse(value);
        }
    } = Detail;
    public bool Completed => Menu?.Location.CampaignCleared == true;
    public string? NativePlace
    {
        get; init;
    }
    public string? NativeGoal
    {
        get; init;
    }
    public string Place => Completed ? "New Playthrough" : NativePlace ??
        (Description?.Area is { Length: > 0 } area ? area : ChapterNumber == 16 ? "Chapter 16" : MatchedPlace ?? "Location pending");
    public string Goal => Completed ? "" : NativeGoal ??
        Description?.Goal ?? MatchedGoal ?? "";
    public string Title => Label.Length > 0 ? Label : Place;
    public int? ChapterNumber
    {
        get
        {
            if (Menu is { } row && StoryChapters.Number(row.Location.Chapter) is > 0 and var chapter)
                return chapter;
            return MatchedChapter ?? Description?.Chapter;
        }
    }
    public string Chapter => ChapterNumber is int number ? $"Chapter {number}" : "";
    public string SlotName => Slot == 0 ? "Autosave" : $"Slot {Slot:00}";
    public string Date => new DateTime(Stamp, DateTimeKind.Utc).ToLocalTime().ToString("MMM d, yyyy    HH:mm:ss");
    public string Summary => string.Join("   /   ", new[] { SlotName, Completed ? "Completed" : Chapter, Mode }.Where(x => x != ""));
    public string Search => $"{Label} {Summary} {Place} {Goal} {Detail} {Date} {Sha} Slot {Slot}";
}
