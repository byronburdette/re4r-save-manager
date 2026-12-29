using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Ui = Wpf.Ui.Controls;

namespace RE4RSaveManager;

public partial class StorageWindow : Window
{
    internal Storage? Result
    {
        get; private set;
    }

    internal StorageWindow(Storage current, string application, bool setup = false)
    {
        InitializeComponent();
        Summary.Text = setup
            ? "Choose your folders. The manager will open Library.sqlite in the database folder or create a new library there."
            : "Changing the database folder copies and verifies the library and keeps the original for recovery. Other paths affect future operations only. Close RE4R before applying changes.";
        if (setup)
        {
            Accept.Content = "Continue";
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        var database = Folder("Library database", current.Database);
        var game = Folder("Game backups", current.GameBackups);
        var library = Folder("Library backups and exports", current.LibraryBackups);
        var saves = Folder("RE4R saves  ·  win64_save", current.Saves);
        var framework = Folder("REFramework  ·  reframework", current.Framework);
        Storage Selection() => new(database.Text.Trim(), game.Text.Trim(), library.Text.Trim(), saves.Text.Trim(), framework.Text.Trim());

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

    Ui.TextBox Folder(string title, string path)
    {
        Folders.Children.Add(new TextBlock { Text = title, Margin = new Thickness(0, 14, 0, 5) });
        var row = new DockPanel();
        var text = new Ui.TextBox { Text = path, VerticalContentAlignment = VerticalAlignment.Center };
        var browse = new Ui.Button { Content = "Browse…", Margin = new Thickness(8, 0, 0, 0) };
        browse.Click += (_, _) =>
        {
            var picker = new OpenFolderDialog { Title = title };
            if (Directory.Exists(text.Text))
                picker.InitialDirectory = text.Text;
            if (picker.ShowDialog(this) == true)
                text.Text = picker.FolderName;
        };
        DockPanel.SetDock(browse, Dock.Right);
        row.Children.Add(browse);
        row.Children.Add(text);
        Folders.Children.Add(row);
        return text;
    }
}
