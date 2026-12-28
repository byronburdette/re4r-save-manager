using Velopack;
using Velopack.Sources;

namespace RE4RSaveManager;

internal interface IUpdateFeed
{
    string? ReadyVersion
    {
        get;
    }
    Task DownloadAsync(IProgress<int> progress, CancellationToken token);
    void Restart();
}

sealed class ReleaseFeed : IUpdateFeed
{
    readonly UpdateManager manager = new(new GithubSource(
        "https://github.com/byronburdette/re4r-save-manager", null, false));
    public string? ReadyVersion => manager.UpdatePendingRestart?.Version.ToString();

    public async Task DownloadAsync(IProgress<int> progress, CancellationToken token)
    {
        if (!manager.IsInstalled)
            throw new InvalidOperationException("Updates require the packaged app.");
        var update = await manager.CheckForUpdatesAsync();
        token.ThrowIfCancellationRequested();
        if (update == null)
            return;
        await manager.DownloadUpdatesAsync(update, progress.Report, token);
        if (ReadyVersion == null)
            throw new InvalidOperationException("Update staging failed.");
    }

    public void Restart()
    {
        var release = manager.UpdatePendingRestart ?? throw new InvalidOperationException("Update package missing.");
        manager.WaitExitThenApplyUpdates(release, silent: true, restart: true);
    }
}

sealed class UpdateService(IUpdateFeed feed)
{
    bool started;
    public bool Busy
    {
        get; private set;
    }
    public string? Ready
    {
        get; private set;
    }
    public string Status { get; private set; } = "";
    public event Action? Changed;

    void Show(string text)
    {
        Status = text;
        Changed?.Invoke();
    }

    // Invoked on the dispatcher. Activation of an existing instance never starts a check.
    public async Task CheckAsync(bool manual, CancellationToken token = default)
    {
        if (Busy || (!manual && started))
            return;
        started = true;
        Busy = true;
        try
        {
            Show("Checking for updates…");
            Ready = feed.ReadyVersion;
            if (Ready == null)
            {
                var progress = new Progress<int>(percent =>
                {
                    if (Busy && !token.IsCancellationRequested)
                        Show($"Downloading update… {percent}%");
                });
                await Task.Run(() => feed.DownloadAsync(progress, token), token);
                Ready = feed.ReadyVersion;
            }
            Show(Ready == null ? "You’re up to date." : $"Version {Ready} is ready.");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Diagnostics.Current?.Record(Operation.Update, ex);
            Show(ex is InvalidOperationException ? ex.Message : "Couldn’t check or download updates. Try again.");
        }
        finally { Busy = false; Changed?.Invoke(); }
    }

    public void Restart()
    {
        if (Busy || Ready == null || feed.ReadyVersion != Ready)
            throw new InvalidOperationException("Check for updates again.");
        feed.Restart();
    }
}
