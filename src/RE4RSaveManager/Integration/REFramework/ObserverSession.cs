using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace RE4RSaveManager;

// All observer maintenance runs off both the dispatcher and the save capture worker.
internal sealed class ObserverSession(ObserverInstaller installer, string framework) : IDisposable
{
    readonly CancellationTokenSource stop = new();
    readonly string request = Path.Combine(framework, "data", ObserverProtocol.Request);
    readonly string response = Path.Combine(framework, "data", ObserverProtocol.Response);
    Task? worker;
    long? process;
    string token = "";
    DateTime since;
    bool replied;
    internal volatile bool GameActive = true;
    internal volatile ObserverStatus Status = new(ObserverState.Starting, "Checking observer…");

    static long? GameStart()
    {
        var games = Process.GetProcessesByName("re4");
        try
        {
            return games.Length switch
            {
                0 => null,
                1 => games[0].StartTime.ToUniversalTime().Ticks,
                _ => throw new IOException("Multiple game sessions detected.")
            };
        }
        finally { foreach (var game in games) game.Dispose(); }
    }

    public void Start()
    {
        worker ??= Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
            try
            {
                do
                {
                    try
                    {
                        long? game = GameStart();
                        GameActive = game != null;
                        var next = Poll(game, DateTime.UtcNow);
                        if (next.State != Status.State && next.State is ObserverState.Error or ObserverState.Incompatible or ObserverState.Modified)
                            Diagnostics.Current?.ObserverIssue(next.State);
                        Status = next;
                    }
                    catch (Exception ex)
                    {
                        Diagnostics.Current?.Record(Operation.Observer, ex);
                        GameActive = true;
                        Status = new(ObserverState.Error, "Observer check failed. " + ex.Message);
                    }
                } while (await timer.WaitForNextTickAsync(stop.Token));
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        });
    }

    internal ObserverStatus Poll(long? game, DateTime now)
    {
        if (!GameDiscovery.HasFramework(framework))
        {
            process = null;
            return new(ObserverState.MissingFramework, "REFramework folders not found.");
        }
        var installed = installer.Maintain();
        if (game == null || installed.State != ObserverState.Installed)
        {
            process = null;
            return installed;
        }
        if (process != game)
        {
            token = Guid.NewGuid().ToString("N");
            SaveFiles.Write(request, JsonSerializer.SerializeToUtf8Bytes(new
            {
                token
            }));
            process = game;
            since = now;
            replied = false;
        }

        var file = new FileInfo(response);
        ObserverHealth? health = null;
        if (file.Exists && file.Length is > 0 and <= 4096 &&
            (now - file.LastWriteTimeUtc).TotalSeconds is >= -2 and <= 25)
        {
            try
            {
                health = ObserverProtocol.Read(File.ReadAllBytes(response), token);
            }
            catch (JsonException) { } // REFramework can be midway through a write.
            catch (IOException) { }
        }
        if (health == null)
            return !replied && now - since < TimeSpan.FromSeconds(90)
                ? new(ObserverState.Starting, "Waiting for the game observer…")
                : new(ObserverState.Error, "No recent observer reply. Check REFramework.");
        replied = true;
        if (health.Protocol != ObserverProtocol.Revision || health.Observer != ObserverProtocol.Version)
            return new(ObserverState.Incompatible, "Incompatible observer. Check script versions.");
        if (!health.Ready || health.Failure != null)
            return new(ObserverState.Error, "Observer error • " + (health.Failure ?? "initialization"));
        return new(ObserverState.Connected, "Connected" + (health.Diagnostics ? " • diagnostics enabled" : ""));
    }

    public void Dispose()
    {
        stop.Cancel();
        worker?.GetAwaiter().GetResult();
        stop.Dispose();
    }
}
