using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Ui = Wpf.Ui.Controls;

namespace RE4RSaveManager;

internal enum StorageMode
{
    Edit, FirstRun, Troubleshoot, Rescan
}

public partial class StorageWindow : Window
{
    internal Storage? Result
    {
        get; private set;
    }

    internal bool InstallRequested => EnableIntegration.Visibility == Visibility.Visible && EnableIntegration.IsChecked == true;

    internal StorageWindow(Storage current, string application, StorageMode mode = StorageMode.Edit, Func<Paths>? discover = null)
    {
        InitializeComponent();
        MaxHeight = Math.Min(MaxHeight, SystemParameters.WorkArea.Height - 40);
        bool setup = mode == StorageMode.FirstRun;
        bool guided = mode != StorageMode.Edit;
        Guide.Visibility = guided ? Visibility.Visible : Visibility.Collapsed;
        if (guided)
            Heading.Text = Title = setup ? "Connect Resident Evil 4" : "REFramework setup";
        Summary.Text = setup
            ? "REFramework supplies campaign IDs, menu details and thumbnails. Confirm the folders below. The manager opens or creates Library.sqlite in the database folder."
            : "Changing the database folder copies and verifies the library and keeps the original for recovery. Other paths affect future operations only. Close RE4R before applying changes.";
        if (setup)
        {
            Accept.Content = "Continue";
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        var framework = Folder("REFramework  ·  choose the game or reframework folder", current.Framework, framework: true);
        var saves = Folder("RE4R saves  ·  win64_save", current.Saves);
        var database = Folder("Library database", current.Database);
        var game = Folder("Game backups", current.GameBackups);
        var library = Folder("Library backups and exports", current.LibraryBackups);

        string FrameworkPath() => GameDiscovery.FrameworkFolder(framework.Text.Trim());

        void ShowDetection()
        {
            var path = FrameworkPath();
            var found = GameDiscovery.HasFramework(path);
            Detection.Text = GameDiscovery.Describe(path);
            SaveHelp.Visibility = GameDiscovery.HasSaves(saves.Text.Trim()) ? Visibility.Collapsed : Visibility.Visible;
            EnableIntegration.Visibility = setup && found && !File.Exists(Path.Combine(path, "autorun", "RE4RSaveManager.lua"))
                ? Visibility.Visible : Visibility.Collapsed;
        }

        if (guided)
        {
            ShowDetection();
            Help.IsExpanded = mode == StorageMode.Troubleshoot || !GameDiscovery.HasFramework(current.Framework);
            framework.TextChanged += (_, _) =>
            {
                EnableIntegration.IsChecked = false;
                ShowDetection();
            };
            saves.TextChanged += (_, _) => ShowDetection();
            void CheckAgain()
            {
                var detected = (discover ?? GameDiscovery.Find)();
                if (detected.Framework != "" && !GameDiscovery.HasFramework(FrameworkPath()) &&
                    (string.IsNullOrWhiteSpace(framework.Text) || framework.Text == current.Framework))
                    framework.Text = detected.Framework;
                if (detected.Saves != "" && string.IsNullOrWhiteSpace(saves.Text))
                    saves.Text = detected.Saves;
                Problem.Text = "";
                ShowDetection();
                Help.IsExpanded = !GameDiscovery.HasFramework(FrameworkPath());
            }
            Rescan.Click += (_, _) => CheckAgain();
            if (mode == StorageMode.Rescan)
                CheckAgain();
        }

        Storage Selection() => new(database.Text.Trim(), game.Text.Trim(), library.Text.Trim(), saves.Text.Trim(), FrameworkPath());

        void UpdateButton()
        {
            Problem.Text = "";
            var selected = Selection();
            try
            {
                Accept.IsEnabled = setup || !selected.SameLocations(current);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
            {
                // Incomplete paths can be temporarily invalid while typing.
                Accept.IsEnabled = false;
            }
        }

        foreach (var box in new[] { database, game, library, saves, framework })
            box.TextChanged += (_, _) => UpdateButton();
        UpdateButton();
        Accept.Click += (_, _) =>
        {
            try
            {
                var selected = Selection();
                selected.Validate(application);
                if (!setup && !Storage.Same(selected.Database, current.Database))
                    BackupService.RequireNewDatabase(selected.Database);
                Result = selected;
                DialogResult = true;
            }
            catch (Exception ex) { Problem.Text = ex.Message; }
        };
    }

    Ui.TextBox Folder(string title, string path, bool framework = false)
    {
        Folders.Children.Add(new TextBlock { Text = title, Margin = new Thickness(0, 14, 0, 5) });
        var row = new DockPanel();
        var text = new Ui.TextBox { Text = path, VerticalContentAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(text, title);
        var browse = new Ui.Button { Content = "Browse…", Margin = new Thickness(8, 0, 0, 0) };
        browse.Click += (_, _) =>
        {
            var picker = new OpenFolderDialog { Title = title };
            if (Directory.Exists(text.Text))
                picker.InitialDirectory = text.Text;
            else if (framework && Path.IsPathFullyQualified(text.Text) && Path.GetDirectoryName(text.Text) is string parent && Directory.Exists(parent))
                picker.InitialDirectory = parent;
            if (picker.ShowDialog(this) == true)
                text.Text = framework ? GameDiscovery.FrameworkFolder(picker.FolderName) : picker.FolderName;
        };
        DockPanel.SetDock(browse, Dock.Right);
        row.Children.Add(browse);
        row.Children.Add(text);
        Folders.Children.Add(row);
        return text;
    }
}
