using Microsoft.Win32;

namespace RE4RSaveManager;

static class WindowsStartup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "RE4R Save Manager";
    static string StartupCommand => "\"" + Environment.ProcessPath + "\"";
    public static bool Enabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return string.Equals(key?.GetValue(RunName) as string, StartupCommand, StringComparison.OrdinalIgnoreCase);
    }

    public static bool Change(bool enable)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enable)
            key.SetValue(RunName, StartupCommand);
        else if (Enabled())
            key.DeleteValue(RunName, false);
        return Enabled();
    }
}
