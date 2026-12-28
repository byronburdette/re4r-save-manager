using System.Diagnostics;
using System.Windows;

namespace RE4RSaveManager;

public partial class MainWindow
{
    void ChangeStorage()
    {
        SettingsPopup.IsOpen = false;
        var dialog = new StorageWindow(lib.Settings.Storage, Program.ApplicationFolder) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is not Storage next || next == lib.Settings.Storage)
            return;
        try
        {
            SaveFiles.Closed();
            Commit();
            SaveBrowserSettings();
            monitor?.Dispose();
            monitor = null;
            SaveFiles.Closed();
            lib.Backups.SwitchStorage(next);
            AfterExit = () => Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false });
            exiting = true;
            Close();
        }
        catch (Exception ex)
        {
            if (monitor == null)
                StartCapture();
            MessageBox.Show(this, ex.Message, "Storage locations");
        }
    }
}
