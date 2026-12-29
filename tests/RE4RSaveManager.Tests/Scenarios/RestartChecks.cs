using System.IO;
using System.Windows;
using Xunit;

namespace RE4RSaveManager.Tests;

static partial class ScenarioWindow
{
    internal static int RestartChecks(string root)
    {
        var paths = new Paths(Directory.CreateDirectory(Path.Combine(root, "game")).FullName,
            Directory.CreateDirectory(Path.Combine(root, "framework")).FullName);
        Directory.CreateDirectory(Path.Combine(paths.Framework, "data"));
        Directory.CreateDirectory(Path.Combine(paths.Framework, "autorun"));
        Bootstrap.Create(root, SyntheticArchive.Seed);
        var app = App.CreateApplication();
        app.ShutdownMode = ShutdownMode.OnMainWindowClose;
        var next = Path.Combine(root, "new");
        int restarts = 0;
        Action? deferred;
        using (var store = new ArchiveStore(root, paths))
        {
            var window = new MainWindow(store) { ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
            app.MainWindow = window;
            var destination = store.Preferences.Current.Storage with
            {
                DatabaseFile = Storage.DefaultFile(next)
            };
            window.StartCapture();
            window.Show();
            var pending = Path.Combine(root, "restore-pending.json");
            File.WriteAllText(pending, "{}");
            void Restart() => restarts++;
            Assert.Throws<IOException>(() => window.RequestRestart(Restart));
            Assert.Throws<IOException>(() => window.RequestRestart(Restart, destination));
            Assert.NotNull(window.monitor);
            Assert.Null(window.AfterExit);
            Assert.False(Directory.Exists(next));
            File.Delete(pending);

            static void Cancel(object? sender, System.ComponentModel.CancelEventArgs e) => e.Cancel = true;
            window.Closing += Cancel;
            window.RequestRestart(Restart, destination);
            window.Closing -= Cancel;
            Assert.False(Directory.Exists(next));
            Assert.NotNull(window.monitor);
            Assert.False(window.exiting);
            Assert.Null(window.AfterExit);

            Directory.CreateDirectory(next);
            var collision = destination.DatabaseFile + "-wal";
            File.WriteAllText(collision, "unrelated");
            Assert.Throws<IOException>(() => window.RequestRestart(Restart, destination));
            Assert.NotNull(window.monitor);
            Assert.Null(window.AfterExit);
            Assert.Equal(Storage.DefaultFile(root), store.Preferences.Current.Storage.DatabaseFile);
            File.Delete(collision);

            // A restarted worker must actually capture a later write, even
            // with the dispatcher blocked. The copied library must include it.
            var bytes = new byte[4796];
            "DSSS"u8.CopyTo(bytes);
            bytes[^1] = 93;
            var hash = SaveFiles.Hash(bytes);
            SaveFiles.Write(store.Name(20), bytes);
            Assert.True(SpinWait.SpinUntil(() => store.List().Any(e => e.Sha == hash), TimeSpan.FromSeconds(5)));

            window.Notes.SetCurrentValue(System.Windows.Controls.TextBox.TextProperty, "Draft at restart");
            long id = window.Selected!.Id;
            app.Startup += (_, _) => window.RequestRestart(Restart, destination);
            Assert.Equal(0, app.Run());
            window.StopDesktop();
            Assert.Null(window.monitor);
            Assert.Equal(0, restarts);
            deferred = window.AfterExit;
            var settings = Settings.Load(root);
            Assert.Equal(destination.DatabaseFile, settings.Storage.DatabaseFile);
            using var copy = new ArchiveStore(root, paths, settings);
            Assert.Equal(bytes, copy.Fetch(20, hash));
            Assert.Equal("Draft at restart", copy.List().Single(e => e.Id == id).Notes);
        }
        Assert.NotNull(deferred);
        deferred();
        Assert.Equal(1, restarts);
        return 0;
    }
}
