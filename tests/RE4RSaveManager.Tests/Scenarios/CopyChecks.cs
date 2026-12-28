using System.IO;
using System.Windows;
using Xunit;

namespace RE4RSaveManager.Tests;

static partial class ScenarioWindow
{
    internal static int CopyChecks(string root)
    {
        var paths = new Paths(Directory.CreateDirectory(Path.Combine(root, "game")).FullName,
            Directory.CreateDirectory(Path.Combine(root, "framework")).FullName);
        Directory.CreateDirectory(Path.Combine(paths.Framework, "data"));
        Bootstrap.Create(root, root, SyntheticArchive.Seed);
        var app = App.CreateApplication();
        app.ShutdownMode = ShutdownMode.OnMainWindowClose;
        using var store = new ArchiveStore(root, paths);
        var w = new MainWindow(store) { ShowActivated = false, ShowInTaskbar = false, Opacity = 0 };
        var export = Path.Combine(root, "snapshot.sqlite");
        var final = Path.Combine(root, "exit.sqlite");
        var storage = store.Preferences.Current.Storage;
        var row = store.List().First();
        var payload = store.Fetch(row.Slot, row.Sha);
        payload[20]++;
        var hash = SaveFiles.Hash(payload);
        w.StartCapture();
        Exception? failure = null;
        Task? job = null;
        w.ContentRendered += async (_, _) =>
        {
            try
            {
                var original = w.all.Single(c => c.Save.Id == row.Id);
                w.RefreshList();
                Assert.Same(original, w.all.Single(c => c.Save.Id == row.Id));
                store.Exec("UPDATE saves SET fields='{' WHERE id=$0", row.Id);
                w.RefreshList();
                Assert.Null(w.all.Single(c => c.Save.Id == row.Id).Save.Menu);
                store.Exec("UPDATE saves SET fields=$0 WHERE id=$1", row.Fields, row.Id);

                // Hold verification open while the actual monitor commits another version.
                using var verifying = new ManualResetEventSlim();
                using var resume = new ManualResetEventSlim();
                var worker = Task.Run(() => BackupService.Copy(storage, export, message =>
                {
                    if (!message.StartsWith("Checking"))
                        return;
                    verifying.Set();
                    Assert.True(resume.Wait(TimeSpan.FromSeconds(10)));
                }));
                try
                {
                    Assert.True(await Task.Run(() => verifying.Wait(TimeSpan.FromSeconds(5))));
                    SaveFiles.Write(store.Name(row.Slot), payload);
                    Assert.True(SpinWait.SpinUntil(() => store.List().Any(e => e.Sha == hash), TimeSpan.FromSeconds(5)));
                }
                finally
                {
                    resume.Set();
                    await worker;
                }
                Assert.Equal(2, Count(export));
                await Assert.ThrowsAsync<IOException>(() => w.CopyAsync(export));
                Assert.True(w.Export.IsEnabled);
                Assert.Equal(2, Count(export));
                var backup = await w.CopyAsync(null);
                Assert.Equal(payload, File.ReadAllBytes(Path.Combine(backup, Path.GetFileName(store.Name(row.Slot)))));
                job = w.RunCopy(final);
                Assert.False(w.Backup.IsEnabled || w.Export.IsEnabled || w.Restore.IsEnabled);
                Assert.Throws<IOException>(() => w.RequestRestart(() => { }));
                await Assert.ThrowsAsync<IOException>(() => w.CopyAsync(null));
                w.Close();
                Assert.True(w.IsVisible);
                Assert.Contains("Exiting", w.Status.Text);
                // Closing the main window ends dispatch. Inspect the task after Run returns.
            }
            catch (Exception error)
            {
                failure = error;
                app.Shutdown(1);
            }
        };
        app.Run(w);
        if (failure != null)
            throw failure;
        Assert.True(job?.IsCompletedSuccessfully);
        Assert.Equal(3, Count(final));
        Assert.Empty(Directory.EnumerateFiles(root, "*.tmp", SearchOption.AllDirectories));
        return 0;

        static long Count(string path)
        {
            using var db = DatabaseMigrator.Open(path);
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT count(*) FROM saves";
            return (long)cmd.ExecuteScalar()!;
        }
    }
}
