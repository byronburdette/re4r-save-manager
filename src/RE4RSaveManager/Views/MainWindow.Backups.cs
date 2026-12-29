using System.Diagnostics;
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
            throw new IOException("Wait for the backup or export to finish.");
    }

    void CopyControls(bool enabled)
    {
        Backup.IsEnabled = Export.IsEnabled = StorageButton.IsEnabled =
            RestartUpdate.IsEnabled = ApplyUpdate.IsEnabled = enabled;
        Restore.IsEnabled = enabled && (inBin || selected is { Live: false, Save.Slot: > 0 });
        ShowStatus();
    }

    internal async Task<string> CopyAsync(string? destination)
    {
        RequireIdleCopy();
        Commit();
        var storage = lib.Preferences.Current.Storage;
        copyStatus = destination == null ? "Preparing backup…" : "Preparing export…";
        copy = Task.Run(() => BackupService.Copy(storage, destination, message => copyStatus = message));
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
                CopyControls(true);
        }
    }

    internal async Task RunCopy(string? destination)
    {
        try
        {
            string result = await CopyAsync(destination);
            if (exitAfterCopy || stopped)
                return;
            if (destination != null)
                await Prompt("Export complete", "Verified Save Manager database saved to " + result);
            else if (await Prompt("Backup complete", "Verified the backup of RE4R saves and system data.\n\n" + result + "\n\nOpen the backup folder?", "Open folder"))
                Process.Start(new ProcessStartInfo(result) { UseShellExecute = true });
        }
        catch (Exception error)
        {
            Diagnostics.Current?.Record(Operation.Backup, error);
            if (!stopped)
                MessageBox.Show(this, error.Message, destination == null ? "Back Up RE4R" : "Export Database");
        }
        finally
        {
            if (exitAfterCopy && !stopped && copy == null)
            {
                exitAfterCopy = false;
                Close();
            }
        }
    }
}
