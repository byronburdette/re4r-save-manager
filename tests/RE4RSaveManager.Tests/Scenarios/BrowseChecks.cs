using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RE4RSaveManager.Tests;

static partial class ScenarioWindow
{
    static void Click(System.Windows.Controls.Button b)
    {
        Xunit.Assert.True(b.IsEnabled, $"disabled button {b.Name}");
        if (b.Command != null)
            b.Command.Execute(b.CommandParameter);
        else
            b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    }
    internal static void BrowserChecks(this MainWindow w)
    {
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
        w.CurrentOnly.IsChecked = true;
        Layout();
        Xunit.Assert.True(w.CurrentOnly.IsVisible && w.Reset.IsEnabled);
        Xunit.Assert.Equal(w.all.Where(c => c.Live), w.shown);
        Click(w.Bin);
        Layout();
        Xunit.Assert.False(w.CurrentOnly.IsVisible);
        Click(w.Bin);
        Layout();
        Xunit.Assert.True(w.CurrentOnly.IsChecked == true && w.CurrentOnly.IsVisible);
        Click(w.Reset);
        Xunit.Assert.True(w.CurrentOnly.IsChecked == false && w.shown.Count == w.all.Count);
        Xunit.Assert.True(w.BrowserTitle.Visibility == Visibility.Collapsed, "no archive heading");
        w.ListView.IsChecked = true;
        Layout();
        Xunit.Assert.True(w.compact && w.GridView.IsChecked == false && w.ScaleTools.Visibility == Visibility.Collapsed, "list option");
        w.GridView.IsChecked = true;
        Layout();
        Xunit.Assert.True(!w.compact && w.ListView.IsChecked == false && w.ScaleTools.IsVisible, "grid option");
        var favoriteSample = w.Selected!;
        w.Star.IsChecked = !favoriteSample.Star;
        Xunit.Assert.True(w.lib.List().Single(e => e.Id == favoriteSample.Id).Star != favoriteSample.Star, "favorite toggled");
        w.Star.IsChecked = favoriteSample.Star;
        w.Stars.IsChecked = true;
        Xunit.Assert.True(w.shown.All(c => c.Save.Star) && w.Reset.IsEnabled, "favorites only");
        Click(w.Reset);
        Xunit.Assert.True(!w.favorites && w.shown.Count == w.all.Count, "reset favorites");
        Click(w.Bin);
        Layout();
        Xunit.Assert.True(w.BrowserTitle.IsVisible && w.BrowserTitle.Text == "Recycle Bin", "bin heading");
        Click(w.Bin);
        Layout();
        Xunit.Assert.True(w.BrowserTitle.Visibility == Visibility.Collapsed && w.Bin.IsVisible, "archive toolbar after bin");
        int n = w.columns;
        w.Zoom.Value = 375;
        Layout();
        Xunit.Assert.True(w.columns < n, "resize");
        w.Zoom.Value = 253;
        var original = w.selected!;
        var old = original.Save;
        try
        {
            Xunit.Assert.True(!w.Update.IsEnabled, "no edits");
            w.Notes.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, old.Notes + "x");
            Xunit.Assert.True(w.Update.IsEnabled, "notes edited");
            w.Notes.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, old.Notes);
            Xunit.Assert.True(!w.Update.IsEnabled, "notes reverted");
            w.Tags.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "interior, Combat, combat");
            w.Notes.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Test sight lines\nLeft stairwell");
            w.Label.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Test capture");
            w.RefreshList();
            Xunit.Assert.True(w.Notes.Text.Contains("stairwell") && w.editing, "draft during capture");
            var second = w.shown.First(c => c.Save.Id != old.Id);
            w.SelectCard(second);
            Xunit.Assert.True(w.TagBox.Items.Contains("Combat"), "tag available after switching");
            w.SelectCard(w.shown.Single(c => c.Save.Id == old.Id));
            Xunit.Assert.True(w.Notes.Text.Contains("stairwell"), "draft saved after switching");
            w.Commit();
            w.RefreshList();
            Xunit.Assert.True(!w.Update.IsEnabled, "disabled after saving");
            var rec = w.lib.List().Single(e => e.Id == old.Id);
            Xunit.Assert.True(rec.Tags == "interior, Combat" && rec.Notes.Contains("stairwell") && rec.Label == w.Label.Text, "saved");
            w.Query.Text = "sight Combat";
            Xunit.Assert.True(w.shown.Count == 1, "keyword search");
            w.Query.Clear();
            w.TagBox.SelectedItem = "Combat";
            Xunit.Assert.True(w.shown.Count == 1, "tag filter");
            Click(w.Reset);
            w.ChapterBox.SelectedItem = "Chapter 3";
            w.LocationBox.SelectedItem = "Merchant Hideout";
            w.ModeBox.SelectedItem = "Professional";
            w.RunBox.SelectedItem = "Playthrough 3";
            Xunit.Assert.True(w.shown.Count > 0 && w.shown.All(c => c.Save.Chapter == "Chapter 3" && c.Run == 3 && c.Location == "Merchant Hideout"), "combination");
            w.SlotBox.SelectedItem = "Slot 13";
            Xunit.Assert.True(w.shown.All(c => c.Save.Slot == 13) && w.shown.Count > 0, "slot");
            Xunit.Assert.True(w.Chips.Items.Count == 5 && w.FilterPanel.Visibility == Visibility.Collapsed, "collapsed filters");
            w.MoreFilters.IsChecked = !w.MoreFilters.IsChecked;
            Layout();
            w.Width = 990;
            w.Height = 620;
            Snapshot("Filters");
            Xunit.Assert.True(w.Update.TranslatePoint(new Point(), w.Panel).Y + w.Update.ActualHeight <= w.Panel.ActualHeight && w.Update.ActualHeight > 0, "save button stays visible");
            Xunit.Assert.True(w.FilterPanel.Visibility == Visibility.Visible && w.Rows.ActualHeight > 180, "expanded at minimum");
            w.MoreFilters.IsChecked = !w.MoreFilters.IsChecked;
            Layout();
            var container = (System.Windows.Controls.ContentPresenter)w.Chips.ItemContainerGenerator.ContainerFromIndex(0);
            Click((Wpf.Ui.Controls.Button)VisualTreeHelper.GetChild(container, 0));
            Xunit.Assert.True(w.ChapterBox.SelectedIndex == 0 && w.Chips.Items.Count == 4 && w.SlotBox.SelectedIndex > 0, "remove one filter");
            w.Query.Text = "doesnotexist358030909";
            Xunit.Assert.True(w.shown.Count == 0 && w.Selected == null, "empty");
            Click(w.Reset);
            w.SortBox.SelectedIndex = 2;
            Xunit.Assert.True(w.shown.Select(c => c.ChapterNo).SequenceEqual(w.shown.Select(c => c.ChapterNo).Order()), "campaign sort");
            w.SortBox.SelectedIndex = 1;
            Xunit.Assert.True(w.shown.First().Save.Stamp <= w.shown.Last().Save.Stamp, "oldest");
            w.SortBox.SelectedIndex = 0;
            w.View(true);
            w.Width = 1000;
            w.Height = 695;
            Snapshot("List");
            w.lib.Backups.Export(Path.Combine(w.lib.Root, "browse-export.sqlite"));
            Xunit.Assert.True(!w.Reset.IsEnabled, "sorting alone does not enable clear filters");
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
            Xunit.Assert.True(w.shown.Count >= 5000 && w.Rows.Items.Count >= 1000, "large gallery");
            w.Rows.ScrollIntoView(w.Rows.Items[w.Rows.Items.Count - 1]);
            Layout();
            Xunit.Assert.True(w.Rows.ItemContainerGenerator.ContainerFromIndex(0) == null, "offscreen rows virtualized");
            w.Query.Text = "Stress reference 4999";
            Xunit.Assert.True(w.shown.Count == 1, "large search");
            w.Query.Clear();
            w.RefreshList();
        }
        finally { w.lib.Annotate(old.Id, old.Label, old.Tags, old.Notes); w.Close(); }
    }

}
