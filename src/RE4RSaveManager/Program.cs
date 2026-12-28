using System.Windows;
using System.Text.Json;
using System.IO;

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
            var application = ApplicationFolder;
            var home = Directory.GetParent(application)?.FullName ?? application;
            var root = Path.Combine(home, "Data");
            Directory.CreateDirectory(root);
            if (args.Length > 0 && args is not ["--init"])
                return 2;
            if (args is ["--init"])
            {
                Bootstrap.Create(root, root);
                return 0;
            }
            using var activate = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ONRE4Archive.Show");
            using var mutex = new Mutex(true, @"Local\ONRE4Archive", out bool first);
            if (!first)
            {
                activate.Set();
                return 0;
            }
            var app = App.CreateApplication();
            if (!File.Exists(Path.Combine(root, "Settings.json")))
            {
                var initial = new Storage(root, Path.Combine(home, "Backups", "Game"),
                    Path.Combine(home, "Backups", "Library"), "", "");
                var setup = new StorageWindow(initial, application, true);
                if (setup.ShowDialog() != true)
                    return 0;
                var chosen = setup.Result!;
                Directory.CreateDirectory(chosen.Database);
                if (!File.Exists(Path.Combine(chosen.Database, "Library.sqlite")))
                {
                    BackupService.RequireNewDatabase(chosen.Database);
                    Bootstrap.Create(root, chosen.Database);
                }
                new Settings(chosen).Save(root);
            }
            var settings = Settings.Load(root);
            var storage = settings.Storage;
            using var lib = new ArchiveStore(root, new Paths(storage.Saves, storage.Framework), settings);
            try
            {
                lib.Restores.RecoverRestore();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Restore recovery"); }
            lib.Scan(true);
            var window = new MainWindow(lib);
            app.MainWindow = window;
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.SessionEnding += (_, _) => window.exiting = true;
            window.StartDesktop(activate);
            window.StartUpdates(new UpdateService(new ReleaseFeed()));
            var result = app.Run();
            lib.Dispose();
            mutex.Dispose();
            activate.Dispose();
            window.AfterExit?.Invoke();
            return result;
        }
        catch (Exception e)
        {
            if (args.Length > 0)
                Console.Error.WriteLine(e.Message);
            else
                MessageBox.Show(e.Message, "RE4R Save Manager");
            return 1;
        }
    }
}
