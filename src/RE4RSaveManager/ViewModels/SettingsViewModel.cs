using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace RE4RSaveManager;

sealed class SettingsViewModel : ObservableObject
{
    readonly SettingsStore store;
    public Settings Current => store.Current;
    public bool StartWindows
    {
        get; private set => SetProperty(ref field, value);
    }
    public IRelayCommand<bool> ChangeStartup
    {
        get;
    }
    public IRelayCommand<bool> ChangeTray
    {
        get;
    }
    public IRelayCommand<bool> ChangeHidden
    {
        get;
    }

    public SettingsViewModel(SettingsStore store, Func<bool, bool> changeStartup)
    {
        this.store = store;
        ChangeStartup = new RelayCommand<bool>(enabled => StartWindows = changeStartup(enabled));
        ChangeTray = new RelayCommand<bool>(enabled => Save(Current with { CloseToTray = enabled }));
        ChangeHidden = new RelayCommand<bool>(enabled => Save(Current with { StartHidden = enabled }));
    }

    public void ReadStartup(bool enabled) => StartWindows = enabled;
    public void MarkExplained() => Save(Current with { Explained = true });
    public void SaveBrowser(bool list, double size, int sort) =>
        Save(Current with
        {
            List = list,
            Size = size,
            Sort = sort
        });

    void Save(Settings next)
    {
        if (next == Current)
            return;
        store.Save(next);
        OnPropertyChanged(nameof(Current));
    }
}
