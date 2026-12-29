using System.IO;
using Xunit.Runner.InProc.SystemConsole;

namespace RE4RSaveManager.Tests;

static class ScenarioHost
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args is not ["--scenario" or "benchmark", ..])
            return ConsoleRunner.Run(args).GetAwaiter().GetResult();

        try
        {
            if (args is ["benchmark", var profile])
            {
                SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
                using var workspace = new TestWorkspace();
                return Benchmarks.Run(workspace.Root, profile);
            }
            if (args is not ["--scenario", ("campaigns" or "copy" or "restart" or "tray" or "hidden" or "archive" or "load"), var id])
                return 2;
            var root = TestWorkspace.Location(id);
            if (!Directory.Exists(root) || Directory.EnumerateFileSystemEntries(root).Any())
                return 2;
            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
            if (args[1] == "copy")
                return ScenarioWindow.CopyChecks(root);
            if (args[1] == "restart")
                return ScenarioWindow.RestartChecks(root);
            if (args[1] is "tray" or "hidden")
                return ScenarioWindow.TrayChecks(root, args[1] == "hidden");
            App.CreateApplication();
            if (args[1] == "campaigns")
                return ScenarioWindow.CampaignChecks(root);
            return Checks.Run(root, args[1] == "load");
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
