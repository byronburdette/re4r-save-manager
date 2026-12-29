using System.Windows.Controls;

namespace RE4RSaveManager;

public partial class MainWindow
{
    readonly FilterViewModel filters = new();

    SaveFilter ReadFilters()
    {
        static string? Option(ComboBox box) => box.SelectedIndex <= 0 ? null : (string?)box.SelectedItem;
        return new(Query.Text, (CampaignBox.SelectedItem as Scope)?.Key, (LineageBox.SelectedItem as Scope)?.Key,
            favorites, Option(ChapterBox), Option(LocationBox), Option(ModeBox), Option(RunBox),
            Option(SlotBox), Option(TagBox), SortBox.SelectedIndex, CurrentOnly.IsChecked == true);
    }

    void CampaignOptions()
    {
        static void Populate(ComboBox box, List<Scope> options, string? key)
        {
            box.ItemsSource = options;
            box.SelectedIndex = Math.Max(0, options.FindIndex(o => o.Key == key));
        }
        Populate(LineageBox, FilterViewModel.Choices(all, true, null), filters.Current.Lineage);
        Populate(CampaignBox, FilterViewModel.Choices(all, false, (LineageBox.SelectedItem as Scope)?.Key),
            filters.Current.Campaign);
    }

    void ApplyFilters()
    {
        var state = filters.Current;
        Query.Text = state.Query;
        favorites = state.Favorites;
        CurrentOnly.IsChecked = state.CurrentOnly;
        SortBox.SelectedIndex = state.Sort;
        CampaignOptions();
        Choose(ChapterBox, state.Chapter);
        Choose(LocationBox, state.Location);
        Choose(ModeBox, state.Mode);
        Choose(RunBox, state.Run);
        Choose(SlotBox, state.Slot);
        Choose(TagBox, state.Tag);

        static void Choose(ComboBox box, string? value) =>
            box.SelectedIndex = value == null ? 0 : Math.Max(0, box.Items.IndexOf(value));
    }

    void UpdateFilterBar()
    {
        Chips.ItemsSource = filters.Chips;
        int count = filters.Chips.Count;
        FilterLabel.Text = count == 0 ? "Filters" : $"Filters  ({count})";
    }
}
