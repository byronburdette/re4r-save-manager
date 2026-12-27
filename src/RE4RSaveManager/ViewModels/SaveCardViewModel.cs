using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Media.Imaging;
using System.Text.Json;

namespace RE4RSaveManager;

sealed class SaveCardViewModel : ObservableObject
{
    public Entry Save
    {
        get; private set;
    }
    public BitmapImage? Image
    {
        get;
    }
    public bool Live
    {
        get;
    }
    public string ListSummary => Save.Summary + "    /    " + Save.CampaignTitle;
    public string Heading => Save.SlotName.ToUpperInvariant();
    public string Chapter => ChapterNo == 999 ? "CHAPTER  —" : $"CHAPTER  {ChapterNo:00}";
    public int ChapterNo
    {
        get;
    }
    public int Progress
    {
        get;
    }
    public int Run
    {
        get;
    }
    public int Count
    {
        get;
    }
    public string RunLabel => Run < 0 ? "Unknown run" : "Playthrough " + Run;
    public string ChapterLabel => ChapterNo == 999 ? "Unknown chapter" : "Chapter " + ChapterNo;
    public string Mode => Save.Mode == "" ? "Unknown difficulty" : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Save.Mode.ToLowerInvariant());
    public string Goal
    {
        get;
    }
    public string Location => Save.Place;
    public string[] Labels => Save.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    public string Info => Count < 0 ? RunLabel : $"Save {Count}    ·    {RunLabel}";
    public string Search { get; private set; } = "";
    public string? TagLine => Save.Tags == "" ? null : Save.Tags;
    bool chosen;
    public bool Chosen
    {
        get => chosen; set
        {
            SetProperty(ref chosen, value);
        }
    }

    public SaveCardViewModel(Entry e, BitmapImage? image, bool live)
    {
        Save = e;
        Image = image;
        Live = live;
        var r = e.Fields == "" ? default : JsonSerializer.Deserialize<JsonElement>(e.Fields);
        int Field(string key) => r.ValueKind == JsonValueKind.Object && r.TryGetProperty(key, out var v) && v.TryGetInt32(out int n) ? n : -1;
        int Number(string s, int fallback) => int.TryParse(s, out int n) ? n : fallback;
        ChapterNo = Number(e.Chapter.Replace("Chapter ", ""), 999);
        Run = Number(e.Part("Number of Playthroughs:"), Field("MainCampaignClearCount") >= 0 ? Field("MainCampaignClearCount") + 1 : e.Campaign != "" ? e.CampaignRound : -1);
        Progress = Field("SaveSlotProgressNo");
        Count = Number(e.Part("Times Saved:"), e.LoadedCount ?? Field("SaveCount"));
        Goal = e.Part("Goal:") is { Length: > 0 } goal ? goal : e.MatchedGoal ?? "";
        Update(e);
    }
    public void Update(Entry e)
    {
        Save = e;
        Search = $"{e.Search} {e.CampaignTitle} {e.OriginName} {e.Campaign} {e.History} {e.Tags} {e.Notes} {Info} {Goal} {Mode}";
        OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(null));
    }
}
record Shelf(SaveCardViewModel[] Cards, int Columns, bool Compact);
