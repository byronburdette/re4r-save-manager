using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;


namespace RE4RSaveManager;

sealed class BrowserViewModel : ObservableObject
{
    public BrowserViewModel(Action save)
    {
        SaveCommand = new RelayCommand(save, () => IsDirty);
    }
    public IRelayCommand SaveCommand
    {
        get;
    }

    bool dirty;
    public bool IsDirty
    {
        get => dirty;
        set
        {
            if (SetProperty(ref dirty, value))
                SaveCommand.NotifyCanExecuteChanged();
        }
    }

    public string NormalizeTags(string tags) => string.Join(", ", tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase));

    public void CheckEdits(Entry? entry, string label, string tags, string notes, string campaign, string origin)
    {
        IsDirty = entry != null && (notes != entry.Notes || label.Trim() != entry.Label || NormalizeTags(tags) != entry.Tags ||
         (entry.Campaign != "" && (campaign.Trim() != entry.CustomName || origin.Trim() != entry.OriginName)));
    }
}
