using System.IO;

namespace RE4RSaveManager.Tests;

static class ScenarioHost
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args is not [("restart" or "tray" or "hidden" or "archive" or "load"), var id])
            return 2;
        try
        {
            var root = TestWorkspace.Location(id);
            if (!Directory.Exists(root) || Directory.EnumerateFileSystemEntries(root).Any())
                return 2;
            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
            if (args[0] == "restart")
                return ScenarioWindow.RestartChecks(root);
            if (args[0] is "tray" or "hidden")
                return ScenarioWindow.TrayChecks(root, args[0] == "hidden");
            App.CreateApplication();
            return Checks.Run(root, args[0] == "load");
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
