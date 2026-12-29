using System.IO;
using Xunit;

namespace RE4RSaveManager.Tests;

public class BrowserViewModelTests
{
    [Fact]
    public void CurrentOnlyUsesLiveVersionsAndIncludesAutosaveInSlotOrder()
    {
        var archived = new SaveCardViewModel(Sample() with
        {
            Stamp = 999,
            Star = true
        }, null, false);
        var manual = new SaveCardViewModel(Sample() with
        {
            Id = 2,
            Stamp = 1,
            Star = true
        }, null, true);
        var auto = new SaveCardViewModel(Sample() with
        {
            Id = 3,
            Slot = 0
        }, null, true);
        SaveCardViewModel[] cards = [archived, manual, auto];
        var filter = new SaveFilter(Sort: 4, CurrentOnly: true);
        Assert.Equal([auto, manual], filter.Apply(cards));
        Assert.Same(manual, Assert.Single((filter with
        {
            Favorites = true
        }).Apply(cards)));
        Assert.Empty(filter.Apply([archived]));
    }

    private static Entry Sample() => new(1, 1, "example", DateTime.UtcNow.Ticks, "", "", null, "", "Farm", false)
    {
        Campaign = Guid.NewGuid().ToString("N"),
        Tags = "Interior, Farm"
    };

    [Theory]
    [InlineData("")]
    [InlineData("CHAPTER 16\nGame Mode: STANDARD\nTimes Saved: 8\nNumber of Playthroughs: 2")]
    [InlineData("Kapitel 6\nGespeichert: 506")]
    public void NativeFieldsDriveFiltersEvenWithoutEnglishDetails(string description)
    {
        var row = new MenuRow(new MenuLocation(22300, 1, 2, 0, 3, false, false), 40, 506, 3);
        var entry = Sample() with
        {
            Menu = row,
            Detail = description
        };
        var card = new SaveCardViewModel(entry, null, false);
        Assert.Equal(6, card.ChapterNo);
        Assert.Equal("Chapter 6", entry.Chapter);
        Assert.Equal(506, card.Count);
        Assert.Equal(4, card.Run);
        Assert.Equal("Professional", card.Mode);
        Assert.Equal("Location pending", card.Location);
        Assert.Equal(description, entry.Detail);
    }

    [Theory]
    [InlineData(10, "ASSISTED")]
    [InlineData(20, "STANDARD")]
    [InlineData(30, "HARDCORE")]
    [InlineData(40, "PROFESSIONAL")]
    [InlineData(99, null)]
    public void DifficultyUsesTheSameNativeRanksForMenuAndLoadedData(int id, string? expected)
    {
        var sample = Sample();
        var menu = sample with
        {
            Menu = new MenuRow(default, id, 1, 0),
            Detail = "Modus: OTHER\nAnzahl: 1\n00:00:10\nKapitel 6\nOrt: Haus\nZiel: Fliehen\nRunde: 1\nSprache: Deutsch"
        };
        Assert.Equal(expected ?? "OTHER", menu.Mode);
        Assert.Equal(expected ?? "", MenuProjection.WithLoadedFacts(sample, 22300, 1, id).Mode);
    }

    [Fact]
    public void OnlyNativeCampaignCompletionDisplaysNewPlaythrough()
    {
        var location = new MenuLocation(25400, 1, 1, 0, 1, true, false);
        var entry = Sample() with
        {
            Label = "",
            Detail = "CHAPTER 16\nGame Mode: PROFESSIONAL",
            Menu = new MenuRow(location, 40, 200, 1)
        };
        var completed = new SaveCardViewModel(entry, null, true);
        var regular = new SaveCardViewModel(entry with
        {
            Menu = new MenuRow(location with
            {
                CampaignCleared = false,
                ChapterCleared = true
            }, 40, 200, 1)
        }, null, false);
        Assert.Equal(16, completed.ChapterNo);
        Assert.Equal("COMPLETED", completed.Chapter);
        Assert.Equal("New Playthrough", entry.Title);
        Assert.Contains("Completed", completed.ListSummary);
        Assert.Equal("Chapter 16", regular.ChapterLabel);
        Assert.Equal("My label", (entry with
        {
            Label = "My label"
        }).Title);
        SaveCardViewModel[] cards = [regular, completed];
        Assert.Equal([completed], new SaveFilter(Chapter: "Completed").Apply(cards));
        Assert.Equal([completed], new SaveFilter("new playthrough", Slot: entry.SlotName).Apply(cards));
        Assert.Equal([regular], new SaveFilter(Chapter: "Chapter 16").Apply(cards));
    }

    [Fact]
    public void CampaignAndLineageRemainDistinctAcrossRuns()
    {
        var root = Sample();
        var child = Sample() with
        {
            History = root.Campaign
        };
        var unrelated = Sample();
        SaveCardViewModel[] cards = [new(root, null, false), new(child, null, false), new(unrelated, null, false)];
        Assert.Equal(cards[0].Run, cards[2].Run);
        Assert.Equal([cards[0], cards[1]], new SaveFilter(Lineage: root.Campaign).Apply(cards));
        Assert.Same(cards[1], Assert.Single(new SaveFilter(Campaign: child.Campaign, Lineage: root.Campaign).Apply(cards)));
        Assert.Empty(new SaveFilter(Campaign: unrelated.Campaign, Lineage: root.Campaign).Apply(cards));
    }
    [Fact]
    public void SaveCommandTracksRealEditsAndReverts()
    {
        int saves = 0;
        var vm = new BrowserViewModel((_, _) => { }, () => saves++);
        var item = Sample();
        vm.Select(item);
        vm.Label = " Farm ";
        vm.Tags = "Interior, Farm, farm";
        void Edit(string notes) => vm.Notes = notes;
        Edit("");
        Assert.False(vm.SaveCommand.CanExecute(null));
        Edit("reference");
        Assert.True(vm.SaveCommand.CanExecute(null));
        vm.SaveCommand.Execute(null);
        Assert.Equal(1, saves);
        Edit("");
        Assert.False(vm.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void LateCampaignMetadataPreservesNotesAndFailedSaveKeepsDraft()
    {
        bool fail = true;
        Entry? written = null;
        var vm = new BrowserViewModel((_, edited) =>
        {
            if (fail)
                throw new IOException("locked");
            written = edited;
        }, () => { });
        var sample = Sample() with
        {
            CustomName = "Run",
            OriginName = "Root"
        };
        vm.Select(sample with
        {
            Campaign = "",
            CustomName = "",
            OriginName = ""
        });
        vm.Notes = "Farm lighting";
        vm.Select(sample);
        Assert.Equal("Run", vm.CampaignName);
        Assert.Equal("Root", vm.OriginName);
        vm.Tags = "lighting, Lighting, test";
        Assert.Throws<IOException>(() => vm.Commit([]));
        Assert.True(vm.IsDirty);
        fail = false;
        Assert.Equal(vm.Commit([]), written);
        Assert.Equal("Farm lighting", written!.Notes);
        Assert.Equal("lighting, test", written.Tags);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void BinRestoresArchiveFiltersAndResetKeepsSort()
    {
        var vm = new FilterViewModel();
        var state = new SaveFilter("test", Lineage: "", Favorites: true, Tag: "lighting", Sort: 3);
        vm.Set(state);
        vm.SwitchBin();
        Assert.Equal(new SaveFilter(), vm.Current);
        vm.Set(new(Sort: 2, Query: "discard"));
        Assert.Equal(3, vm.ArchiveSort);
        vm.SwitchBin();
        Assert.Equal(state, vm.Current);
        Assert.Single(vm.Chips).Remove.Execute(null);
        Assert.Equal(state with
        {
            Tag = null
        }, vm.Current);
        vm.Reset.Execute(null);
        Assert.Equal(new SaveFilter(Sort: 3), vm.Current);
        Assert.False(vm.Reset.CanExecute(null));
    }

    [Fact]
    public void CampaignChoiceLinksTheOriginAndKeepsIndependentNames()
    {
        var origin = Sample() with
        {
            OriginName = "Family"
        };
        var child = Sample() with
        {
            History = origin.Campaign,
            CustomName = "Reference run",
            OriginName = "Family"
        };
        SaveCardViewModel[] cards = [new(origin, null, false), new(child, null, false), new(Sample(), null, false)];
        var state = FilterViewModel.ChooseCampaign(new(Campaign: child.Campaign), cards);
        Assert.Equal(origin.Campaign, state.Lineage);
        var choices = FilterViewModel.Choices(cards, false, state.Lineage);
        Assert.Equal(3, choices.Count);
        Assert.StartsWith("Reference run", choices.Single(c => c.Key == child.Campaign).Title);
        Assert.StartsWith("Family", FilterViewModel.Choices(cards, true, null).Single(c => c.Key == origin.Campaign).Title);
    }
}
