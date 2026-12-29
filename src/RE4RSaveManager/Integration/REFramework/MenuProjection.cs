namespace RE4RSaveManager;

static class MenuProjection
{
    internal static Entry WithLoadedFacts(Entry entry, int chapter, int count, int difficulty)
    {
        if (entry.Detail != "" || entry.Fields != "" || entry.Campaign == "")
            return entry;
        int number = StoryChapters.Number(chapter);
        return entry with
        {
            LoadedCount = count,
            MatchedChapter = number > 0 ? number : null,
            MatchedMode = MenuRow.DifficultyName(difficulty)
        };
    }

    internal static List<Entry> Apply(List<Entry> rows, Func<long, Entry?>? prior,
        IReadOnlyDictionary<(string, long), string> labels)
    {
        // Older libraries may have fields but no stored thumbnail.
        for (int i = 0; i < rows.Count; i++)
        {
            var e = rows[i];
            if (e.Fields == "")
                continue;
            // Reuse only the parsed native data. Display evidence depends on the entire new result.
            var old = prior?.Invoke(e.Id);
            var menu = old?.Slot == e.Slot && old.Fields == e.Fields ? old.Menu : null;
            if ((menu ?? ParseFields(e.Fields, e.Slot, out _)) is not MenuRow parsed)
            {
                rows[i] = e with
                {
                    Fields = ""
                };
                continue;
            }
            rows[i] = e with
            {
                Menu = parsed,
                NativePlace = parsed.Location.CampaignCleared ? null : labels.GetValueOrDefault(("area", parsed.Location.Gimmick)),
                NativeGoal = parsed.Location.CampaignCleared ? null : labels.GetValueOrDefault(("goal", parsed.Location.Purpose)),
                Pattern = parsed.Pattern ?? e.Pattern
            };
        }
        // Derive only evidence-backed display values. Keep the exact file description separate.
        if (!rows.Any(e => e.Detail == "" && e.Fields != ""))
            return rows;
        var places = new Dictionary<MenuLocation, HashSet<(string place, int? chapter, string goal)>>();
        var modes = new Dictionary<int, HashSet<string>>();
        foreach (var e in rows.Where(e => e.Fields != "" && e.Detail != "").DistinctBy(e => (e.Fields, e.Detail)))
        {
            var row = e.Menu!.Value;
            int id = row.Difficulty;
            if (!modes.TryGetValue(id, out var names))
                modes[id] = names = new();
            if (e.Mode != "")
                names.Add(e.Mode);
            if (e.Completed || e.NativePlace == null && string.IsNullOrEmpty(e.Description?.Area))
                continue;
            var key = row.Location;
            if (!places.TryGetValue(key, out var choices))
                places[key] = choices = new();
            choices.Add((e.Place, e.ChapterNumber, e.Goal));
        }
        for (int i = 0; i < rows.Count; i++)
        {
            var e = rows[i];
            if (e.Fields == "" || e.Detail != "")
                continue;
            var row = e.Menu!.Value;
            if (places.TryGetValue(row.Location, out var choices) && choices.Count == 1)
            {
                var choice = choices.First();
                e = e with
                {
                    MatchedPlace = choice.place,
                    MatchedChapter = choice.chapter,
                    MatchedGoal = choice.goal
                };
            }
            if (modes.TryGetValue(row.Difficulty, out var names) && names.Count == 1)
                e = e with
                {
                    MatchedMode = names.First()
                };
            rows[i] = e;
        }
        return rows;
    }
}
