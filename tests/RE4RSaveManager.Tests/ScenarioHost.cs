using System.Windows;


namespace RE4RSaveManager.Tests;

static class ScenarioHost
{
    [STAThread]
    static int Main(string[] args)
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        var root = AppContext.BaseDirectory;
        if (args is ["tray"] or ["hidden"])
            return ScenarioWindow.TrayChecks(root, args[0] == "hidden");
        if (args is not (["archive"] or ["load"] or ["fixture"]))
            return 2;
        App.CreateApplication();
        return Checks.Run(root, args[0] != "fixture", args[0] == "load");
    }
}
