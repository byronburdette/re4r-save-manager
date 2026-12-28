using System.IO;
using System.Windows;

namespace RE4RSaveManager;

public partial class MainWindow
{
    readonly CancellationTokenSource shutdown = new();
    internal Action? AfterExit
    {
        get; private set;
    }

    internal void StartUpdates(UpdateService updates)
    {
        VersionLabel.Text = "Version " + typeof(App).Assembly.GetName().Version?.ToString(3);
        void Refresh()
        {
            UpdateStatus.Text = updates.Status;
            CheckUpdates.IsEnabled = !updates.Busy;
            RestartUpdate.Visibility = updates.Ready == null ? Visibility.Collapsed : Visibility.Visible;
            RestartUpdate.Content = $"Restart to update  ·  v{updates.Ready}";
            ApplyUpdate.Visibility = RestartUpdate.Visibility;
        }
        updates.Changed += Refresh;
        CheckUpdates.Click += async (_, _) => await updates.CheckAsync(true, shutdown.Token);
        RestartUpdate.Click += Restart;
        ApplyUpdate.Click += Restart;
        void Restart(object sender, RoutedEventArgs e)
        {
            SettingsPopup.IsOpen = false;
            try
            {
                SaveFiles.Closed();
                Commit();
                if (File.Exists(Path.Combine(lib.Root, "restore-pending.json")))
                    throw new IOException("Finish the pending save recovery before updating.");
                AfterExit = updates.Restart;
                exiting = true;
                Close();
                if (!exiting)
                    AfterExit = null;
            }
            catch (Exception error) { AfterExit = null; MessageBox.Show(this, error.Message, "Restart to update"); }
        }
        Closed += (_, _) => { updates.Changed -= Refresh; shutdown.Cancel(); };
        _ = updates.CheckAsync(false, shutdown.Token);
    }
}
