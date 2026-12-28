using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace RE4RSaveManager;

sealed class BrowserViewModel : ObservableObject
{
    Entry? original;
    readonly Action<Entry, Entry> persist;

    public BrowserViewModel(Action<Entry, Entry> persist, Action save)
    {
        this.persist = persist;
        SaveCommand = new RelayCommand(save, () => IsDirty);
    }

    public IRelayCommand SaveCommand
    {
        get;
    }
    public string Label { get; set => SetProperty(ref field, value); } = "";
    public string Tags { get; set => SetProperty(ref field, value); } = "";
    public string Notes { get; set => SetProperty(ref field, value); } = "";
    public string CampaignName { get; set => SetProperty(ref field, value); } = "";
    public string OriginName { get; set => SetProperty(ref field, value); } = "";

    string NormalizedTags => string.Join(", ", Tags.Split(',', StringSplitOptions.RemoveEmptyEntries |
        StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase));

    public bool IsDirty => original is Entry item &&
        (Notes != item.Notes || Label.Trim() != item.Label || NormalizedTags != item.Tags ||
        (item.Campaign != "" && (CampaignName.Trim() != item.CustomName || OriginName.Trim() != item.OriginName)));

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName != nameof(IsDirty))
            ChangedDraft();
    }

    void ChangedDraft()
    {
        OnPropertyChanged(nameof(IsDirty));
        SaveCommand.NotifyCanExecuteChanged();
    }

    public void Select(Entry? next)
    {
        bool keep = IsDirty && next != null && original?.Id == next.Id;
        bool sameCampaign = original?.Campaign == next?.Campaign;
        original = next;
        if (!keep)
        {
            Label = next?.Label ?? "";
            Tags = next?.Tags ?? "";
            Notes = next?.Notes ?? "";
        }
        if (!keep || !sameCampaign)
        {
            CampaignName = next?.CustomName ?? "";
            OriginName = next?.OriginName ?? "";
        }
        ChangedDraft();
    }

    public Entry? Commit(IEnumerable<SaveCardViewModel> cards)
    {
        if (!IsDirty || original is not Entry prior)
            return null;
        var edited = prior with
        {
            Label = Label.Trim(),
            Tags = NormalizedTags,
            Notes = Notes,
            CustomName = prior.Campaign == "" ? prior.CustomName : CampaignName.Trim(),
            OriginName = prior.Campaign == "" ? prior.OriginName : OriginName.Trim()
        };
        persist(prior, edited);
        if (prior.CustomName != edited.CustomName || prior.OriginName != edited.OriginName)
        {
            foreach (var card in cards.Where(c => c.Save.Origin == edited.Origin))
                card.Update(card.Save with
                {
                    OriginName = edited.OriginName,
                    CustomName = card.Save.Campaign == edited.Campaign ? edited.CustomName : card.Save.CustomName
                });
        }
        original = edited;
        ChangedDraft();
        return edited;
    }
}
