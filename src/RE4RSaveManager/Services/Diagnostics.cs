using System.IO;
using Serilog;

namespace RE4RSaveManager;

internal enum Operation
{
    Startup, Capture, Monitor, Metadata, Restore, Recovery, Migration, Observer,
    Update, Preferences, Backup, Thumbnail, Display, Dialog
}

// Never pass exception objects, user text, paths or payloads to the sink.
internal sealed class Diagnostics : IDisposable
{
    readonly Serilog.Core.Logger? logger;
    readonly Dictionary<Operation, long> last = new();
    internal static Diagnostics? Current
    {
        get; set;
    }

    internal Diagnostics(string root, int limit = 256 * 1024)
    {
        try
        {
            logger = new LoggerConfiguration().WriteTo.File(
                Path.Combine(root, "Logs", "Manager.log"), fileSizeLimitBytes: limit,
                rollOnFileSizeLimit: true, retainedFileCountLimit: 3,
                outputTemplate: "{Timestamp:O} {Message:lj}{NewLine}").CreateLogger();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // An unavailable log folder must never prevent capture.
        }
    }

    public void Record(Operation operation, Exception error)
    {
        if (logger == null)
            return;
        lock (last)
        {
            long now = Environment.TickCount64;
            if (last.TryGetValue(operation, out long previous) && now - previous < 30000)
                return;
            last[operation] = now;
        }
        logger.Information("{Operation} {Category} {Code}", operation,
            error.GetType().Name, error.HResult);
    }

    public void ObserverIssue(ObserverState state) =>
        logger?.Warning("{Operation} {State}", Operation.Observer, state);

    public void Dispose() => logger?.Dispose();
}
