using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;


namespace RE4RSaveManager.Tests;

static partial class ScenarioWindow
{
    internal static void BrowserChecks(this MainWindow w)
    {
        void Assert(bool ok, string name)
        {
            if (!ok)
                throw new Exception("Browser test failed " + name);
        }
        void Click(System.Windows.Controls.Button b)
        {
            Assert(b.IsEnabled, $"disabled button {b.Name}");
            if (b.Command != null)
                b.Command.Execute(b.CommandParameter);
            else
                b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        }
        void Layout()
        {
            w.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            w.UpdateLayout();
        }
        void Snapshot(string name)
        {
            Layout();
            var v = (FrameworkElement)w.Content;
            var bmp = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(v);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var file = File.Create(Path.Combine(w.lib.Root, name + ".png"));
            enc.Save(file);
        }
        w.Width = 1360;
        w.Height = 920;
        w.ShowInTaskbar = false;
        w.ShowActivated = false;
        w.Opacity = 0;
        w.Show();
        Layout();
        Snapshot("Grid");
        Assert(w.BrowserTitle.Visibility == Visibility.Collapsed, "no archive heading");
        w.ListView.IsChecked = true;
        Layout();
        Assert(w.compact && w.GridView.IsChecked == false && w.ScaleTools.Visibility == Visibility.Collapsed, "list option");
        w.GridView.IsChecked = true;
        Layout();
        Assert(!w.compact && w.ListView.IsChecked == false && w.ScaleTools.IsVisible, "grid option");
        var favoriteSample = w.Selected!;
        w.Star.IsChecked = !favoriteSample.Star;
        Assert(w.lib.List().Single(e => e.Id == favoriteSample.Id).Star != favoriteSample.Star, "favorite toggled");
        w.Star.IsChecked = favoriteSample.Star;
        w.Stars.IsChecked = true;
        Assert(w.shown.All(c => c.Save.Star) && w.Reset.IsEnabled, "favorites only");
        Click(w.Reset);
        Assert(!w.favorites && w.shown.Count == w.all.Count, "reset favorites");
        Click(w.Bin);
        Layout();
        Assert(w.BrowserTitle.IsVisible && w.BrowserTitle.Text == "Recycle Bin", "bin heading");
        Click(w.Bin);
        Layout();
        Assert(w.BrowserTitle.Visibility == Visibility.Collapsed && w.Bin.IsVisible, "archive toolbar after bin");
        if (w.all.Any(c => c.Save.Campaign.StartsWith("3877ca6f")))
        {
            void ScopeBy(System.Windows.Controls.ComboBox box, string prefix) => box.SelectedItem = box.Items.Cast<Scope>().Single(s => prefix == "" ? s.Key == "" : s.Key?.StartsWith(prefix) == true);
            ScopeBy(w.CampaignBox, "3877ca6f");
            Assert(w.shown.Any(c => c.Save.Slot == 18) && w.shown.All(c => c.Save.Slot != 19), "fresh A");
            var oldCampaign = w.CampaignName.Text;
            w.CampaignName.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "First run");
            w.OriginName.Clear();
            w.Commit();
            w.RefreshList();
            ScopeBy(w.LineageBox, "3877ca6f");
            Assert(!w.LineageBox.SelectedItem.ToString()!.Contains("First run"), "no origin inheritance");
            w.OriginName.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Family A");
            w.Commit();
            w.RefreshList();
            Assert(w.CampaignName.Text == "First run" && w.LineageBox.SelectedItem.ToString()!.Contains("Family A"), "same GUID separate names");
            w.CampaignName.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, oldCampaign);
            w.Commit();
            w.RefreshList();
            Assert(w.OriginName.Text == "Family A", "campaign rename independent");
            w.OriginName.Clear();
            w.Commit();
            w.RefreshList();
            Assert(w.CampaignName.Text == oldCampaign, "origin clear independent");
            Assert(w.LineageBox.SelectedIndex > 0 && w.CampaignBox.Items.Count == 2, "origin limits options");
            w.LineageBox.SelectedIndex = 0;
            Assert(w.CampaignBox.SelectedIndex == 0 && w.CampaignBox.Items.Count > 2, "clear origin");
            ScopeBy(w.CampaignBox, "74e83c39");
            Assert(w.shown.Any(c => c.Save.Slot == 19) && w.shown.All(c => c.Save.Slot != 18), "fresh B");
            // Metadata backfills can add older versions to this lineage.
            var family = w.all.Where(c => c.Save.Origin.StartsWith("1df46165")).ToArray();
            var run = family.Where(c => c.Save.Campaign.StartsWith("4325f61c")).ToArray();
            bool Matches(IEnumerable<SaveCardViewModel> expected) => w.shown.Select(c => c.Save.Id).ToHashSet().SetEquals(expected.Select(c => c.Save.Id));
            Assert(run.Length >= 2 && family.Length > run.Length, "lineage fixture");
            ScopeBy(w.LineageBox, "1df46165");
            Assert(w.CampaignBox.Items.Count == 1 + family.Select(c => c.Save.Campaign).Distinct().Count() && Matches(family), "origin change");
            ScopeBy(w.CampaignBox, "4325f61c");
            Assert(Matches(run), "same run");
            w.CampaignName.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Reference loop");
            w.Commit();
            w.RefreshList();
            Assert(Matches(run) && w.shown.All(c => c.Save.CustomName == "Reference loop"), "filter survives rename");
            Click(w.Bin);
            Click(w.Bin);
            Assert(Matches(run) && w.LineageBox.SelectedIndex > 0 && w.CampaignBox.SelectedIndex > 0, "bin return");
            w.CampaignBox.SelectedIndex = 0;
            Assert(Matches(family) && w.shown.Any(c => c.Save.Slot == 6), "shared origin");
            Assert(!w.LineageBox.SelectedItem.ToString()!.Contains("Reference loop"), "no descendant fallback");
            w.OriginName.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Reference family");
            w.Commit();
            w.RefreshList();
            Assert(Matches(family) && w.shown.All(c => c.Save.OriginName == "Reference family"), "shared origin name");
            Assert(w.shown.Single(c => c.Save.Slot == 6).Save.CustomName != "Reference loop", "distinct child names");
            w.Notes.AppendText("Test annotation");
            Assert(w.Update.IsEnabled, "dirty notes");
            Snapshot("Family");
            w.Notes.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, w.selected!.Save.Notes);
            Assert(!w.Update.IsEnabled, "reverted");

            w.RunBox.SelectedItem = "Playthrough 3";
            Assert(Matches(family.Where(c => c.Run == 3)), "lineage intersection");
            Click(w.Reset);
            w.Query.Text = "Reference family";
            Assert(Matches(family), "origin search");
            Click(w.Reset);
            w.Query.Text = "Reference loop";
            Assert(Matches(run), "search shared name");
            Click(w.Reset);
            var unknown = w.all.Where(c => c.Save.Campaign == "").ToList();
            if (unknown.Count > 0)
            {
                ScopeBy(w.CampaignBox, "");
                Assert(Matches(unknown) && w.Naming.Visibility == Visibility.Collapsed, "unknown");
                Click(w.Reset);
            }
            else
                Assert(!w.CampaignBox.Items.Cast<Scope>().Any(s => s.Key == ""), "no unclassified campaigns");
        }
        int n = w.columns;
        w.Zoom.Value = 375;
        Layout();
        Assert(w.columns < n, "resize");
        w.Zoom.Value = 253;
        var original = w.selected!;
        var old = original.Save;
        try
        {
            Assert(!w.Update.IsEnabled, "no edits");
            w.Notes.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, old.Notes + "x");
            Assert(w.Update.IsEnabled, "notes edited");
            w.Notes.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, old.Notes);
            Assert(!w.Update.IsEnabled, "notes reverted");
            w.Tags.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "interior, Combat, combat");
            w.Notes.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Test sight lines\nLeft stairwell");
            w.Label.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Test capture");
            w.RefreshList();
            Assert(w.Notes.Text.Contains("stairwell") && w.editing, "draft during capture");
            var second = w.shown.First(c => c.Save.Id != old.Id);
            w.SelectCard(second);
            Assert(w.TagBox.Items.Contains("Combat"), "tag available after switching");
            w.SelectCard(w.shown.Single(c => c.Save.Id == old.Id));
            Assert(w.Notes.Text.Contains("stairwell"), "draft saved after switching");
            w.Commit();
            w.RefreshList();
            Assert(!w.Update.IsEnabled, "disabled after saving");
            var rec = w.lib.List().Single(e => e.Id == old.Id);
            Assert(rec.Tags == "interior, Combat" && rec.Notes.Contains("stairwell") && rec.Label == w.Label.Text, "saved");
            w.Query.Text = "sight Combat";
            Assert(w.shown.Count == 1, "keyword search");
            w.Query.Clear();
            w.TagBox.SelectedItem = "Combat";
            Assert(w.shown.Count == 1, "tag filter");
            Click(w.Reset);
            w.ChapterBox.SelectedItem = "Chapter 3";
            w.LocationBox.SelectedItem = "Merchant Hideout";
            w.ModeBox.SelectedItem = "Professional";
            w.RunBox.SelectedItem = "Playthrough 3";
            Assert(w.shown.Count > 0 && w.shown.All(c => c.Save.Chapter == "Chapter 3" && c.Run == 3 && c.Location == "Merchant Hideout"), "combination");
            w.SlotBox.SelectedItem = "Slot 13";
            Assert(w.shown.All(c => c.Save.Slot == 13) && w.shown.Count > 0, "slot");
            Assert(w.Chips.Items.Count == 5 && w.FilterPanel.Visibility == Visibility.Collapsed, "collapsed filters");
            w.MoreFilters.IsChecked = !w.MoreFilters.IsChecked;
            Layout();
            w.Width = 990;
            w.Height = 620;
            Snapshot("Filters");
            Assert(w.Update.TranslatePoint(new Point(), w.Panel).Y + w.Update.ActualHeight <= w.Panel.ActualHeight && w.Update.ActualHeight > 0, "save button stays visible");
            Assert(w.FilterPanel.Visibility == Visibility.Visible && w.Rows.ActualHeight > 180, "expanded at minimum");
            w.MoreFilters.IsChecked = !w.MoreFilters.IsChecked;
            Layout();
            var container = (System.Windows.Controls.ContentPresenter)w.Chips.ItemContainerGenerator.ContainerFromIndex(0);
            Click((Wpf.Ui.Controls.Button)VisualTreeHelper.GetChild(container, 0));
            Assert(w.ChapterBox.SelectedIndex == 0 && w.Chips.Items.Count == 4 && w.SlotBox.SelectedIndex > 0, "remove one filter");
            w.Query.Text = "doesnotexist358030909";
            Assert(w.shown.Count == 0 && w.Selected == null, "empty");
            Click(w.Reset);
            w.SortBox.SelectedIndex = 2;
            Assert(w.shown.Select(c => c.ChapterNo).SequenceEqual(w.shown.Select(c => c.ChapterNo).Order()), "campaign sort");
            w.SortBox.SelectedIndex = 1;
            Assert(w.shown.First().Save.Stamp <= w.shown.Last().Save.Stamp, "oldest");
            w.SortBox.SelectedIndex = 0;
            w.View(true);
            w.Width = 1000;
            w.Height = 695;
            Snapshot("List");
            w.lib.Backups.Export(Path.Combine(w.lib.Root, "browse-export.sqlite"));
            Assert(!w.Reset.IsEnabled, "sorting alone does not enable clear filters");
            w.View(false);
            w.Width = 1360;
            w.Height = 920;
            var sample = w.selected!.Save;
            var photo = w.selected.Image;
            for (int i = 1; i <= 5000; i++)
                w.all.Add(new SaveCardViewModel(sample with
                {
                    Id = -i,
                    Label = "Stress reference " + i
                }, photo, false));
            w.Filter();
            Layout();
            Assert(w.shown.Count >= 5000 && w.Rows.Items.Count >= 1000, "large gallery");
            w.Rows.ScrollIntoView(w.Rows.Items[w.Rows.Items.Count - 1]);
            Layout();
            Assert(w.Rows.ItemContainerGenerator.ContainerFromIndex(0) == null, "offscreen rows virtualized");
            w.Query.Text = "Stress reference 4999";
            Assert(w.shown.Count == 1, "large search");
            w.Query.Clear();
            w.RefreshList();
        }
        finally { w.lib.Annotate(old.Id, old.Label, old.Tags, old.Notes); w.Close(); }
    }

}
