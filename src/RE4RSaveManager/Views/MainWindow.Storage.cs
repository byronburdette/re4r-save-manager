using System.Diagnostics;
using System.Windows;

namespace RE4RSaveManager;

public partial class MainWindow
{
    void ChangeStorage(StorageMode mode = StorageMode.Edit)
    {
        SettingsPopup.IsOpen = false;
        var dialog = new StorageWindow(lib.Preferences.Current.Storage, Program.ApplicationFolder, mode) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is not Storage next || next.SameLocations(lib.Preferences.Current.Storage))
            return;
        try
        {
            RequestRestart(() => Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }), next, dialog.OpenExisting);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Storage locations");
        }
    }
}
