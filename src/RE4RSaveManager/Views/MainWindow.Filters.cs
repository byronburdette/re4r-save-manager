using System.Windows;
using System.Windows.Controls;


namespace RE4RSaveManager;

public partial class MainWindow
{
    void LinkScopes(ComboBox changed)
    {
        rebuilding = true;
        try
        {
            if (changed == LineageBox)
            {
                // An explicit origin choice always starts with its entire family.
                CampaignBox.SelectedIndex = 0;
            }
            else if (CampaignBox.SelectedItem is Scope { Key: string id })
            {
                var origin = all.First(c => c.Save.Campaign == id).Save.Origin;
                LineageBox.SelectedItem = LineageBox.Items.Cast<Scope>().First(s => s.Key == origin);
            }
            CampaignOptions();
        }
        finally { rebuilding = false; }
    }

    sealed record ActiveFilter(ComboBox Box, string Label)
    {
        public string RemoveLabel => "Remove " + Label;
    }
    void ClearFilter(object sender, RoutedEventArgs args)
    {
        if (sender is FrameworkElement { DataContext: ActiveFilter filter })
            filter.Box.SelectedIndex = 0;
    }
    void UpdateFilterBar()
    {
        var active = new[] { ChapterBox, LocationBox, ModeBox, RunBox, SlotBox, TagBox }
         .Where(b => b.SelectedIndex > 0)
         .Select(b => new ActiveFilter(b, (b == TagBox ? "Tag · " : "") + b.SelectedItem)).ToArray();
        if (Chips.ItemsSource is ActiveFilter[] prior && prior.SequenceEqual(active))
            return;
        Chips.ItemsSource = active;
        FilterLabel.Text = active.Length == 0 ? "Filters" : $"Filters  ({active.Length})";
    }
}
