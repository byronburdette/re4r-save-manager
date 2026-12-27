using System.Windows;
using System.Text.Json;
using System.IO;

namespace RE4RSaveManager;

static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
            var root = AppContext.BaseDirectory;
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
            using var lib = new ArchiveStore(root, JsonSerializer.Deserialize<Paths>(File.ReadAllText(Path.Combine(root, "Paths.json")))!);
            try
            {
                lib.Restores.RecoverRestore();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Restore recovery"); }
            lib.Scan(true);
            var app = App.CreateApplication();
            var window = new MainWindow(lib);
            app.MainWindow = window;
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.SessionEnding += (_, _) => window.exiting = true;
            window.StartDesktop(activate);
            return app.Run();
        }
        catch (Exception e)
        {
            if (args.Length > 0)
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "test.log"), e.ToString());
            else
                MessageBox.Show(e.Message, "RE4R Save Manager");
            return 1;
        }
    }
}
