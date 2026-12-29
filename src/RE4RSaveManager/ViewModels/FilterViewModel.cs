using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace RE4RSaveManager;

sealed record Scope(string? Key, string Title)
{
    public override string ToString() => Title;
}

sealed record ActiveFilter(string Label, IRelayCommand Remove)
{
    public string RemoveLabel => "Remove " + Label;
}

sealed class FilterViewModel : ObservableObject
{
    SaveFilter? archive;
    public SaveFilter Current { get; private set => SetProperty(ref field, value); } = new();
    public bool InBin => archive != null;
    public int ArchiveSort => (archive ?? Current).Sort;
    public event Action? Changed;
    public IRelayCommand Reset
    {
        get;
    }
    public IReadOnlyList<ActiveFilter> Chips { get; private set; } = [];

    public FilterViewModel()
    {
        Reset = new RelayCommand(() => Set(new(Sort: Current.Sort)), () =>
            Current.CurrentOnly || Current.Favorites || !string.IsNullOrWhiteSpace(Current.Query) ||
            Current.Campaign != null || Current.Lineage != null || Chips.Count > 0);
    }

    public void Set(SaveFilter value, bool notify = true)
    {
        if (Current == value)
            return;
        var old = Current;
        Current = value;
        if ((old.Chapter, old.Location, old.Mode, old.Run, old.Slot, old.Tag) !=
            (value.Chapter, value.Location, value.Mode, value.Run, value.Slot, value.Tag))
            RebuildChips(value);
        Reset.NotifyCanExecuteChanged();
        if (notify)
            Changed?.Invoke();
    }

    void RebuildChips(SaveFilter value)
    {
        var chips = new List<ActiveFilter>();
        void Add(string? label, Func<SaveFilter, SaveFilter> remove)
        {
            if (label != null)
                chips.Add(new(label, new RelayCommand(() => Set(remove(Current)))));
        }
        Add(value.Chapter, f => f with { Chapter = null });
        Add(value.Location, f => f with { Location = null });
        Add(value.Mode, f => f with { Mode = null });
        Add(value.Run, f => f with { Run = null });
        Add(value.Slot, f => f with { Slot = null });
        Add(value.Tag == null ? null : "Tag · " + value.Tag, f => f with { Tag = null });
        Chips = chips;
    }

    public void SwitchBin()
    {
        var next = archive ?? new SaveFilter();
        archive = InBin ? null : Current;
        Set(next, notify: false);
    }

    public static SaveFilter ChooseCampaign(SaveFilter filter, IEnumerable<SaveCardViewModel> cards)
    {
        if (filter.Campaign == null)
            return filter;
        var match = cards.FirstOrDefault(c => c.Save.Campaign == filter.Campaign);
        return match == null ? filter with
        {
            Campaign = null
        } : filter with
        {
            Lineage = match.Save.Origin
        };
    }

    public static List<Scope> Choices(IEnumerable<SaveCardViewModel> cards, bool origins, string? lineage)
    {
        var options = new List<Scope> { new(null, origins ? "All origins" : "All campaigns") };
        var entries = cards.Select(c => c.Save).Where(e => origins || lineage == null || lineage == e.Origin);
        int unknown = 0;
        foreach (var group in entries.GroupBy(e => origins ? e.Origin : e.Campaign))
        {
            if (group.Key == "")
            {
                unknown = group.Count();
                continue;
            }
            var first = group.First();
            var label = origins ? first.OriginName : first.CustomName;
            var name = label == "" ? "" : label + "   ·   ";
            var prefix = origins ? "Origin " : "Run " + first.CampaignRound + "   ·   ";
            options.Add(new(group.Key, $"{name}{prefix}{group.Key[..8]}    ({group.Count()})"));
        }
        if (unknown > 0)
            options.Add(new("", $"Unclassified    ({unknown})"));
        return options;
    }
}
