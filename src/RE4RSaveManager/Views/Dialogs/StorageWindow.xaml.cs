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

    internal bool OpenExisting
    {
        get; private set;
    }
    readonly Action refreshSelection;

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
            ? "REFramework supplies campaign IDs, menu details and thumbnails. Review the folders below, then create a database or open one you already have."
            : "Close RE4R before applying changes. Changing a backup folder affects future backups only.";
        if (setup)
        {
            Accept.Content = "Continue";
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        var framework = Folder("REFramework Installation", current.Framework, "Choose the game folder or the reframework folder containing autorun and data.", framework: true);
        var saves = Folder("RE4R Active Saves", current.Saves, "The win64_save folder RE4R uses for your current slots and system data.");
        var game = Folder("RE4R Save Backups", current.GameBackups, "Copies of the entire game save folder, including system data and global progress.");
        var library = Folder("Database Backups and Exports", current.LibraryBackups, "Verified copies of your Save Manager database, including archived saves and notes.");
        DatabasePath.Text = current.DatabaseFile;
        OpenExisting = setup && File.Exists(current.DatabaseFile);
        if (setup)
            NewDatabase.Content = "Create new database";
        const string filter = "SQLite database|*.sqlite|All files|*.*";
        OpenDatabase.Click += (_, _) =>
        {
            var picker = new OpenFileDialog
            {
                Title = "Open existing database",
                Filter = filter,
                InitialDirectory = Path.GetDirectoryName(DatabasePath.Text)
            };
            if (picker.ShowDialog(this) == true)
                SelectDatabase(picker.FileName, true);
        };
        NewDatabase.Click += (_, _) =>
        {
            var picker = new SaveFileDialog
            {
                Title = (string)NewDatabase.Content,
                Filter = filter,
                FileName = Storage.DefaultName,
                DefaultExt = ".sqlite",
                OverwritePrompt = false,
                InitialDirectory = Path.GetDirectoryName(DatabasePath.Text)
            };
            if (picker.ShowDialog(this) == true)
                SelectDatabase(picker.FileName, false);
        };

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

        Storage Selection() => new(DatabasePath.Text, game.Text.Trim(), library.Text.Trim(), saves.Text.Trim(), FrameworkPath());

        void UpdateButton()
        {
            Problem.Text = "";
            var selected = Selection();
            try
            {
                bool changed = !Storage.Same(selected.DatabaseFile, current.DatabaseFile);
                DatabaseHint.Text = (setup || changed, OpenExisting) switch
                {
                    (false, _) => "Your archived saves, thumbnails, campaigns, favorites and notes.",
                    (true, true) => "Use this file in place. Changes will be saved to it. Databases are never merged.",
                    (true, false) when setup => "Create a new database at this location.",
                    _ => "Copy and verify the current database, then use the new copy. The original stays in place for recovery."
                };
                Accept.IsEnabled = setup || !selected.SameLocations(current);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
            {
                // Incomplete paths can be temporarily invalid while typing.
                Accept.IsEnabled = false;
            }
        }

        refreshSelection = UpdateButton;
        foreach (var box in new[] { game, library, saves, framework })
            box.TextChanged += (_, _) => UpdateButton();
        UpdateButton();
        Accept.Click += (_, _) =>
        {
            try
            {
                var selected = Selection();
                selected.Validate(application);
                if (setup || !Storage.Same(selected.DatabaseFile, current.DatabaseFile))
                {
                    if (setup && !OpenExisting)
                        Bootstrap.CreateFile(selected.DatabaseFile);
                    else if (!OpenExisting)
                        BackupService.RequireNewDatabase(selected.DatabaseFile);
                    else if (setup)
                        BackupService.VerifyExisting(selected);
                    else if (!File.Exists(selected.DatabaseFile))
                        throw new IOException("The selected database is missing.");
                }
                Result = selected;
                DialogResult = true;
            }
            catch (Exception ex) { Problem.Text = ex.Message; }
        };
    }

    internal void SelectDatabase(string path, bool existing)
    {
        OpenExisting = existing;
        DatabasePath.Text = path;
        refreshSelection();
    }

    Ui.TextBox Folder(string title, string path, string description, bool framework = false)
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
        Folders.Children.Add(new TextBlock
        {
            Text = description,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (System.Windows.Media.Brush)FindResource("SecondaryText"),
            Margin = new Thickness(0, 3, 0, 0)
        });
        return text;
    }
}
