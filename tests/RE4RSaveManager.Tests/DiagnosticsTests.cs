using System.IO;
using Xunit;

namespace RE4RSaveManager.Tests;

public class DiagnosticsTests
{
    [Fact]
    public void FailuresAreThrottledRedactedAndRotated()
    {
        using var workspace = new TestWorkspace();
        var error = new IOException("private annotation and folder " + workspace.Root);
        using (var log = new Diagnostics(workspace.Root, 100))
        {
            for (int i = 0; i < 100; i++)
                log.Record(Operation.Capture, error);
            foreach (var op in Enum.GetValues<Operation>())
                log.Record(op, error);
        }
        var files = Directory.GetFiles(Path.Combine(workspace.Root, "Logs"));
        Assert.Equal(3, files.Length);
        string entries = string.Concat(files.Select(File.ReadAllText));
        Assert.Contains("IOException", entries);
        Assert.DoesNotContain("private", entries);
        Assert.DoesNotContain(workspace.Root, entries);
    }

    [Fact]
    public void ARepeatedFailureWritesOneLine()
    {
        using var workspace = new TestWorkspace();
        using (var log = new Diagnostics(workspace.Root))
            Parallel.For(0, 100, _ => log.Record(Operation.Metadata, new InvalidDataException()));
        Assert.Single(File.ReadLines(Path.Combine(workspace.Root, "Logs", "Manager.log")));
    }
}
