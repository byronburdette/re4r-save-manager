using Xunit;

namespace RE4RSaveManager.Tests;

public class ThumbnailTests
{
    [Fact]
    public void NewLibraryContainsAllNativeImagesInOriginalOrder()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        using var workspace = new TestWorkspace();
        Bootstrap.Create(workspace.Root);
        using var store = new ArchiveStore(workspace.Root, new Paths(workspace.Root, workspace.Root));
        var bytes = Enumerable.Range(0, 32).SelectMany(store.Picture).ToArray();
        Assert.Equal("C618597C63DECB37EC88BF898A835A210B6DBFC0EDBD416D5C4D86C3F2B8A5EF", SaveFiles.Hash(bytes));
    }

    [Fact]
    public void ExistingLibraryFillsOnlyMissingImagesAndSkipsRepeatWrites()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        using var workspace = new TestWorkspace();
        Bootstrap.Create(workspace.Root, SyntheticArchive.Seed);
        using var store = new ArchiveStore(workspace.Root, new Paths(workspace.Root, workspace.Root));
        var saves = store.List().Select(s => s.Sha).ToArray();
        byte[] prior = [1, 2, 3];
        store.Exec("INSERT INTO pictures VALUES(5,$0,$1)", prior, SaveFiles.Hash(prior));
        Bootstrap.EnsureThumbnails(store.db);
        Assert.Equal(prior, store.Picture(5));
        Assert.All(Enumerable.Range(0, 32), index => Assert.NotEmpty(store.Picture(index)));
        Assert.Equal(saves, store.List().Select(s => s.Sha));
        using var changes = store.Cmd("SELECT total_changes()");
        var before = changes.ExecuteScalar();
        Bootstrap.EnsureThumbnails(store.db);
        Assert.Equal(before, changes.ExecuteScalar());
    }

    // Independent reference from native menu measurements and chapter settings.
    // Indices are progress values, not the number of times the player saved.
    static readonly Dictionary<int, int[]> Expected = new()
    {
        [21100] = [17, 0],
        [21200] = [18, 1, 19],
        [21300] = [20, 21, 2],
        [22100] = [3, 22],
        [22200] = [4],
        [22300] = [5],
        [23100] = [6, 23],
        [23200] = [24, 7],
        [23300] = [8, 25, 26],
        [24100] = [9, 27],
        [24200] = [28, 10, 29],
        [24300] = [11],
        [25100] = [30, 12],
        [25200] = [13, 31],
        [25300] = [14],
        [25400] = [15],
    };

    [Fact]
    public void MainStoryUsesEveryNativePattern()
    {
        Assert.Equal(0, StoryChapters.Number(21101));
        Assert.Equal(0, StoryChapters.Number(21400));
        Assert.Equal(Enumerable.Range(1, 16), Expected.Keys.Select(StoryChapters.Number));
        var seen = new HashSet<int>();
        foreach (var (chapter, patterns) in Expected)
        {
            for (int progress = 0; progress < patterns.Length; progress++)
            {
                Assert.Equal(patterns[progress], ThumbnailMap.Resolve(chapter, progress, false));
                Assert.True(seen.Add(patterns[progress]));
                Assert.Equal(16, ThumbnailMap.Resolve(chapter, progress, true));
            }
            Assert.Equal(0, ThumbnailMap.Resolve(chapter, patterns.Length, false));
        }
        Assert.True(seen.Add(16));
        Assert.Equal(Enumerable.Range(0, 32), seen.Order());
        Assert.Null(ThumbnailMap.Resolve(-1, 0, false));
    }
}
