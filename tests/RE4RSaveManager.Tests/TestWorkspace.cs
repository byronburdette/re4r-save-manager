using System.IO;

namespace RE4RSaveManager.Tests;

// The xUnit process owns the folder even when a desktop child crashes or times out.
internal sealed class TestWorkspace : IDisposable
{
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public string Root
    {
        get;
    }

    public TestWorkspace()
    {
        Root = Location(Id);
        Directory.CreateDirectory(Root);
    }

    internal static string Location(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _))
            throw new ArgumentException("Invalid test workspace ID.", nameof(id));
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RE4RSaveManager.slnx")))
            directory = directory.Parent;
        if (directory == null)
            throw new DirectoryNotFoundException("Run tests from a build inside the repository.");
        return Path.Combine(directory.FullName, ".local", "test-" + id);
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
            Directory.Delete(Root, recursive: true);
    }
}
