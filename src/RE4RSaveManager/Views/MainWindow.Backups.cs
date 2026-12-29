using System.IO;
using System.Windows;

namespace RE4RSaveManager;

public partial class MainWindow
{
    Task<string>? copy;
    volatile string copyStatus = "";
    bool exitAfterCopy;

    void RequireIdleCopy()
    {
        if (copy != null)
            throw new IOException("Wait for the backup, restore or export to finish.");
    }

    void CopyControls(bool enabled)
    {
        Backup.IsEnabled = Export.IsEnabled = StorageButton.IsEnabled =
            RestartUpdate.IsEnabled = ApplyUpdate.IsEnabled = enabled;
        Restore.IsEnabled = enabled && (inBin || selected is { Live: false, Save.Slot: > 0 });
        ShowStatus();
    }

    internal async Task<string> CopyAsync(string? destination, GameRestore.Plan? restore = null, IProgress<string>? progress = null)
    {
        RequireIdleCopy();
        Commit();
        var storage = lib.Preferences.Current.Storage;
        var operation = new GameRestore(lib.Root, storage);
        void Report(string message)
        {
            copyStatus = message;
            progress?.Report(message);
        }
        var capture = restore == null ? null : monitor;
        if (restore != null)
        {
            operation.RequireIdle();
            monitor = null;
        }
        copyStatus = restore != null ? "Finishing capture…" : destination == null ? "Preparing backup…" : "Preparing export…";
        copy = Task.Run(() =>
        {
            capture?.Dispose();
            return restore == null ? BackupService.Copy(storage, destination, Report) : operation.Restore(restore, Report);
        });
        CopyControls(false);
        try
        {
            return await copy;
        }
        finally
        {
            copy = null;
            copyStatus = "";
            if (!stopped)
            {
                CopyControls(true);
                if (restore != null)
                {
                    if (capture != null && Directory.Exists(storage.Saves))
                        StartCapture();
                    lib.Capture.Scan(true);
                    RefreshList();
                }
            }
        }
    }

    internal bool ExitPending => exitAfterCopy || stopped;

    void FinishDeferredExit()
    {
        if (exitAfterCopy && !stopped && copy == null)
        {
            exitAfterCopy = false;
            Close();
        }
    }

    void ShowGameBackups()
    {
        try
        {
            RequireIdleCopy();
            Commit();
            new GameBackupsWindow(this).ShowDialog();
        }
        catch (Exception error) { MessageBox.Show(this, error.Message, "RE4R Backups"); }
        finally { FinishDeferredExit(); }
    }

    internal async Task RunCopy(string destination)
    {
        try
        {
            string result = await CopyAsync(destination);
            if (!ExitPending)
                await Prompt("Export complete", "Verified Save Manager database saved to " + result);
        }
        catch (Exception error)
        {
            Diagnostics.Current?.Record(Operation.Backup, error);
            if (!stopped)
                MessageBox.Show(this, error.Message, "Export Database");
        }
        finally { FinishDeferredExit(); }
    }
}
