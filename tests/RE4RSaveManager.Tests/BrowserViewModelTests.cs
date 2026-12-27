using Xunit;


namespace RE4RSaveManager.Tests;

public class BrowserViewModelTests
{
    private static Entry Sample() => new(1, 1, "example", DateTime.UtcNow.Ticks, "", "", null, "", "Farm", false)
    {
        Campaign = Guid.NewGuid().ToString("N"),
        Tags = "Interior, Farm"
    };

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
        var vm = new BrowserViewModel(() => saves++);
        var item = Sample();
        void Edit(string notes) => vm.CheckEdits(item, " Farm ", "Interior, Farm, farm", notes, "", "");
        Edit("");
        Assert.False(vm.SaveCommand.CanExecute(null));
        Edit("reference");
        Assert.True(vm.SaveCommand.CanExecute(null));
        vm.SaveCommand.Execute(null);
        Assert.Equal(1, saves);
        Edit("");
        Assert.False(vm.SaveCommand.CanExecute(null));
    }
}
