using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.VisualBasic.FileIO;

namespace RE4RSaveManager;

public partial class GameBackupsWindow : Window
{
    readonly MainWindow manager;
    readonly Storage storage;
    bool busy;

    internal GameBackupsWindow(MainWindow manager, Action<string, bool>? recycle = null)
    {
        InitializeComponent();
        Owner = this.manager = manager;
        storage = manager.lib.Preferences.Current.Storage;
        Browse.ToolTip = storage.GameBackups;
        Loaded += async (_, _) => await Run(RefreshBackups);
        Reload.Click += async (_, _) => await Run(RefreshBackups);
        Browse.Click += (_, _) =>
        {
            try
            {
                GameBackups.Separate(storage);
                Directory.CreateDirectory(storage.GameBackups);
                Process.Start(new ProcessStartInfo(storage.GameBackups) { UseShellExecute = true });
            }
            catch (Exception ex) { Status.Text = ex.Message; }
        };
        Create.Click += async (_, _) => await Run(() => Copy(null));
        Restore.Click += async (_, _) =>
        {
            if (Backups.SelectedItem is GameBackup backup)
                await Run(() => RestoreSelected(backup));
        };
        DeleteBackup.Click += async (_, _) =>
        {
            if (Backups.SelectedItem is GameBackup backup)
                await Run(() => DeleteSelected(backup, recycle ?? Recycle));
        };
        Backups.SelectionChanged += (_, _) =>
        {
            DeleteBackup.IsEnabled = Restore.IsEnabled = !busy && Backups.SelectedItem != null;
            if (!busy && Backups.SelectedItem is GameBackup item)
                Status.Text = item.Name + (item.Digest == null ? "  •  Legacy backup without an original checksum." : "");
        };
        Closing += (_, e) => e.Cancel = busy;
    }

    async Task Run(Func<Task> action)
    {
        if (busy)
            return;
        busy = true;
        Create.IsEnabled = Browse.IsEnabled = Reload.IsEnabled = DeleteBackup.IsEnabled = Restore.IsEnabled = Backups.IsEnabled = Done.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            Diagnostics.Current?.Record(Operation.Backup, ex);
            Status.Text = ex.Message;
        }
        finally
        {
            busy = false;
            Progress.Visibility = Visibility.Collapsed;
            Create.IsEnabled = Browse.IsEnabled = Reload.IsEnabled = Backups.IsEnabled = Done.IsEnabled = true;
            DeleteBackup.IsEnabled = Restore.IsEnabled = Backups.SelectedItem != null;
            if (manager.ExitPending && IsVisible)
                Close();
        }
    }

    async Task RefreshBackups()
    {
        Status.Text = "Reading backups…";
        var items = await Task.Run(() => GameBackups.List(storage));
        Backups.ItemsSource = items;
        Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Status.Text = "Close RE4R and let Steam finish syncing before creating or restoring a backup.";
    }

    static void Recycle(string path, bool directory)
    {
        if (directory)
            FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
        else
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
    }

    async Task DeleteSelected(GameBackup chosen, Action<string, bool> recycle)
    {
        Status.Text = "Checking selected backup…";
        var fingerprint = await Task.Run(() => GameBackups.CheckDeletion(storage, chosen));
        var message = $"{chosen.Date}  •  {chosen.Kind}  •  {chosen.Size}\n{chosen.Folder}\n\n" +
            "This removes the entire backup folder and its matching checksum, if present. Windows uses its Recycle Bin where available. Otherwise deletion may be permanent.\n\n" +
            "Your active RE4R saves and Save Manager database will stay unchanged.";
        if (manager.ExitPending || !await manager.Prompt("Delete this RE4R backup?", message, "Delete Backup", this))
        {
            Status.Text = "Deletion cancelled.";
            return;
        }
        try
        {
            if (await Task.Run(() => GameBackups.CheckDeletion(storage, chosen)) != fingerprint)
                throw new IOException("The backup changed during confirmation. Review it again.");
            if (manager.ExitPending)
                return;
            recycle(chosen.Folder, true);
            if (chosen.Digest != null)
            {
                var checksum = chosen.Folder + ".sha256";
                if (File.ReadAllText(checksum) != chosen.Digest)
                    throw new IOException("The backup was removed, but the checksum changed and was kept.");
                recycle(checksum, false);
            }
        }
        finally { await RefreshBackups(); }
        Status.Text = "Deleted " + chosen.Name + ".";
    }

    async Task RestoreSelected(GameBackup chosen)
    {
        Status.Text = "Checking backup and current game files…";
        var operation = new GameRestore(manager.lib.Root, storage);
        var plan = await Task.Run(() => operation.Prepare(chosen));
        if (manager.ExitPending)
            return;
        var warning = chosen.Digest == null ? "This older backup has no original checksum.\n\n" : "";
        var message = $"Restore {chosen.Date} ({chosen.Name})?\n\n" +
            "This replaces all current RE4R saves, including the autosave, system data and global unlocks. Slots absent from this backup will be removed. Your current game files will be backed up first.\n\n" +
            warning + "Keep RE4R closed. Steam Cloud may overwrite restored files or report a conflict. Let sync finish first and review any conflict before choosing a version.";
        if (await manager.Prompt("Restore all RE4R saves?", message, "Restore Backup", this) && !manager.ExitPending)
            await Copy(plan);
        else
            Status.Text = "Restore cancelled. No game files changed.";
    }

    async Task Copy(GameRestore.Plan? plan)
    {
        var progress = new Progress<string>(message => Status.Text = message);
        var folder = await manager.CopyAsync(null, plan, progress);
        if (manager.ExitPending)
            return;
        await RefreshBackups();
        Status.Text = plan == null ? "Backup verified and saved to " + Path.GetFileName(folder)
            : "Restored and verified all game files. Your previous saves are in " + Path.GetFileName(folder) + ".";
    }
}
