using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RE4RSaveManager;

public partial class MainWindow
{
    internal SaveCardViewModel? selected;
    internal List<SaveCardViewModel> shown = new();
    readonly BrowserViewModel browser;
    internal bool editing => browser.IsDirty;
    bool rebuilding;
    internal bool compact => ListView.IsChecked == true;
    internal bool favorites
    {
        get => Stars.IsChecked == true; set => Stars.IsChecked = value;
    }
    internal int columns;
    ComboBox[] Filters => [ChapterBox, LocationBox, ModeBox, RunBox, TagBox, SlotBox, CampaignBox, LineageBox];
    void SetupBrowser()
    {
        Width = Math.Min(1360, SystemParameters.WorkArea.Width - 30);
        Height = Math.Min(920, SystemParameters.WorkArea.Height - 40);
        Query.TextChanged += (_, _) => { if (!rebuilding) Filter(); };
        foreach (var box in Filters.Append(SortBox))
            box.SelectionChanged += (_, _) =>
            {
                if (rebuilding)
                    return;
                if (box == LineageBox)
                    filters.Set(ReadFilters() with
                    {
                        Campaign = null
                    });
                else if (box == CampaignBox)
                    filters.Set(FilterViewModel.ChooseCampaign(ReadFilters(), all));
                else
                    Filter();
            };
        SettingsButton.Click += (_, _) => SettingsPopup.IsOpen = true;
        SettingsPopup.Opened += (_, _) => SettingsContent.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        SettingsContent.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape)
                return;
            SettingsPopup.Hide();
            SettingsButton.Focus();
            e.Handled = true;
        };
        CurrentOnly.Checked += QuickFilterChanged;
        CurrentOnly.Unchecked += QuickFilterChanged;
        Stars.Checked += QuickFilterChanged;
        Stars.Unchecked += QuickFilterChanged;
        void QuickFilterChanged(object sender, RoutedEventArgs args)
        {
            if (!rebuilding)
                Filter();
        }
        filters.Changed += () =>
        {
            rebuilding = true;
            try
            {
                ApplyFilters();
            }
            finally { rebuilding = false; }
            Filter();
        };
        Reset.Command = filters.Reset;
        GridView.Checked += (_, _) => ArrangeCards(true, true);
        ListView.Checked += (_, _) => ArrangeCards(true, true);
        Zoom.ValueChanged += (_, _) => ArrangeCards(false, true);
        Rows.SizeChanged += (_, _) => ArrangeCards(false);
        Rows.PreviewKeyDown += (_, e) =>
        {
            int step = e.Key switch
            {
                Key.Left => -1,
                Key.Right => 1,
                Key.Up => -columns,
                Key.Down => columns,
                _ => 0
            };
            if (step == 0 || selected == null)
                return;
            var i = Math.Clamp(shown.IndexOf(selected) + step, 0, shown.Count - 1);
            SelectCard(shown[i]);
            Rows.ScrollIntoView(Rows.Items[i / columns]);
            e.Handled = true;
        };
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
            {
                Query.Focus();
                Query.SelectAll();
                e.Handled = true;
            }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S)
            {
                if (browser.SaveCommand.CanExecute(null))
                    browser.SaveCommand.Execute(null);
                e.Handled = true;
            }
        };
        Closing += OnArchiveClosing;
        var settings = preferences;
        bool useList = settings.List;
        Zoom.Value = Math.Clamp(settings.Size, Zoom.Minimum, Zoom.Maximum);
        filters.Set(new(Sort: Math.Clamp(settings.Sort, 0, 4)), notify: false);
        Closed += (_, _) =>
        {
            try
            {
                SaveBrowserSettings();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Diagnostics.Current?.Record(Operation.Preferences, error);
            }
        };
        View(useList);
    }
    void SaveBrowserSettings() => options.SaveBrowser(compact, Zoom.Value, filters.ArchiveSort);

    internal void Commit()
    {
        if (selected == null || browser.Commit(all) is not Entry edit)
            return;
        selected.Update(edit);
        rebuilding = true;
        try
        {
            CampaignOptions();
            Options(TagBox, "All tags", all.SelectMany(c => c.Labels).Order(StringComparer.OrdinalIgnoreCase));
        }
        finally { rebuilding = false; }
    }

    internal void View(bool list) => (list ? ListView : GridView).IsChecked = true;
    void Options(ComboBox box, string first, IEnumerable<string> values)
    {
        var old = box.SelectedItem as string;
        var options = values.Prepend(first).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        box.ItemsSource = options;
        box.SelectedIndex = Math.Max(0, options.FindIndex(x => string.Equals(x, old, StringComparison.OrdinalIgnoreCase)));
    }
    internal void RefreshList()
    {
        ShowObserver();
        BinHeader();
        var previous = all.ToDictionary(c => c.Save.Id);
        all = lib.List(inBin, id => previous.GetValueOrDefault(id)?.Save).Select(e =>
        {
            bool live = lib.Live(e);
            return previous.TryGetValue(e.Id, out var card) && card.Live == live && card.Save == e
                ? card : new SaveCardViewModel(e, thumbnails.Photo(e.Pattern), live);
        }).ToList();
        rebuilding = true;
        try
        {
            Options(ChapterBox, "All chapters", all.OrderBy(c => c.ChapterNo).Select(c => c.ChapterLabel));
            Options(LocationBox, "All locations", all.Select(c => c.Location).Distinct().Order());
            Options(ModeBox, "All difficulties", all.Select(c => c.Mode).Distinct().Order());
            Options(RunBox, "All playthroughs", all.OrderBy(c => c.Run).Select(c => c.RunLabel));
            Options(TagBox, "All tags", all.SelectMany(c => c.Labels).Order(StringComparer.OrdinalIgnoreCase));
            Options(SlotBox, "All slots", all.OrderBy(c => c.Save.Slot).Select(c => c.Save.SlotName));
            ApplyFilters();
        }
        finally { rebuilding = false; }
        Filter(true);
    }
    internal void Filter(bool background = false)
    {
        if (rebuilding)
            return;
        if (!background)
            try
            {
                Commit();
            }
            catch (Exception ex) { Status.Text = ex.Message; return; }
        filters.Set(ReadFilters(), notify: false);
        shown = filters.Current.Apply(all);
        UpdateFilterBar();
        var next = shown.Find(c => c.Save.Id == Selected?.Id) ?? shown.FirstOrDefault();
        SelectCard(next);
        ArrangeCards(true, !background);
        Empty.Text = inBin && all.Count == 0 ? "The Recycle Bin is empty." : "No saves match these filters.";
        Empty.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CountText.Text = shown.Count == all.Count ? (all.Count == 1 ? "1 save" : $"{all.Count:N0} saves") : $"{shown.Count:N0} of {all.Count:N0} saves";
        ShowStatus();
    }
    void ArrangeCards(bool force, bool reveal = false)
    {
        var width = Rows.ActualWidth > 0 ? Rows.ActualWidth : 880;
        int n = compact ? 1 : Math.Max(1, (int)((width - 20) / Zoom.Value));
        if (!force && n == columns)
            return;
        columns = n;
        Rows.ItemsSource = shown.Chunk(n).Select(chunk => new Shelf(chunk, n, compact)).ToArray();
        if (reveal && selected != null)
            Rows.ScrollIntoView(Rows.Items[shown.IndexOf(selected) / columns]);
    }
    void Pick(object sender, RoutedEventArgs args)
    {
        if (sender is Button { DataContext: SaveCardViewModel card })
            SelectCard(card);
    }
    internal void SelectCard(SaveCardViewModel? card)
    {
        if (ReferenceEquals(selected, card) && card != null && !editing)
            return;
        bool keepDraft = editing && card != null && Selected?.Id == card.Save.Id;
        if (!keepDraft)
            try
            {
                Commit();
            }
            catch (Exception e) { Status.Text = e.Message; return; }
        long? previous = Selected?.Id;
        browser.Select(card?.Save);
        if (selected != null)
            selected.Chosen = false;
        selected = card;
        Panel.Visibility = card == null ? Visibility.Collapsed : Visibility.Visible;
        if (card == null)
            return;
        card.Chosen = true;
        var e1 = card.Save;
        Preview.Source = card.Image;
        Scene.Text = e1.Place;
        Summary.Text = e1.SlotName + "    /    " + card.ChapterLabel;
        Missing.Visibility = card.Image == null ? Visibility.Visible : Visibility.Collapsed;
        PreviewArea.ToolTip = e1.Pattern is int id ? $"Thumbnail {id:00}\n{e1.Sha}" : e1.Sha;
        Description.Visibility = card.Goal == "" ? Visibility.Collapsed : Visibility.Visible;
        Description.Text = card.Goal;
        Facts.Text = card.Mode + "    ·    " + card.Info;
        var playtime = e1.Detail.Split('\n').FirstOrDefault(s => TimeSpan.TryParse(s.Trim(), out _) && s.Contains(':'));
        When.Text = e1.Date + (playtime == null ? "" : "    ·    " + playtime.Trim() + " played");
        Description.ToolTip = e1.Detail;
        Facts.ToolTip = e1.Detail;
        Naming.Visibility = e1.Campaign == "" ? Visibility.Collapsed : Visibility.Visible;
        Family.Visibility = e1.Campaign == "" ? Visibility.Visible : Visibility.Collapsed;
        if (e1.Campaign != "")
        {
            OriginName.PlaceholderText = e1.Origin[..8];
            CampaignName.PlaceholderText = e1.Campaign[..8];
            var chain = string.Join("\n→ ", e1.History.Split(',', StringSplitOptions.RemoveEmptyEntries).Append(e1.Campaign));
            OriginName.ToolTip = $"Shared across the entire lineage\n{chain}";
            CampaignName.ToolTip = $"Shared across this run\n{e1.Campaign}";
        }
        if (previous != e1.Id)
            Inspector.ScrollToTop();
        Star.IsChecked = e1.Star;
        RemoveVersion.IsEnabled = !card.Live;
        RemoveVersion.Content = inBin ? "Delete forever" : "Delete";
        RemoveVersion.ToolTip = inBin ? "Permanently delete this archived version" : "Move to Recycle Bin  •  Delete";
        Restore.Icon = new Wpf.Ui.Controls.SymbolIcon(inBin ? Wpf.Ui.Controls.SymbolRegular.ArrowUndo24 : card.Live ? Wpf.Ui.Controls.SymbolRegular.Checkmark24 : e1.Slot == 0 ? Wpf.Ui.Controls.SymbolRegular.LockClosed24 : Wpf.Ui.Controls.SymbolRegular.ArrowDownload24);
        if (inBin)
        {
            Restore.IsEnabled = copy == null;
            Restore.Content = "Recover";
            Hint.Visibility = Visibility.Visible;
            Hint.Text = "Recover returns this version to the archive. Game files stay unchanged.";
            return;
        }
        Restore.IsEnabled = copy == null && !card.Live && e1.Slot > 0;
        Restore.Content = card.Live ? "Current version" : e1.Slot == 0 ? "Autosave • archive only" : "Restore to " + e1.SlotName;
        Hint.Visibility = card.Live || e1.Slot == 0 ? Visibility.Collapsed : Visibility.Visible;
        Hint.Text = "Close RE4R and let Steam finish syncing before restoring.";
    }
    void ShowStatus()
    {
        string issue = monitor?.Status ?? "";
        string state = issue == "" ? "●  Watching saves" : issue;
        Status.Text = copy == null ? state : (exitAfterCopy ? "Exiting after copy • " : "") + copyStatus + "   /   " + state;
        UpdateTray(issue);
    }
}
