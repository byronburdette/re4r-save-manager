using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RE4RSaveManager;

public partial class MainWindow
{
    internal bool inBin => filters.InBin;
    long? lastArchiveId;
    void SetupBin()
    {
        Bin.Click += (_, _) =>
        {
            Do(SwitchBin);
            if (!inBin && shown.Find(c => c.Save.Id == lastArchiveId) is SaveCardViewModel prior)
            {
                SelectCard(prior);
                Rows.ScrollIntoView(Rows.Items[shown.IndexOf(prior) / columns]);
            }
        };
        EmptyBin.Click += async (_, _) => await RunDialogAction(() => ConfirmRemoval(all.Select(c => c.Save).ToArray(), true));
        RemoveVersion.Click += async (_, _) => await RemoveSelected();
        PreviewKeyDown += async (_, e) =>
        {
            if (e.Key != Key.Delete || Keyboard.Modifiers != ModifierKeys.None || inBin ||
               Keyboard.FocusedElement is TextBox or ComboBox || !Rows.IsKeyboardFocusWithin)
                return;
            e.Handled = true;
            if (!e.IsRepeat)
                await RemoveSelected();
        };
    }
    internal void SwitchBin()
    {
        rebuilding = true;
        try
        {
            if (!inBin)
                lastArchiveId = Selected?.Id;
            filters.SwitchBin();
            SortBox.Items[0] = inBin ? "Recently deleted" : "Newest first";
        }
        finally { rebuilding = false; }
    }
    void BinHeader()
    {
        int count = lib.RecycleBin.BinCount();
        Bin.Icon = new Wpf.Ui.Controls.SymbolIcon(inBin ? Wpf.Ui.Controls.SymbolRegular.ArrowLeft24 : Wpf.Ui.Controls.SymbolRegular.Delete24);
        Bin.Content = inBin ? "Back to archive" : $"Recycle Bin  ({count})";
        BrowserTitle.Visibility = inBin ? Visibility.Visible : Visibility.Collapsed;
        EmptyBin.Visibility = inBin ? Visibility.Visible : Visibility.Collapsed;
        EmptyBin.IsEnabled = count > 0;
        CurrentOnly.Visibility = inBin ? Visibility.Collapsed : Visibility.Visible;
        foreach (var b in new[] { SettingsButton, Backup, Export })
            b.Visibility = inBin ? Visibility.Collapsed : Visibility.Visible;

    }
    async Task RemoveSelected()
    {
        if (selected is not { Live: false } card)
            return;
        int index = shown.IndexOf(card);
        bool keyboard = Rows.IsKeyboardFocusWithin;
        if (inBin)
            await RunDialogAction(() => ConfirmRemoval([card.Save], false));
        else
            Do(() => lib.RecycleBin.Recycle(card.Save));
        if (shown.Count > 0 && index >= 0 && !shown.Any(c => c.Save.Id == card.Save.Id))
        {
            var next = shown[Math.Min(index, shown.Count - 1)];
            SelectCard(next);
            Rows.ScrollIntoView(Rows.Items[shown.IndexOf(next) / columns]);
            if (keyboard)
                Rows.Focus();
        }
    }
    internal async Task ConfirmRemoval(Entry[] entries, bool entireBin)
    {
        if (!inBin || entries.Length == 0)
            return;
        var target = entireBin ? $"all {entries.Length} versions in the Recycle Bin, including any hidden by filters" :
         $"{entries[0].SlotName} from {entries[0].Date}";
        if (await Prompt("Delete permanently", $"Permanently delete {target}?\n\nThis also removes their notes and tags. This cannot be undone. Game files will stay unchanged.",
           "Delete forever"))
            lib.RecycleBin.Purge(entries);
    }
}
