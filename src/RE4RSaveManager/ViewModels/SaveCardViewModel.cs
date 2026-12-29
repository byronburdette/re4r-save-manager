using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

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
    public string Chapter => Save.Completed ? "COMPLETED" : ChapterNo == 999 ? "CHAPTER  —" : $"CHAPTER  {ChapterNo:00}";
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
    public string ChapterLabel => Save.Completed ? "Completed" : ChapterNo == 999 ? "Unknown chapter" : "Chapter " + ChapterNo;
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
        int Number(string s, int fallback) => int.TryParse(s, out int n) ? n : fallback;
        ChapterNo = e.ChapterNumber ?? 999;
        Run = e.Menu is { Clears: >= 0 and < int.MaxValue } menu ? menu.Clears + 1 :
            Number(e.Part("Number of Playthroughs:"), e.Campaign != "" ? e.CampaignRound : -1);
        Progress = e.Menu?.Location.Progress ?? -1;
        Count = e.Menu?.SaveCount ?? e.LoadedCount ?? Number(e.Part("Times Saved:"), -1);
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
