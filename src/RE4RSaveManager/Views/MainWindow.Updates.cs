using System.Windows;

namespace RE4RSaveManager;

public partial class MainWindow
{
    readonly CancellationTokenSource shutdown = new();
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
                RequestRestart(updates.Restart);
            }
            catch (Exception error) { Diagnostics.Current?.Record(Operation.Update, error); MessageBox.Show(this, error.Message, "Restart to update"); }
        }
        shutdown.Token.Register(() => updates.Changed -= Refresh);
        _ = updates.CheckAsync(false, shutdown.Token);
    }
}
