using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Xunit;

namespace RE4RSaveManager.Tests;

// Opt-in, one process per profile. Timings are observations, never CI thresholds.
static class Benchmarks
{
    internal static int Run(string root, string profile)
    {
        var paths = new Paths(Directory.CreateDirectory(Path.Combine(root, "game")).FullName,
            Directory.CreateDirectory(Path.Combine(root, "framework")).FullName);
        Directory.CreateDirectory(Path.Combine(paths.Framework, "data"));
        Bootstrap.Create(root, root, SyntheticArchive.Seed);
        if (profile is "monitor" or "fast")
        {
            using var archive = new ArchiveStore(root, paths);
            Monitor(archive, profile == "fast");
            return 0;
        }
        int size = int.Parse(profile);
        if (size is not (100 or 1000 or 5000 or 10000))
            return 2;
        using (var seed = new ArchiveStore(root, paths))
        {
            var entries = seed.List();
            using var tx = seed.db.BeginTransaction();
            using var insert = seed.Cmd("""
                INSERT INTO saves(slot,sha,stamp,bytes,detail,fields,pattern)
                VALUES(13,$0,$1,$2,$3,$4,$5)
                """, "", 0L, Array.Empty<byte>(), "", "", 0);
            insert.Transaction = tx;
            byte[] payload = new byte[4796];
            "DSSS"u8.CopyTo(payload);
            for (int i = 2; i < size; i++)
            {
                var e = entries[i % 2];
                BitConverter.TryWriteBytes(payload.AsSpan(12), i);
                insert.Parameters[0].Value = SaveFiles.Hash(payload);
                insert.Parameters[1].Value = entries[0].Stamp + i * TimeSpan.TicksPerSecond;
                insert.Parameters[2].Value = payload;
                insert.Parameters[3].Value = e.Detail;
                insert.Parameters[4].Value = e.Fields;
                insert.Parameters[5].Value = e.Pattern!;
                insert.ExecuteNonQuery();
            }
            tx.Commit();
            seed.Exec("INSERT INTO save_campaign SELECT id,printf('%032x',id%10),'' FROM saves");
            seed.Exec("INSERT INTO annotations SELECT id,'reference,combat','Synthetic notes' FROM saves WHERE id%4=0");
        }
        var clock = Stopwatch.StartNew();
        App.CreateApplication();
        using var store = new ArchiveStore(root, paths);
        var w = new MainWindow(store) { ShowInTaskbar = false, ShowActivated = false, Opacity = 0, Width = 1200, Height = 800 };
        void Flush() => w.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        w.Show();
        Flush();
        double start = clock.Elapsed.TotalMilliseconds;
        Assert.Equal(size, w.shown.Count);
        double Measure(int count, Action<int> action)
        {
            var samples = new List<double>();
            for (int i = 0; i < count; i++)
            {
                clock.Restart();
                action(i);
                Flush();
                samples.Add(clock.Elapsed.TotalMilliseconds);
            }
            return samples.Order().ElementAt(count / 2);
        }
        double read = Measure(5, _ => store.List());
        double refresh = Measure(5, i => { store.SetFavorite(1, i % 2 == 0); w.RefreshList(); });
        double filter = Measure(10, i => w.Query.Text = i % 2 == 0 ? "merchant lake" : "");
        double scroll = Measure(21, i => w.Rows.ScrollIntoView(w.Rows.Items[(i * 17 % 23) * w.Rows.Items.Count / 23]));
        long heap = GC.GetTotalMemory(true);
        using var process = Process.GetCurrentProcess();
        Console.WriteLine($"{size} start {start:F1} list {read:F1} refresh {refresh:F1} filter {filter:F1} scroll {scroll:F1} heap {heap / 1048576.0:F1} working {process.WorkingSet64 / 1048576.0:F1}");
        w.Close();
        return 0;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetProcessIoCounters(IntPtr process, [Out] ulong[] counters);

    static void Monitor(ArchiveStore store, bool alwaysFast)
    {
        using var proc = Process.GetCurrentProcess();
        ulong[] Counts()
        {
            var counters = new ulong[6];
            Assert.True(GetProcessIoCounters(proc.Handle, counters));
            return counters;
        }
        var b = new byte[4796];
        "DSSS"u8.CopyTo(b);
        for (int i = 0; i < 21; i++)
            SaveFiles.Write(store.Name(i), b);
        bool playing = alwaysFast;
        using var monitor = new SaveMonitor(store, () => Volatile.Read(ref playing));
        Thread.Sleep(2000);
        foreach (bool active in new[] { false, true })
        {
            Volatile.Write(ref playing, alwaysFast || active);
            var before = Counts();
            var cpu = proc.TotalProcessorTime;
            for (int i = 0; i < 10; i++)
            {
                if (active)
                {
                    b[12]++;
                    SaveFiles.Write(store.Name(1), b);
                }
                Thread.Sleep(1000);
            }
            double ms = (proc.TotalProcessorTime - cpu).TotalMilliseconds;
            var after = Counts();
            Console.WriteLine($"alwaysFast={alwaysFast} writes={active} cpu ms {ms:F1} read {after[0] - before[0]} write {after[1] - before[1]} other {after[2] - before[2]}");
        }
        Assert.Equal(33, store.List().Count);
    }
}
