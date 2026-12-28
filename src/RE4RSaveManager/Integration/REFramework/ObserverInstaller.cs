using System.IO;
using System.Text;

namespace RE4RSaveManager;

internal enum ObserverState
{
    Absent, Installed, Pending, Modified, Incompatible, Starting, Connected, Error
}

internal sealed record ObserverStatus(ObserverState State, string Message);

// Only exact, previously shipped bytes authorize an automatic replacement.
// Neither a file name nor a claimed version is proof of ownership.
internal sealed class ObserverInstaller
{
    static readonly HashSet<string> Known = new()
    {
        // Pre-versioned observer from 9b37b9c, LF and CRLF builds.
        "5AEB42EC5891EEDE0ECC67DA6E77C7DBE35F64B6643CBF73277F6BAE3F5E59D9",
        "627976B63689291EB58DCCD8349379CB20840B514F7CB4184BC5755FB17CA823",
        // Pre-versioned timestamp correction from ef58e3b.
        "31A75DD18DDFF6688C022CA1813C6867ECE97DABC6C125455755A540269E96B4",
        "B19D440AFAE1D1958F5C37C07EF67D0F9F07D3683C296CB0102C77A948142C77"
    };

    static readonly byte[] Script = Resources.Read("Observer.lua");
    static readonly byte[] Alternate = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Script)
        .ReplaceLineEndings(Script.Contains((byte)'\r') ? "\n" : "\r\n"));
    readonly string plugin;
    readonly string rollback;
    readonly string legacy;
    readonly Func<bool> running;
    readonly IReadOnlySet<string> previous;
    readonly object gate = new();

    public ObserverInstaller(string root, string framework)
        : this(root, framework, SaveFiles.GameRunning, Known) { }

    internal ObserverInstaller(string root, string framework, Func<bool> running, IReadOnlySet<string> previous)
    {
        plugin = Path.Combine(framework, "autorun", "RE4RSaveManager.lua");
        legacy = Path.Combine(framework, "autorun", "ONArchive.lua");
        rollback = Path.Combine(root, "ObserverRollback");
        this.running = running;
        this.previous = previous;
    }

    internal string ScriptPath => plugin;

    public void Install()
    {
        var result = Maintain(enable: true);
        if (result.State != ObserverState.Installed)
            throw new IOException(result.Message);
    }

    static bool Current(byte[] bytes) => bytes.AsSpan().SequenceEqual(Script) || bytes.AsSpan().SequenceEqual(Alternate);

    void CheckClosed()
    {
        if (running())
            throw new IOException("Close RE4R before changing the observer.");
        if (File.Exists(legacy))
            throw new IOException("Move ONArchive.lua out of autorun first.");
    }

    public ObserverStatus Maintain(bool enable = false)
    {
        lock (gate)
        {
            if (File.Exists(legacy))
                return new(ObserverState.Incompatible, "Legacy ONArchive.lua found. Check autorun.");
            if (!File.Exists(plugin))
            {
                if (!enable)
                    return new(ObserverState.Absent, "Observer not installed");
                CheckClosed();
                Write(plugin, Script, check: CheckClosed, replace: false);
            }
            if ((File.GetAttributes(plugin) & FileAttributes.ReparsePoint) != 0 || new FileInfo(plugin).Length > 1024 * 1024)
                return new(ObserverState.Modified, "Unrecognized observer preserved");
            var original = File.ReadAllBytes(plugin);
            if (Current(original))
                return new(ObserverState.Installed, "Observer installed");
            var hash = Hash(original);
            if (!previous.Contains(hash))
            {
                using var reader = new StringReader(Encoding.UTF8.GetString(original));
                var header = reader.ReadLine();
                if (header?.StartsWith("-- RE4R Save Manager observer ", StringComparison.Ordinal) == true &&
                    header != ObserverProtocol.Header)
                    return new(ObserverState.Incompatible, "Different observer version preserved");
                return new(ObserverState.Modified, "Modified or unknown observer preserved");
            }
            if (File.Exists(Path.Combine(rollback, "HoldUpdates")))
                return new(ObserverState.Pending, "Observer upgrade paused for rollback");
            if (running())
                return new(ObserverState.Pending, "Observer update pending until RE4R closes");
            Directory.CreateDirectory(rollback);
            var backup = Path.Combine(rollback, hash + ".bak");
            if (!File.Exists(backup))
                Write(backup, original, replace: false);
            if (!File.ReadAllBytes(backup).AsSpan().SequenceEqual(original))
                throw new IOException("Observer backup could not be verified.");

            Write(plugin, Script, check: () =>
            {
                CheckClosed();
                if (File.Exists(Path.Combine(rollback, "HoldUpdates")) ||
                    (File.GetAttributes(plugin) & FileAttributes.ReparsePoint) != 0 ||
                    !File.ReadAllBytes(plugin).AsSpan().SequenceEqual(original))
                    throw new IOException("Observer changed during update. Review the installed script.");
            });
            if (!File.ReadAllBytes(plugin).AsSpan().SequenceEqual(Script))
                throw new IOException("Observer verification failed. Recovery copy: " + backup);
            return new(ObserverState.Installed, "Observer installed");
        }
    }
}
