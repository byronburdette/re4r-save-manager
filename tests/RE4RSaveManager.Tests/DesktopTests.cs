using System.Diagnostics;
using System.IO;
using Xunit;


namespace RE4RSaveManager.Tests;

public class DesktopTests
{
    [Theory]
    [InlineData("archive")]
    [InlineData("load")]
    [InlineData("hidden")]
    [InlineData("tray")]
    [InlineData("copy")]
    [InlineData("restart")]
    public async Task DesktopScenario(string scenario)
    {
        using var workspace = new TestWorkspace();
        var info = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "RE4RSaveManager.Tests.exe"))
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        info.ArgumentList.Add(scenario);
        info.ArgumentList.Add(workspace.Id);
        using var process = Process.Start(info)!;
        var errors = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw new TimeoutException($"{scenario} exceeded two minutes. {await errors}");
        }
        Assert.True(process.ExitCode == 0, $"{scenario} exited with {process.ExitCode}. {await errors}");
    }
}
