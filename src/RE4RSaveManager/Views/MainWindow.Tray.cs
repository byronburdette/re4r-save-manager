using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using Icon = System.Drawing.Icon;


namespace RE4RSaveManager;

public partial class MainWindow
{
    internal sealed record DesktopPreferences(bool CloseToTray = true, bool StartHidden = false, bool Explained = false);
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "RE4R Save Manager";
    internal DesktopPreferences preferences = new();
    internal readonly TrayService notification = new();
    RegisteredWaitHandle? activation;
    internal bool exiting;

    static string StartupCommand => "\"" + Environment.ProcessPath + "\"";
    static bool AutoStart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return string.Equals(key?.GetValue(RunName) as string, StartupCommand, StringComparison.OrdinalIgnoreCase);
    }
    void ChangeAutoStart()
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (StartWindows.IsChecked == true)
                key.SetValue(RunName, StartupCommand);
            else if (AutoStart())
                key.DeleteValue(RunName, false);
            StartWindows.IsChecked = AutoStart();
        }
        catch (Exception ex)
        {
            StartWindows.IsChecked = StartWindows.IsChecked != true;
            MessageBox.Show(this, ex.Message, "Could not change Windows startup");
        }
    }
    void SaveDesktop(DesktopPreferences next)
    {
        lib.SaveSettings(lib.Settings with
        {
            CloseToTray = next.CloseToTray,
            StartHidden = next.StartHidden,
            Explained = next.Explained
        });
        preferences = next;
    }
    bool applyingOptions;
    void ApplyOptions()
    {
        applyingOptions = true;
        CloseToTray.IsChecked = preferences.CloseToTray;
        StartHidden.IsChecked = preferences.StartHidden;
        applyingOptions = false;
    }
    void ChangeOptions()
    {
        try
        {
            SaveDesktop(preferences with
            {
                CloseToTray = CloseToTray.IsChecked == true,
                StartHidden = StartHidden.IsChecked == true
            });
        }
        catch (Exception ex) { ApplyOptions(); MessageBox.Show(this, ex.Message, "Could not save preferences"); }
    }
    internal void StartDesktop(EventWaitHandle activate)
    {
        preferences = new(lib.Settings.CloseToTray, lib.Settings.StartHidden, lib.Settings.Explained);
        ApplyOptions();
        foreach (var toggle in new[] { CloseToTray, StartHidden })
        {
            toggle.Checked += Changed;
            toggle.Unchecked += Changed;
        }
        void Changed(object sender, RoutedEventArgs args)
        {
            if (!applyingOptions)
                ChangeOptions();
        }
        try
        {
            StartWindows.IsChecked = AutoStart();
        }
        catch (UnauthorizedAccessException) { StartWindows.IsEnabled = false; }
        StartWindows.Checked += StartupChanged;
        StartWindows.Unchecked += StartupChanged;
        void StartupChanged(object sender, RoutedEventArgs args)
        {
            if (applyingOptions)
                return;
            applyingOptions = true;
            try
            {
                ChangeAutoStart();
            }
            finally { applyingOptions = false; }
        }
        try
        {
            notification.Show(() => DispatchTray(() => OpenArchive()),
             () => DispatchTray(() => OpenArchive(true)),
             () => DispatchTray(() => { exiting = true; Close(); }));
        }
        catch (Exception ex)
        {
            DisposeTray();
            CloseToTray.IsEnabled = StartHidden.IsEnabled = false;
            MessageBox.Show("The tray icon is unavailable. Closing the window will exit.\n" + ex.Message, "RE4R Save Manager");
        }
        activation = ThreadPool.RegisterWaitForSingleObject(activate, (_, _) => DispatchTray(() => OpenArchive()), null, Timeout.Infinite, false);
        observer.Start();
        StartCapture();
        IsVisibleChanged += (_, _) => AdjustTimer();
        StateChanged += (_, _) => AdjustTimer();
        if (!preferences.StartHidden || notification.tray == null)
            Show();
    }
    internal void StartCapture()
    {
        monitor ??= new SaveMonitor(lib);
        AdjustTimer();
        timer.Start();
    }
    void AdjustTimer() => timer.Interval = TimeSpan.FromMilliseconds(IsVisible && WindowState != WindowState.Minimized ? 100 : 1000);
    void DispatchTray(Action action)
    {
        if (!Dispatcher.HasShutdownStarted)
            Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
            {
                if (!exiting && !Dispatcher.HasShutdownStarted)
                    action();
            }));
    }
    void OpenArchive(bool settings = false)
    {
        if (!IsVisible)
            Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
        if (monitor?.Update() == true)
            RefreshList();
        if (settings)
        {
            if (inBin)
                Do(SwitchBin);
            UpdateLayout();
            SettingsPopup.IsOpen = true;
        }
    }
    void OnArchiveClosing(object? sender, CancelEventArgs e)
    {
        try
        {
            Commit();
        }
        catch (Exception problem)
        {
            e.Cancel = true;
            exiting = false;
            OpenArchive();
            MessageBox.Show(this, problem.Message, "Could not save notes");
            return;
        }
        if (exiting || notification.tray == null || !preferences.CloseToTray)
        {
            exiting = true;
            return;
        }
        e.Cancel = true;
        SettingsPopup.IsOpen = false;
        Hide();
        if (preferences.Explained)
            return;
        try
        {
            notification.tray.ShowBalloonTip(4500, "RE4R Save Manager", "Save capture continues in the system tray. Right-click the icon and choose Exit to stop.", Forms.ToolTipIcon.Info);
            SaveDesktop(preferences with
            {
                Explained = true
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            UpdateTray(ex.Message);
        }
    }
    internal void UpdateTray(string issue)
    {
        var state = observer.Status;
        var problem = state.State is ObserverState.Error or ObserverState.Incompatible or ObserverState.Modified;
        notification.UpdateTray(issue, problem ? state.Message : "");
    }
    void DisposeTray()
    {
        activation?.Unregister(null);
        notification.Dispose();
    }
}
