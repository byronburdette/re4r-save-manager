using System.IO;
using Xunit;

namespace RE4RSaveManager.Tests;

public class SettingsViewModelTests
{
    [Fact]
    public void CommandsPreserveOtherSettingsAndReportActualStartupState()
    {
        using var workspace = new TestWorkspace();
        var initial = Settings.Defaults(workspace.Root, new Paths("game", "framework"));
        var store = new SettingsStore(workspace.Root, initial);
        var vm = new SettingsViewModel(store, _ => false);
        vm.ChangeHidden.Execute(true);
        vm.ChangeTray.Execute(false);
        vm.ChangeStartup.Execute(true);
        vm.MarkExplained();
        vm.SaveBrowser(true, 300, 4);
        Assert.False(vm.StartWindows);
        Assert.Equal(initial with
        {
            CloseToTray = false,
            StartHidden = true,
            Explained = true,
            List = true,
            Size = 300,
            Sort = 4
        }, Settings.Load(workspace.Root));
    }

    [Fact]
    public void FailedPreferenceWriteDoesNotChangeTheActiveSetting()
    {
        using var workspace = new TestWorkspace();
        var initial = Settings.Defaults(workspace.Root, new Paths("game", "framework"));
        var vm = new SettingsViewModel(new SettingsStore(workspace.Root, initial), value => value);
        Directory.CreateDirectory(Path.Combine(workspace.Root, "Settings.json"));
        Assert.Throws<UnauthorizedAccessException>(() => vm.ChangeHidden.Execute(true));
        Assert.Equal(initial, vm.Current);
    }
}
