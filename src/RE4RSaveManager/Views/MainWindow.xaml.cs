using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace RE4RSaveManager;

public partial class MainWindow : Window
{
    internal readonly ArchiveStore lib;
    readonly ThumbnailService thumbnails;
    internal List<SaveCardViewModel> all = new();
    internal SaveMonitor? monitor;
    readonly ObserverSession observer;
    ObserverStatus? displayedObserver;

    void ShowObserver()
    {
        var current = observer.Status;
        if (current == displayedObserver)
            return;
        displayedObserver = current;
        ObserverLabel.Text = current.State switch
        {
            ObserverState.Absent => "REFramework folders detected. Integration is disabled.",
            ObserverState.Installed => "Integration installed. Waiting for RE4R.",
            _ => current.Message
        };
        FrameworkActions.Visibility = current.State == ObserverState.MissingFramework ? Visibility.Visible : Visibility.Collapsed;
        Troubleshoot.Visibility = current.State is ObserverState.Error or ObserverState.Incompatible or ObserverState.Modified
            ? Visibility.Visible : Visibility.Collapsed;
        ObserverLabel.ToolTip = $"Bundled observer {ObserverProtocol.Version} • Protocol {ObserverProtocol.Revision}";
        Install.Visibility = current.State == ObserverState.Absent ? Visibility.Visible : Visibility.Collapsed;
    }

    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    internal Entry? Selected => selected?.Save;
    internal MainWindow(ArchiveStore store)
    {
        lib = store;
        options = new(store.Preferences, WindowsStartup.Change);
        observer = new(store.Observer, store.paths.Framework);
        thumbnails = new(store);
        InitializeComponent();
        DataContext = browser = new BrowserViewModel(
            (prior, edit) => lib.Annotate(edit.Id, edit.Label, edit.Tags, edit.Notes, prior, edit.CustomName, edit.OriginName),
            () => Do(() => { }));
        SetupBrowser();
        SetupBin();
        StorageButton.Click += (_, _) => ChangeStorage();
        LocateFramework.Click += (_, _) => ChangeStorage(StorageMode.Troubleshoot);
        Troubleshoot.Click += (_, _) => ChangeStorage(StorageMode.Troubleshoot);
        CheckFramework.Click += (_, _) =>
        {
            if (!GameDiscovery.HasFramework(lib.paths.Framework))
                ChangeStorage(StorageMode.Rescan);
            else
                ObserverLabel.Text = "REFramework folders detected. Checking integration…";
        };
        Star.Checked += FavoriteChanged;
        Star.Unchecked += FavoriteChanged;
        void FavoriteChanged(object sender, RoutedEventArgs args)
        {
            bool value = Star.IsChecked == true;
            if (Selected is not Entry entry || entry.Star == value)
                return;
            Do(() => lib.SetFavorite(entry.Id, value));
            Star.IsChecked = Selected?.Star == true;
        }
        Backup.Click += async (_, _) => await RunCopy(null);
        Export.Click += async (_, _) =>
        {
            try
            {
                var dialog = new SaveFileDialog
                {
                    InitialDirectory = Directory.CreateDirectory(lib.Preferences.Current.Storage.LibraryBackups).FullName,
                    FileName = $"RE4RSaveManager-{DateTime.Now:yyyyMMdd-HHmmss}.sqlite",
                    Filter = "SQLite database|*.sqlite",
                    Title = "Export Database",
                    OverwritePrompt = false
                };
                if (dialog.ShowDialog(this) == true)
                    await RunCopy(dialog.FileName);
            }
            catch (Exception error) { Diagnostics.Current?.Record(Operation.Backup, error); MessageBox.Show(this, error.Message, "Export Database"); }
        };
        Install.Click += async (_, _) => await RunDialogAction(async () =>
        {
            SettingsPopup.IsOpen = false;
            if (await Prompt("Enable integration", "Add RE4RSaveManager.lua to REFramework autorun? It captures menu metadata, reads missing campaign IDs at the title screen and corrects matching restored rows during drawing. Close RE4R first.", "Enable"))
            {
                if (!GameDiscovery.HasFramework(lib.paths.Framework))
                    throw new IOException("REFramework folders not found. Check Storage locations.");
                lib.Observer.Install();
                Install.Visibility = Visibility.Collapsed;
                ObserverLabel.Text = "Observer installed";
            }
        });
        Restore.Click += async (_, _) => await RunDialogAction(async () =>
        {
            if (Selected is not Entry e)
                return;
            if (inBin)
            {
                lib.RecycleBin.Recover(e);
                return;
            }
            var plan = lib.Restores.Prepare(e);
            if (plan.CurrentHash == e.Sha)
            {
                lib.Capture.Scan(true);
                await Prompt("Restore", "This save is already in " + e.SlotName + ".");
                return;
            }
            string warning = observer.Status.State != ObserverState.Installed || !File.Exists(lib.Observer.ScriptPath) || e.Detail == "" || e.Fields == "" ? "\nMenu correction unavailable. The game may show the previous save's details." : "";
            if (await Prompt("Restore original slot", $"Replace {e.SlotName} with {e.Title} from {e.Date}?\n\n{plan.Message}\n\nKeep RE4R closed and wait for any Steam sync to finish before restoring.{warning}", "Restore"))
            {
                lib.Restores.Restore(plan);
                await Prompt("Restore complete", "Verified " + e.SlotName + ". Use Load Game to select it.");
            }
        });
        timer.Tick += (_, _) =>
        {
            try
            {
                ShowObserver();
                if (!IsVisible || WindowState == WindowState.Minimized)
                {
                    UpdateTray(monitor?.Status ?? "");
                    return;
                }
                if (monitor?.Update() == true)
                    RefreshList();
                else
                    ShowStatus();
            }
            catch (Exception ex) { Diagnostics.Current?.Record(Operation.Display, ex); Status.Text = "Display error • " + ex.Message; }
        };
        RefreshList();
        Closed += (_, _) => StopDesktop();
    }
    internal void Do(Action a)
    {
        try
        {
            Commit();
            a();
            RefreshList();
        }
        catch (Exception e) { MessageBox.Show(e.Message, "Archive"); }
    }
}
