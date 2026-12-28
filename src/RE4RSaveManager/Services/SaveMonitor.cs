using System.Collections.Concurrent;
using System.IO;

namespace RE4RSaveManager;

// The capture loop owns a separate SQLite connection and never waits for the WPF dispatcher.
internal sealed class SaveMonitor : IDisposable
{
    readonly ArchiveStore ui;
    readonly Settings settings;
    readonly Func<bool> gameActive;
    readonly FileSystemWatcher watcher;
    readonly Thread worker;
    readonly AutoResetEvent wake = new(false);
    readonly ConcurrentDictionary<int, byte> dirty = new();
    readonly Dictionary<string, int> names;
    Dictionary<int, (long stamp, string sha)>? snapshot;
    volatile bool stopping;
    long activity;
    int disposed;
    volatile bool rescan;
    public volatile string Status = "";
    public SaveMonitor(ArchiveStore owner, Func<bool>? gameActive = null)
    {
        ui = owner;
        this.gameActive = gameActive ?? (() => true);
        settings = owner.Preferences.Current;
        names = Enumerable.Range(0, 21).ToDictionary(i => Path.GetFileName(ui.Name(i)), StringComparer.OrdinalIgnoreCase);
        watcher = new FileSystemWatcher(ui.paths.Saves, "*.bin")
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.CreationTime
        };
        watcher.Created += Notice;
        watcher.Changed += Notice;
        watcher.Deleted += Notice;
        watcher.Renamed += (_, e) => { Notify(e.OldName); Notify(e.Name); };
        watcher.Error += (_, _) => { rescan = true; Signal(); };
        watcher.EnableRaisingEvents = true;
        worker = new Thread(Run) { IsBackground = true, Name = "RE4 archive capture" };
        worker.Start();
    }
    void Signal()
    {
        try
        {
            wake.Set();
        }
        catch (ObjectDisposedException) { }
    }
    void Notice(object sender, FileSystemEventArgs args) => Notify(args.Name);
    void Notify(string? name)
    {
        if (name != null && names.TryGetValue(name, out int i))
        {
            Interlocked.Exchange(ref activity, Environment.TickCount64);
            dirty[i] = 1;
            Signal();
        }
    }
    void Run()
    {
        do
        {
            try
            {
                using var store = new ArchiveStore(ui.Root, ui.paths, settings);
                long nextScan = 0, nextFull = 0, nextFeed = 0;
                bool changed = true, wasFast = true;
                do
                {
                    // Snapshot once so a shutdown arriving mid-pass cannot skip the final scan.
                    bool final = stopping;
                    long now = Environment.TickCount64;
                    // Keep full cadence during play, retries and a burst of file notifications.
                    bool fast = gameActive() || now - Interlocked.Read(ref activity) < 2000 ||
                        !dirty.IsEmpty || store.issues.Count != 0;
                    if (fast && !wasFast)
                        nextScan = nextFeed = 0;
                    wasFast = fast;
                    foreach (var slot in dirty.Keys)
                        if (dirty.TryRemove(slot, out _))
                            changed |= store.Capture.ScanSlot(slot, true);
                    if (rescan || now >= nextScan || final)
                    {
                        bool full = rescan || now >= nextFull || final;
                        rescan = false;
                        changed |= store.Capture.Scan(full);
                        nextScan = now + (fast ? 100 : 1000);
                        if (full)
                            nextFull = now + 30000;
                    }
                    if (now >= nextFeed || final)
                    {
                        changed |= store.Metadata.ProcessReports();
                        nextFeed = now + (fast ? 150 : 1000);
                    }
                    Status = store.Warning;
                    if (changed)
                    {
                        Interlocked.Exchange(ref snapshot, new(store.current));
                        changed = false;
                    }
                    if (final)
                        break;
                    wake.WaitOne(fast ? 50 : 500);
                } while (true);
            }
            catch (Exception e) { Diagnostics.Current?.Record(Operation.Monitor, e); Status = "Capture retry • " + e.Message; if (!stopping) wake.WaitOne(250); }
        } while (!stopping);
    }
    public bool Update()
    {
        var latest = Interlocked.Exchange(ref snapshot, null);
        if (latest == null)
            return false;
        ui.current.Clear();
        foreach (var item in latest)
            ui.current[item.Key] = item.Value;
        return true;
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        // Leave the worker running through the journal's 300 ms settle time.
        // A locked file or new write extends the grace period up to three seconds.
        long start = Environment.TickCount64;
        do
        {
            Thread.Sleep(50);
            long now = Environment.TickCount64;
            if (now - start >= 3000)
                break;
            if (now - start >= 750 && now - Interlocked.Read(ref activity) >= 500 && dirty.IsEmpty && Status == "")
                break;
        } while (true);
        watcher.Dispose();
        stopping = true;
        Signal();
        worker.Join();
        wake.Dispose();
    }
}
