using System.IO;
using System.Windows;
using Xunit;

namespace RE4RSaveManager.Tests;

static partial class ScenarioWindow
{
    internal static int CopyChecks(string root)
    {
        var paths = new Paths(Directory.CreateDirectory(Path.Combine(root, "win64_save")).FullName,
            Directory.CreateDirectory(Path.Combine(root, "framework")).FullName);
        Directory.CreateDirectory(Path.Combine(paths.Framework, "data"));
        Bootstrap.Create(root, SyntheticArchive.Seed);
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
                var system = Path.Combine(paths.Saves, "data00-1.bin");
                SaveFiles.Write(system, payload);
                var backup = await w.CopyAsync(null);
                Assert.Equal(payload, File.ReadAllBytes(Path.Combine(backup, Path.GetFileName(store.Name(row.Slot)))));
                // Exercise the real dialog without writing to the user's Windows Recycle Bin.
                var bin = Directory.CreateDirectory(Path.Combine(root, "fake-bin"));
                void Recycle(string path, bool directory)
                {
                    var target = Path.Combine(bin.FullName, Path.GetFileName(path));
                    if (directory)
                        Directory.Move(path, target);
                    else
                        File.Move(path, target);
                }
                var dialog = new GameBackupsWindow(w, Recycle) { ShowActivated = false, Opacity = 0, ShowInTaskbar = false };
                dialog.Show();
                for (int i = 0; i < 100 && !dialog.Create.IsEnabled; i++)
                    await Task.Delay(30);
                Assert.Single(dialog.Backups.Items);
                Assert.False(dialog.DeleteBackup.IsEnabled || dialog.Restore.IsEnabled);
                dialog.Backups.SelectedIndex = 0;
                Assert.True(dialog.Restore.IsEnabled);
                var changed = (byte[])payload.Clone();
                changed[77]++;
                SaveFiles.Write(system, changed);
                async Task Confirm(System.Windows.Controls.Button button, string expected, bool approve)
                {
                    Assert.True(button.IsEnabled);
                    button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    for (int i = 0; i < 150 && dialog.OwnedWindows.Count == 0; i++)
                        await Task.Delay(30);
                    var prompt = Assert.Single(dialog.OwnedWindows.OfType<Wpf.Ui.Controls.MessageBox>());
                    Assert.False(prompt.IsPrimaryButtonEnabled);
                    Assert.Contains(expected, Assert.IsType<System.Windows.Controls.TextBlock>(prompt.Content).Text);
                    prompt.TemplateButtonCommand.Execute(approve ? Wpf.Ui.Controls.MessageBoxButton.Secondary : Wpf.Ui.Controls.MessageBoxButton.Close);
                    for (int i = 0; i < 250 && !dialog.Create.IsEnabled; i++)
                        await Task.Delay(30);
                    Assert.True(dialog.Create.IsEnabled, dialog.Status.Text);
                }
                foreach (var approve in new[] { false, true })
                {
                    await Confirm(dialog.Restore, "Steam Cloud", approve);
                    if (!approve)
                    {
                        Assert.Equal(changed, File.ReadAllBytes(system));
                        Assert.Single(GameBackups.List(storage));
                    }
                }
                var safety = Assert.Single(dialog.Backups.Items.OfType<GameBackup>(), b => b.Kind == "Before restore");
                dialog.Backups.SelectedItem = safety;
                await Confirm(dialog.DeleteBackup, safety.Folder, false);
                Assert.True(Directory.Exists(safety.Folder));
                Assert.True(File.Exists(safety.Folder + ".sha256"));
                await Confirm(dialog.DeleteBackup, safety.Folder, true);
                Assert.Single(dialog.Backups.Items);
                Assert.False(dialog.DeleteBackup.IsEnabled);
                Assert.False(Directory.Exists(safety.Folder));
                Assert.False(File.Exists(safety.Folder + ".sha256"));
                Assert.True(File.Exists(Path.Combine(bin.FullName, safety.Name + ".sha256")));
                Assert.True(Directory.Exists(backup));
                dialog.Close();
                Assert.Equal(changed, File.ReadAllBytes(Path.Combine(bin.FullName, safety.Name, "data00-1.bin")));
                Assert.Equal(payload, File.ReadAllBytes(system));
                Assert.NotNull(w.monitor);
                Assert.True(w.Backup.IsEnabled);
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
