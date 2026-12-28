using System.Windows;
using Forms = System.Windows.Forms;
using Icon = System.Drawing.Icon;


namespace RE4RSaveManager;

sealed class TrayService : IDisposable
{
    string? previousIssue;
    internal Forms.NotifyIcon? tray;
    internal Forms.ContextMenuStrip? trayMenu;
    Forms.ToolStripMenuItem? trayStatus;
    internal Icon? normalIcon, warningIcon;
    static Icon TrayIcon(string file)
    {
        using var stream = Application.GetResourceStream(new Uri("/RE4RSaveManager;component/Assets/Icons/" + file, UriKind.Relative)).Stream;
        using var icon = new Icon(stream, Forms.SystemInformation.SmallIconSize);
        return (Icon)icon.Clone();
    }
    public void Show(Action open, Action settings, Action exit)
    {
        normalIcon = TrayIcon("App.ico");
        warningIcon = TrayIcon("Warning.ico");
        trayMenu = new Forms.ContextMenuStrip();
        trayMenu.Items.Add(new Forms.ToolStripMenuItem("RE4R Save Manager") { Enabled = false });
        trayStatus = new Forms.ToolStripMenuItem("Watching saves") { Enabled = false };
        trayMenu.Items.Add(trayStatus);
        trayMenu.Items.Add(new Forms.ToolStripSeparator());
        trayMenu.Items.Add("Open Archive", null, (_, _) => open());
        trayMenu.Items.Add("Settings", null, (_, _) => settings());
        trayMenu.Items.Add(new Forms.ToolStripSeparator());
        trayMenu.Items.Add("Exit", null, (_, _) => exit());
        tray = new Forms.NotifyIcon { Icon = normalIcon, Text = "RE4R Save Manager • Watching saves", ContextMenuStrip = trayMenu };
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) open(); };
        tray.Visible = true;
    }
    internal void UpdateTray(string issue, string observerProblem = "")
    {
        bool integrationOnly = issue.Length == 0 && observerProblem.Length > 0;
        if (integrationOnly)
            issue = "Observer • " + observerProblem;
        if (tray == null || previousIssue == issue)
            return;
        previousIssue = issue;
        bool ok = issue.Length == 0;
        tray.Icon = ok ? normalIcon : warningIcon;
        trayStatus!.Text = ok ? "Watching saves" : integrationOnly ? "Watching saves • Check integration" : "Capture needs attention";
        string tip = "RE4R Save Manager • " + (ok ? "Watching saves" : issue);
        tray.Text = tip.Length > 120 ? tip[..119] + "…" : tip;
    }
    public void Dispose()
    {

        if (tray != null)
        {
            tray.Visible = false;
            tray.Dispose();
            tray = null;
        }
        trayMenu?.Dispose();
        normalIcon?.Dispose();
        warningIcon?.Dispose();
    }
}
