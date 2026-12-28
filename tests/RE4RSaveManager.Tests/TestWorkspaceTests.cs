using System.IO;
using Xunit;

namespace RE4RSaveManager.Tests;

public class TestWorkspaceTests
{
    [Fact]
    public void FailureCleansOnlyTheOwnedFolder()
    {
        using var sibling = new TestWorkspace();
        string? path = null;
        void SimulateFailure()
        {
            using var workspace = new TestWorkspace();
            path = workspace.Root;
            var nested = Directory.CreateDirectory(Path.Combine(path, "nested"));
            File.WriteAllText(Path.Combine(nested.FullName, "file.txt"), "test");
            throw new InvalidOperationException("Simulated failure");
        }
        Assert.Throws<InvalidOperationException>(SimulateFailure);
        Assert.NotNull(path);
        Assert.False(Directory.Exists(path));
        Assert.True(Directory.Exists(sibling.Root));
    }
}
