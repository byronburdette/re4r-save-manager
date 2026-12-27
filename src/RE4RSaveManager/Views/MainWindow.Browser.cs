using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Media;
using System.Text.Json;
using System.ComponentModel;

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
                if (box == CampaignBox || box == LineageBox)
                    LinkScopes(box);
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
        Stars.Checked += FavoritesChanged;
        Stars.Unchecked += FavoritesChanged;
        void FavoritesChanged(object sender, RoutedEventArgs args)
        {
            if (!rebuilding)
                Filter();
        }
        Reset.Click += (_, _) => ResetBrowser();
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
        foreach (var t in new[] { Label, Tags, Notes, CampaignName, OriginName })
            t.TextChanged += (_, _) => { if (!rebuilding && selected != null) CheckEdits(); };

        Closing += OnArchiveClosing;
        var pref = Path.Combine(lib.Root, "Browse.json");
        bool useList = false;
        try
        {
            if (File.Exists(pref))
            {
                var settings = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(pref));
                useList = settings.GetProperty("list").GetBoolean();
                Zoom.Value = Math.Clamp(settings.GetProperty("size").GetDouble(), Zoom.Minimum, Zoom.Maximum);
                SortBox.SelectedIndex = Math.Clamp(settings.GetProperty("sort").GetInt32(), 0, 4);
            }
        }
        catch (Exception) {/* An unreadable local preference must not block capture. */}
        Closed += (_, _) =>
        {
            try
            {
                SaveFiles.Write(pref, JsonSerializer.SerializeToUtf8Bytes(new
                {
                    list = compact,
                    size = Zoom.Value,
                    sort = inBin ? savedSort : SortBox.SelectedIndex
                }));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        };
        View(useList);
    }
    void CheckEdits() => browser.CheckEdits(Selected, Label.Text, Tags.Text, Notes.Text, CampaignName.Text, OriginName.Text);
    internal void Commit()
    {
        if (!editing || selected == null)
            return;
        var tags = browser.NormalizeTags(Tags.Text);
        var e = selected.Save with
        {
            Label = Label.Text.Trim(),
            Tags = tags,
            Notes = Notes.Text
        };
        string campaign = CampaignName.Text.Trim(), origin = OriginName.Text.Trim();
        lib.Annotate(e.Id, e.Label, e.Tags, e.Notes, e, campaign, origin);
        if (e.Campaign != "" && (campaign != e.CustomName || origin != e.OriginName))
        {
            e = e with
            {
                CustomName = campaign,
                OriginName = origin
            };
            foreach (var c in all.Where(c => c.Save.Origin == e.Origin))
                c.Update(c.Save with
                {
                    OriginName = origin,
                    CustomName = c.Save.Campaign == e.Campaign ? campaign : c.Save.CustomName
                });
            rebuilding = true;
            try
            {
                CampaignOptions();
            }
            finally { rebuilding = false; }
        }
        selected.Update(e);
        browser.IsDirty = false;
        rebuilding = true;
        try
        {
            Options(TagBox, "All tags", all.SelectMany(c => c.Labels).Order(StringComparer.OrdinalIgnoreCase));
        }
        finally { rebuilding = false; }
    }
    internal void ResetBrowser()
    {
        rebuilding = true;
        Query.Clear();
        foreach (var b in Filters)
            b.SelectedIndex = 0;
        favorites = false;
        CampaignOptions();
        rebuilding = false;
        Filter();
    }
    internal void View(bool list) => (list ? ListView : GridView).IsChecked = true;
    void Options(ComboBox box, string first, IEnumerable<string> values)
    {
        var old = box.SelectedItem as string;
        var options = values.Prepend(first).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        box.ItemsSource = options;
        box.SelectedIndex = Math.Max(0, options.FindIndex(x => string.Equals(x, old, StringComparison.OrdinalIgnoreCase)));
    }
    internal sealed record Scope(string? Key, string Title)
    {
        public override string ToString() => Title;
    }
    void CampaignOptions()
    {
        var known = all.Select(c => c.Save).Where(e => e.Campaign != "").ToList();
        void Populate(ComboBox box, string title, Func<Entry, string> key)
        {
            var prior = (box.SelectedItem as Scope)?.Key;
            var options = new List<Scope> { new(null, title) };
            var origin = box == CampaignBox ? (LineageBox.SelectedItem as Scope)?.Key : null;
            foreach (var group in known.Where(e => origin == null || origin == e.Origin).GroupBy(key))
            {
                var id = group.Key;
                var label = box == LineageBox ? group.First().OriginName : group.First().CustomName;
                var name = label == "" ? "" : label + "   ·   ";
                var prefix = box == LineageBox ? "Origin " : "Run " + group.First().CampaignRound + "   ·   ";
                options.Add(new(id, $"{name}{prefix}{id[..8]}    ({group.Count()})"));
            }
            if ((origin == null || origin == "") && all.Count > known.Count)
                options.Add(new("", $"Unclassified    ({all.Count - known.Count})"));
            box.ItemsSource = options;
            box.SelectedIndex = Math.Max(0, options.FindIndex(o => o.Key == prior));
        }
        Populate(LineageBox, "All origins", e => e.Origin);
        Populate(CampaignBox, "All campaigns", e => e.Campaign);
    }
    internal void RefreshList()
    {
        Install.IsEnabled = !File.Exists(lib.Plugin);
        Install.Content = Install.IsEnabled ? "Enable REFramework" : "REFramework connected";
        BinHeader();
        all = lib.List(inBin).Select(e => new SaveCardViewModel(e, thumbnails.Photo(e.Pattern), lib.Live(e))).ToList();
        rebuilding = true;
        CampaignOptions();
        Options(ChapterBox, "All chapters", all.OrderBy(c => c.ChapterNo).Select(c => c.ChapterLabel));
        Options(LocationBox, "All locations", all.Select(c => c.Location).Order());
        Options(ModeBox, "All difficulties", all.Select(c => c.Mode).Order());
        Options(RunBox, "All playthroughs", all.OrderBy(c => c.Run).Select(c => c.RunLabel));
        Options(TagBox, "All tags", all.SelectMany(c => c.Labels).Order(StringComparer.OrdinalIgnoreCase));
        Options(SlotBox, "All slots", all.OrderBy(c => c.Save.Slot).Select(c => c.Save.SlotName));
        rebuilding = false;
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
        static string? Option(ComboBox box) => box.SelectedIndex <= 0 ? null : (string?)box.SelectedItem;
        var filter = new SaveFilter(Query.Text, (CampaignBox.SelectedItem as Scope)?.Key, (LineageBox.SelectedItem as Scope)?.Key, favorites,
         Option(ChapterBox), Option(LocationBox), Option(ModeBox), Option(RunBox), Option(SlotBox), Option(TagBox), SortBox.SelectedIndex);
        shown = filter.Apply(all);
        UpdateFilterBar();
        Reset.IsEnabled = favorites || !string.IsNullOrWhiteSpace(Query.Text) || Filters.Any(b => b.SelectedIndex > 0);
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
        var previousCampaign = Selected?.Campaign;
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
        // Metadata can arrive while the user is already typing a note.
        if (keepDraft && previousCampaign != e1.Campaign)
        {
            rebuilding = true;
            CampaignName.Text = e1.CustomName;
            OriginName.Text = e1.OriginName;
            rebuilding = false;
        }
        if (!keepDraft)
        {
            rebuilding = true;
            CampaignName.Text = e1.CustomName;
            OriginName.Text = e1.OriginName;
            if (Label.Text != e1.Label)
                Label.Text = e1.Label;
            if (Tags.Text != e1.Tags)
                Tags.Text = e1.Tags;
            if (Notes.Text != e1.Notes)
                Notes.Text = e1.Notes;
            rebuilding = false;
            browser.IsDirty = false;
        }
        CheckEdits();
        if (previous != e1.Id)
            Inspector.ScrollToTop();
        Star.IsChecked = e1.Star;
        RemoveVersion.IsEnabled = !card.Live;
        RemoveVersion.Content = inBin ? "Delete forever" : "Delete";
        RemoveVersion.ToolTip = inBin ? "Permanently delete this archived version" : "Move to Recycle Bin  •  Delete";
        Restore.Icon = new Wpf.Ui.Controls.SymbolIcon(inBin ? Wpf.Ui.Controls.SymbolRegular.ArrowUndo24 : card.Live ? Wpf.Ui.Controls.SymbolRegular.Checkmark24 : e1.Slot == 0 ? Wpf.Ui.Controls.SymbolRegular.LockClosed24 : Wpf.Ui.Controls.SymbolRegular.ArrowDownload24);
        if (inBin)
        {
            Restore.IsEnabled = true;
            Restore.Content = "Recover";
            Hint.Visibility = Visibility.Visible;
            Hint.Text = "Recover returns this version to the archive. Game files stay unchanged.";
            return;
        }
        Restore.IsEnabled = !card.Live && e1.Slot > 0;
        Restore.Content = card.Live ? "Current version" : e1.Slot == 0 ? "Autosave • archive only" : "Restore to " + e1.SlotName;
        Hint.Visibility = card.Live || e1.Slot == 0 ? Visibility.Collapsed : Visibility.Visible;
        Hint.Text = "Close RE4R and disable Steam Cloud to restore.";
    }
    void ShowStatus()
    {
        string issue = monitor?.Status ?? "";
        Status.Text = issue == "" ? "●  Watching saves" : issue;
        UpdateTray(issue);
    }
}
