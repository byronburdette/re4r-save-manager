namespace RE4RSaveManager;

sealed record SaveFilter(string Query = "", string? Campaign = null, string? Lineage = null, bool Favorites = false,
 string? Chapter = null, string? Location = null, string? Mode = null, string? Run = null, string? Slot = null, string? Tag = null, int Sort = 0, bool CurrentOnly = false)
{
    public List<SaveCardViewModel> Apply(IEnumerable<SaveCardViewModel> all)
    {
        var tokens = Query.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var cards = all.Where(c =>
            (Campaign == null || Campaign == c.Save.Campaign) &&
            (Lineage == null || Lineage == c.Save.Origin) &&
            (!Favorites || c.Save.Star) &&
            (!CurrentOnly || c.Live) &&
            (Chapter == null || Chapter == c.ChapterLabel) &&
            (Location == null || Location == c.Location) &&
            (Mode == null || Mode == c.Mode) &&
            (Run == null || Run == c.RunLabel) &&
            (Slot == null || Slot == c.Save.SlotName) &&
            (Tag == null || c.Labels.Contains(Tag, StringComparer.OrdinalIgnoreCase)) &&
            (tokens.Length == 0 || tokens.All(q => c.Search.Contains(q, StringComparison.OrdinalIgnoreCase))));
        return (Sort switch
        {
            1 => cards.OrderBy(c => c.Save.Stamp).ThenBy(c => c.Save.Id),
            2 => cards.OrderBy(c => c.ChapterNo).ThenBy(c => c.Progress < 0 ? 999 : c.Progress).ThenBy(c => c.Run).ThenBy(c => c.Count).ThenBy(c => c.Save.Stamp),
            3 => cards.OrderBy(c => c.Location).ThenByDescending(c => c.Save.Stamp),
            4 => cards.OrderBy(c => c.Save.Slot).ThenByDescending(c => c.Save.Stamp),
            _ => cards
        }).ToList();
    }
}
