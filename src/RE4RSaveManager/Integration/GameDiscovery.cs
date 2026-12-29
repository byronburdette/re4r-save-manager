using System.IO;
using Microsoft.Win32;

namespace RE4RSaveManager;

internal static class GameDiscovery
{
    const string GameId = "2050650";

    public static Paths Find()
    {
        try
        {
            var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            return Find(steam);
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return new("", "");
        }
    }

    internal static Paths Find(string steam)
    {
        if (!Path.IsPathFullyQualified(steam))
            return new("", "");
        steam = Path.GetFullPath(steam);
        var libraries = Values(Path.Combine(steam, "steamapps", "libraryfolders.vdf"), "path")
            .Where(Path.IsPathFullyQualified).Prepend(steam);
        var games = libraries.SelectMany(library =>
        {
            var apps = Path.Combine(library, "steamapps");
            return Values(Path.Combine(apps, $"appmanifest_{GameId}.acf"), "installdir")
                .Where(name => name is not ("" or "." or "..") && Path.GetFileName(name) == name)
                .Select(name => Path.Combine(apps, "common", name));
        }).Where(IsGame).Select(path => Path.Combine(path, "reframework"));

        string saves = "";
        try
        {
            saves = Unique(Directory.EnumerateDirectories(Path.Combine(steam, "userdata"))
                .Where(dir => uint.TryParse(Path.GetFileName(dir), out _))
                .Select(dir => Path.Combine(dir, GameId, "remote", "win64_save")).Where(HasSaves));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return new(saves, Unique(games));
    }

    static string Unique(IEnumerable<string> candidates)
    {
        var paths = candidates.Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
        return paths.Length == 1 ? paths[0] : "";
    }

    // Steam stores each path and install directory as a quoted key/value pair.
    static IEnumerable<string> Values(string file, string key)
    {
        try
        {
            if (File.Exists(file))
                return File.ReadAllLines(file).Select(line => line.Split('"'))
                    .Where(parts => parts.Length >= 5 && parts[1].Equals(key, StringComparison.OrdinalIgnoreCase))
                    .Select(parts => parts[3].Replace(@"\\", @"\"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return [];
    }

    static bool IsGame(string path) => Path.IsPathFullyQualified(path) && File.Exists(Path.Combine(path, "re4.exe"));
    public static string FrameworkFolder(string path) => IsGame(path) ? Path.Combine(path, "reframework") : path;
    public static bool HasSaves(string path) => Path.IsPathFullyQualified(path) && File.Exists(Path.Combine(path, "data00-1.bin"));
    public static bool HasFramework(string path) => Path.IsPathFullyQualified(path) &&
        Directory.Exists(Path.Combine(path, "autorun")) && Directory.Exists(Path.Combine(path, "data"));

    public static string Describe(string path)
    {
        if (HasFramework(path))
        {
            var game = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path));
            if (game != null && IsGame(game) && !File.Exists(Path.Combine(game, "dinput8.dll")))
                return "REFramework folders found. Check that your mod loader is installed before starting RE4R.";
            return "REFramework folders detected.";
        }
        if (Path.IsPathFullyQualified(path) && Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path)) is string parent && IsGame(parent))
            return File.Exists(Path.Combine(parent, "dinput8.dll"))
                ? "RE4R found. Run it once, close it and check again for the REFramework folders."
                : "RE4R found. REFramework hasn't been detected.";
        return "Browse to the folder containing re4.exe or select the reframework folder directly.";
    }
}
