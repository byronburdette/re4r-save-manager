using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace RE4RSaveManager.Tests;

static partial class ScenarioWindow
{
    static async Task CheckDialogs(this MainWindow w)
    {
        // Exercise real modal buttons against only the synthetic archive.
        var sample = w.lib.List().First(e => e.Slot == 13);
        SaveFiles.Write(w.lib.Name(13), File.ReadAllBytes(w.lib.Name(18)));
        w.lib.Capture.Scan(true);
        w.lib.RecycleBin.Recycle(sample);
        w.Do(w.SwitchBin);
        foreach (bool approve in new[] { false, true })
        {
            Exception? problem = null;
            var inspect = w.Dispatcher.InvokeAsync(() =>
            {
                var dialog = w.OwnedWindows.OfType<Wpf.Ui.Controls.MessageBox>().Single();
                try
                {
                    var focus = System.Windows.Input.Keyboard.FocusedElement as System.Windows.Controls.Button;
                    if (focus?.IsCancel != true || dialog.IsPrimaryButtonEnabled)
                        throw new Exception($"Unsafe initial focus {focus?.Content} or default action");
                    var button = approve ? Wpf.Ui.Controls.MessageBoxButton.Secondary : Wpf.Ui.Controls.MessageBoxButton.Close;
                    dialog.TemplateButtonCommand.Execute(button);
                }
                catch (Exception ex) { problem = ex; ((Window)dialog).Close(); }
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            await w.ConfirmRemoval([sample], false);
            await inspect;
            if (problem != null)
                throw problem;
            if (w.lib.RecycleBin.BinCount() != (approve ? 0 : 1))
                throw new Exception("Incorrect deletion result");
        }
    }
    sealed class StagedFeed : IUpdateFeed
    {
        public string? ReadyVersion => "2.0.0";
        public Task DownloadAsync(IProgress<int> progress, CancellationToken token) => throw new Exception("Already staged");
        public void Restart() => throw new Exception("Unexpected restart");
    }
    internal static int TrayChecks(string root, bool hiddenOnly)
    {
        var paths = new Paths(Path.Combine(root, "saves"), Path.Combine(root, "framework"));
        foreach (var p in new[] { paths.Saves, Path.Combine(paths.Framework, "autorun"), Path.Combine(paths.Framework, "data") })
            Directory.CreateDirectory(p);
        Bootstrap.Create(root, SyntheticArchive.Seed);
        var settings = Settings.Defaults(root, paths) with
        {
            StartHidden = true,
            Explained = true
        };
        settings.Save(root);
        using var store = new ArchiveStore(root, paths, Settings.Load(root));
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset);
        var ui = App.CreateApplication();
        ui.ShutdownMode = ShutdownMode.OnMainWindowClose;
        var w = new MainWindow(store);
        ui.MainWindow = w;
        var appFolder = Path.Combine(root, "App");
        var storage = new StorageWindow(settings.Storage, appFolder);
        Require(!storage.Accept.IsEnabled, "unchanged storage");
        var fields = storage.Folders.Children.OfType<DockPanel>()
            .Select(row => row.Children.OfType<TextBox>().Single()).ToArray();
        Require(fields.Length == 4, "storage folders");
        Require(storage.DatabasePath.IsReadOnly, "database uses file pickers");
        storage.SelectDatabase(Path.Combine(root, "export.sqlite"), true);
        Require(storage.OpenExisting && storage.Accept.IsEnabled, "open selected database");
        storage.SelectDatabase(Path.Combine(root, "moved.sqlite"), false);
        Require(!storage.OpenExisting && storage.Accept.IsEnabled, "move current database");
        storage.SelectDatabase(settings.Storage.DatabaseFile, true);
        Require(!storage.Accept.IsEnabled, "select current database again");
        foreach (var field in fields)
        {
            var original = field.Text;
            field.Text = Path.Combine(original, "Moved");
            Require(storage.Accept.IsEnabled, "changed folder");
            field.Text = " " + original.ToUpperInvariant() + Path.DirectorySeparatorChar + " ";
            Require(!storage.Accept.IsEnabled, "equivalent folder");
            field.Text = original;
            Require(!storage.Accept.IsEnabled, "reverted folder");
        }
        storage.Close();
        var setup = new StorageWindow(settings.Storage, appFolder, StorageMode.FirstRun);
        Require(setup.Accept.IsEnabled, "first-run Continue");
        Require(setup.Guide.Visibility == Visibility.Visible && !setup.InstallRequested, "setup requires opt-in");
        setup.EnableIntegration.IsChecked = true;
        Require(setup.InstallRequested, "offer integration after detection");
        setup.Close();
        File.WriteAllBytes(Path.Combine(paths.Saves, "data00-1.bin"), []);
        var blank = Settings.Defaults(root, new Paths("", "")).Storage;
        var missing = new StorageWindow(blank, appFolder, StorageMode.FirstRun, discover: () => paths);
        missing.ShowInTaskbar = false;
        missing.ShowActivated = false;
        missing.Opacity = 0;
        missing.Show();
        missing.UpdateLayout();
        Require(missing.Download.IsVisible && missing.Accept.IsVisible && missing.Accept.ActualHeight > 0, "setup controls rendered");
        Require(missing.Help.IsExpanded && missing.SaveHelp.Visibility == Visibility.Visible, "manual setup directions");
        Require(missing.EnableIntegration.Visibility == Visibility.Collapsed, "no script before detection");
        missing.Rescan.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(!missing.Help.IsExpanded && missing.SaveHelp.Visibility == Visibility.Collapsed, "check again finds folders");
        Require(missing.EnableIntegration.Visibility == Visibility.Visible && !missing.InstallRequested, "installation remains optional");
        missing.Close();
        var relocated = settings.Storage with
        {
            Framework = Path.Combine(root, "missing")
        };
        var repair = new StorageWindow(relocated, appFolder, StorageMode.Rescan, discover: () => paths);
        Require(repair.Accept.IsEnabled && repair.Result == null && !repair.InstallRequested, "repair waits for confirmation");
        repair.Close();
        w.StartUpdates(new UpdateService(new StagedFeed()));
        w.StartDesktop(signal);
        static void Require(bool ok, string stage)
        {
            if (!ok)
                throw new Exception(stage);
        }
        Exception? failure = null;
        byte[] bytes = new byte[4796];
        "DSSS"u8.CopyTo(bytes);
        bytes[^1] = 42;
        Task? writer = null;
        ui.Startup += async (_, _) =>
        {
            try
            {
                Require(!w.IsVisible && w.notification.tray?.Visible == true && w.monitor != null, "hidden startup");
                w.UpdateTray(new string('x', 160));
                Require(w.notification.tray!.Icon == w.notification.warningIcon, "warning");
                w.UpdateTray("");
                if (!hiddenOnly)
                {
                    var exported = Path.Combine(root, "RE4RSaveManager-20260101-123456.sqlite");
                    store.Backups.Export(exported);
                    var firstRun = new StorageWindow(settings.Storage, appFolder, StorageMode.FirstRun) { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
                    firstRun.SelectDatabase(exported, true);
                    firstRun.ContentRendered += (_, _) =>
                    {
                        firstRun.Accept.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        if (firstRun.IsVisible)
                            firstRun.Close();
                    };
                    Require(firstRun.ShowDialog() == true && firstRun.Result?.DatabaseFile == exported, "use timestamped export during setup");
                    signal.Set();
                    for (int i = 0; i < 50 && !w.IsVisible; i++)
                        await Task.Delay(50);
                    Require(w.IsVisible, "activation");
                    w.WindowState = WindowState.Minimized;
                    Require(w.IsVisible, "minimize to taskbar");
                    w.Close();
                    Require(!w.IsVisible && w.notification.tray.Visible, "close to tray");
                    SaveFiles.Write(store.Name(18), bytes);
                    for (int i = 0; i < 60 && !store.List().Any(x => x.Slot == 18); i++)
                        await Task.Delay(50);
                    Require(store.List().Any(x => x.Slot == 18 && x.Sha == SaveFiles.Hash(bytes)), "hidden capture");
                    w.notification.trayMenu!.Items[4].PerformClick();
                    // The tray command posts to the dispatcher. Wait for the actual popup layout.
                    for (int i = 0; i < 60 && (!w.SettingsPopup.IsOpen || !w.StorageButton.IsVisible); i++)
                        await Task.Delay(50);
                    await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    Require(w.IsVisible && w.WindowState != WindowState.Minimized && w.SettingsPopup.IsOpen,
                        $"tray settings (visible={w.IsVisible}, state={w.WindowState}, open={w.SettingsPopup.IsOpen})");
                    Require(w.RestartUpdate.IsVisible && w.ApplyUpdate.IsVisible && w.StorageButton.IsVisible, "settings actions");
                    var popup = (FrameworkElement)System.Windows.Media.VisualTreeHelper.GetParent(System.Windows.Media.VisualTreeHelper.GetParent(w.SettingsContent));
                    var image = new System.Windows.Media.Imaging.RenderTargetBitmap((int)popup.ActualWidth, (int)popup.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    image.Render(popup);
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                    using (var output = File.Create(Path.Combine(root, "Settings.png")))
                        png.Save(output);
                    var toggle = w.StartHidden;
                    var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(toggle)!;
                    var control = (System.Windows.Automation.Provider.IToggleProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle)!;
                    Require(toggle.IsChecked == true, "checked state");
                    control.Toggle();
                    Require(toggle.IsChecked == false && !w.preferences.StartHidden, "unchecked state");
                    control.Toggle();
                    Require(toggle.IsChecked == true && w.preferences.StartHidden, "rechecked state");
                    w.SettingsPopup.IsOpen = false;
                    await w.CheckDialogs();
                    w.Close();
                }
                var stream = new FileStream(store.Name(19), FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                stream.Write(bytes, 0, 1500);
                stream.Flush();
                writer = Task.Run(() =>
                {
                    using (stream)
                    {
                        Thread.Sleep(1150);
                        stream.Write(bytes, 1500, bytes.Length - 1500);
                        stream.Flush(true);
                    }
                });
                w.notification.trayMenu!.Items[6].PerformClick();
                await Task.Delay(10000);
                throw new Exception("exit timeout");
            }
            catch (Exception ex) { failure = ex; w.exiting = true; ui.Shutdown(1); }
        };
        ui.Run();
        if (failure != null)
            throw failure;
        Require(w.notification.tray == null && writer?.IsCompletedSuccessfully == true, "exit before write completed");
        using var reopened = new ArchiveStore(root, paths);
        Require(reopened.List().Single(x => x.Slot == 19).Sha == SaveFiles.Hash(bytes), "final bytes");
        return 0;
    }
}
