using System.IO;
using System.Windows;

namespace RE4RSaveManager;

static class Program
{
    internal static string ApplicationFolder => Velopack.Locators.VelopackLocator.Current.RootAppDir
        ?? Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Velopack.VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
            if (args.Length != 0)
                return 2;
            var (result, restart) = RunDesktop();
            // RunDesktop has released the worker, library and single-instance handles.
            if (result == 0)
                restart?.Invoke();
            return result;
        }
        catch (Exception e)
        {
            Diagnostics.Current?.Record(Operation.Startup, e);
            if (args.Length > 0)
                Console.Error.WriteLine(e.Message);
            else
                MessageBox.Show(e.Message, "RE4R Save Manager");
            return 1;
        }
        finally
        {
            Diagnostics.Current?.Dispose();
            Diagnostics.Current = null;
        }
    }

    static (int Result, Action? Restart) RunDesktop()
    {
        using var activate = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\RE4RSaveManager.Show");
        using var instance = new Mutex(false, @"Local\RE4RSaveManager", out bool first);
        if (!first)
        {
            activate.Set();
            return (0, null);
        }

        var app = App.CreateApplication();
        var home = Directory.GetParent(ApplicationFolder)?.FullName ?? ApplicationFolder;
        var root = Path.Combine(home, "Data");
        Directory.CreateDirectory(root);
        Diagnostics.Current = new Diagnostics(root);
        if (PrepareSettings(root, home) is not Settings settings)
            return (0, null);

        using var lib = new ArchiveStore(root, new Paths(settings.Storage.Saves, settings.Storage.Framework), settings);
        try
        {
            lib.Restores.RecoverRestore();
        }
        catch (Exception ex) { Diagnostics.Current?.Record(Operation.Recovery, ex); MessageBox.Show(ex.Message, "Restore recovery"); }
        Bootstrap.EnsureThumbnails(lib.db);
        lib.Capture.Scan(true);

        var window = new MainWindow(lib);
        app.MainWindow = window;
        app.ShutdownMode = ShutdownMode.OnMainWindowClose;
        app.SessionEnding += (_, _) => window.exiting = true;
        try
        {
            window.StartDesktop(activate);
            window.StartUpdates(new UpdateService(new ReleaseFeed()));
            return (app.Run(), window.AfterExit);
        }
        finally { window.StopDesktop(); }
    }

    static Settings? PrepareSettings(string root, string home)
    {
        if (File.Exists(Path.Combine(root, "Settings.json")))
            return Settings.Load(root);

        var setup = new StorageWindow(Settings.Defaults(root, GameDiscovery.Find(), home).Storage, ApplicationFolder, StorageMode.FirstRun);
        if (setup.ShowDialog() != true)
            return null;
        var chosen = setup.Result!;
        Directory.CreateDirectory(chosen.Database);
        if (!File.Exists(Path.Combine(chosen.Database, "Library.sqlite")))
        {
            BackupService.RequireNewDatabase(chosen.Database);
            Bootstrap.Create(chosen.Database);
        }
        var settings = new Settings(chosen);
        settings.Save(root);
        if (setup.InstallRequested)
        {
            try
            {
                new ObserverInstaller(root, chosen.Framework).Install();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message + "\nYou can retry in Settings → Enable integration.", "REFramework");
            }
        }
        return settings;
    }
}
