using System.IO;
using System.Windows;

namespace RE4RSaveManager.Tests;

static partial class ScenarioWindow
{
    internal static int CampaignChecks(string root)
    {
        const string first = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        const string second = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
        const string origin = "cccccccccccccccccccccccccccccccc";
        const string sequel = "dddddddddddddddddddddddddddddddd";
        const string third = "eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee";
        var paths = new Paths(Directory.CreateDirectory(Path.Combine(root, "saves")).FullName,
            Directory.CreateDirectory(Path.Combine(root, "framework")).FullName);
        Bootstrap.Create(root, SyntheticArchive.Seed);
        using var lib = new ArchiveStore(root, paths);
        void Add(int slot, string campaign, string history = "")
        {
            byte[] data = new byte[4796];
            "DSSS"u8.CopyTo(data);
            data[10] = (byte)slot;
            lib.Exec("INSERT INTO saves(slot,sha,stamp,bytes) VALUES($0,$1,$2,$3)",
                slot, SaveFiles.Hash(data), DateTime.UnixEpoch.AddDays(slot).Ticks, data);
            lib.Exec("INSERT INTO save_campaign VALUES(last_insert_rowid(),$0,$1)", campaign, history);
        }
        Add(18, first);
        Add(19, second);
        Add(6, origin);
        Add(7, sequel, origin);
        Add(8, third, $"{origin},{sequel}");
        Add(9, third, $"{origin},{sequel}");

        var w = new MainWindow(lib) { ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
        w.Show();
        try
        {
            void ScopeBy(System.Windows.Controls.ComboBox box, string id) => box.SelectedItem = box.Items.Cast<Scope>().Single(s => s.Key == id);
            ScopeBy(w.CampaignBox, first);
            Xunit.Assert.True(w.shown.Any(c => c.Save.Slot == 18) && w.shown.All(c => c.Save.Slot != 19), "fresh A");
            var oldCampaign = w.CampaignName.Text;
            w.CampaignName.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "First run");
            w.OriginName.Clear();
            w.Commit();
            w.RefreshList();
            ScopeBy(w.LineageBox, first);
            Xunit.Assert.True(!w.LineageBox.SelectedItem.ToString()!.Contains("First run"), "no origin inheritance");
            w.OriginName.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Family A");
            w.Commit();
            w.RefreshList();
            Xunit.Assert.True(w.CampaignName.Text == "First run" && w.LineageBox.SelectedItem.ToString()!.Contains("Family A"), "same GUID separate names");
            w.CampaignName.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, oldCampaign);
            w.Commit();
            w.RefreshList();
            Xunit.Assert.True(w.OriginName.Text == "Family A", "campaign rename independent");
            w.OriginName.Clear();
            w.Commit();
            w.RefreshList();
            Xunit.Assert.True(w.CampaignName.Text == oldCampaign, "origin clear independent");
            Xunit.Assert.True(w.LineageBox.SelectedIndex > 0 && w.CampaignBox.Items.Count == 2, "origin limits options");
            w.LineageBox.SelectedIndex = 0;
            Xunit.Assert.True(w.CampaignBox.SelectedIndex == 0 && w.CampaignBox.Items.Count > 2, "clear origin");
            ScopeBy(w.CampaignBox, second);
            Xunit.Assert.True(w.shown.Any(c => c.Save.Slot == 19) && w.shown.All(c => c.Save.Slot != 18), "fresh B");
            var family = w.all.Where(c => c.Save.Origin == origin).ToArray();
            var run = family.Where(c => c.Save.Campaign == third).ToArray();
            bool Matches(IEnumerable<SaveCardViewModel> expected) => w.shown.Select(c => c.Save.Id).ToHashSet().SetEquals(expected.Select(c => c.Save.Id));
            Xunit.Assert.True(run.Length == 2 && family.Length == 4, "lineage fixture");
            ScopeBy(w.LineageBox, origin);
            Xunit.Assert.True(w.CampaignBox.Items.Count == 1 + family.Select(c => c.Save.Campaign).Distinct().Count() && Matches(family), "origin change");
            ScopeBy(w.CampaignBox, third);
            Xunit.Assert.True(Matches(run), "same run");
            w.CampaignName.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Reference loop");
            w.Commit();
            w.RefreshList();
            Xunit.Assert.True(Matches(run) && w.shown.All(c => c.Save.CustomName == "Reference loop"), "filter survives rename");
            Click(w.Bin);
            Click(w.Bin);
            Xunit.Assert.True(Matches(run) && w.LineageBox.SelectedIndex > 0 && w.CampaignBox.SelectedIndex > 0, "bin return");
            w.CampaignBox.SelectedIndex = 0;
            Xunit.Assert.True(Matches(family) && w.shown.Any(c => c.Save.Slot == 6), "shared origin");
            Xunit.Assert.True(!w.LineageBox.SelectedItem.ToString()!.Contains("Reference loop"), "no descendant fallback");
            w.OriginName.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Reference family");
            w.Commit();
            w.RefreshList();
            Xunit.Assert.True(Matches(family) && w.shown.All(c => c.Save.OriginName == "Reference family"), "shared origin name");
            Xunit.Assert.True(w.shown.Single(c => c.Save.Slot == 6).Save.CustomName != "Reference loop", "distinct child names");
            w.Notes.AppendText("Test annotation");
            Xunit.Assert.True(w.Update.IsEnabled, "dirty notes");
            w.Notes.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, w.selected!.Save.Notes);
            Xunit.Assert.True(!w.Update.IsEnabled, "reverted");

            w.RunBox.SelectedItem = "Playthrough 3";
            Xunit.Assert.True(w.shown.Count == 2, "two saves from the third run");
            Xunit.Assert.True(Matches(family.Where(c => c.Run == 3)), "lineage intersection");
            Click(w.Reset);
            w.Query.Text = "Reference family";
            Xunit.Assert.True(Matches(family), "origin search");
            Click(w.Reset);
            w.Query.Text = "Reference loop";
            Xunit.Assert.True(Matches(run), "search shared name");
            Click(w.Reset);
            var unknown = w.all.Where(c => c.Save.Campaign == "").ToList();
            Xunit.Assert.True(unknown.Count == 2, "unclassified fixture");
            ScopeBy(w.CampaignBox, "");
            Xunit.Assert.True(Matches(unknown) && w.Naming.Visibility == Visibility.Collapsed, "unknown");
            Click(w.Reset);
            lib.Exec("INSERT INTO save_campaign SELECT id,$0,'' FROM saves WHERE slot=13", first);
            w.RefreshList();
            Xunit.Assert.True(!w.CampaignBox.Items.Cast<Scope>().Any(s => s.Key == ""), "no unclassified campaigns");
            return 0;
        }
        finally { w.Close(); }
    }
}
