using System.Windows;
using System.Windows.Input;
using Ui = Wpf.Ui.Controls;

namespace RE4RSaveManager;

public partial class MainWindow
{
    async Task RunDialogAction(Func<Task> action)
    {
        try
        {
            Commit();
            await action();
            RefreshList();
        }
        catch (Exception error)
        {
            Diagnostics.Current?.Record(Operation.Dialog, error);
            MessageBox.Show(this, error.Message, "Archive");
        }
    }

    internal async Task<bool> Prompt(string title, string message, string? action = null, Window? owner = null)
    {
        // The library assigns Enter to Primary. Only an explicit secondary action can confirm.
        var box = new Ui.MessageBox
        {
            Owner = owner ?? this,
            Title = title,
            MaxWidth = 520,
            Content = new System.Windows.Controls.TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = "",
            IsPrimaryButtonEnabled = false,
            SecondaryButtonText = action ?? "",
            IsSecondaryButtonEnabled = action != null,
            CloseButtonText = action == null ? "OK" : "Cancel",
            IsCloseButtonEnabled = true
        };
        box.Loaded += (_, _) => box.MoveFocus(new TraversalRequest(FocusNavigationDirection.Last));
        var response = await box.ShowDialogAsync();
        return action != null && response == Ui.MessageBoxResult.Secondary;
    }
}
