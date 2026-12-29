using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace RE4RSaveManager.Tests;

static partial class Checks
{
    static void CheckRecycle(ArchiveStore lib, string root, Paths paths, Entry older, Entry live, byte[] a, byte[] b)
    {
        void Assert(bool ok, string test)
        {
            if (!ok)
                throw new Exception("Recycle Bin failure " + test);
        }
        void Denied(Action action)
        {
            try
            {
                action();
                throw new Exception("Protected version accepted");
            }
            catch (IOException) { }
        }
        string path = lib.Name(live.Slot);
        var before = lib.List().Count;
        Denied(() => lib.RecycleBin.Recycle(live));
        // A stale card says the version is archived but the game has changed it.
        SaveFiles.Write(path, a, older.Stamp);
        Denied(() => lib.RecycleBin.Recycle(older));
        SaveFiles.Write(path, b, live.Stamp);
        using (var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Denied(() => lib.RecycleBin.Recycle(older));
        lib.Annotate(older.Id, "Bin check", "retained", "remember me");
        lib.Exec("UPDATE saves SET star=1 WHERE id=$0", older.Id);
        lib.RecycleBin.Recycle(older);
        Assert(lib.List().Count == before - 1 && !lib.List().Any(e => e.Id == older.Id), "hidden");
        using (var restart = new ArchiveStore(root, paths))
        {
            var entry = restart.List(true).Single(e => e.Id == older.Id);
            Assert(entry.Tags == "retained" && entry.Notes == "remember me" && entry.Star && entry.Campaign == older.Campaign, "metadata");
            restart.RecycleBin.Recover(entry);
        }
        Assert(lib.List().Single(e => e.Id == older.Id).Label == "Bin check", "recovered");
        lib.Annotate(older.Id, older.Label, older.Tags, older.Notes);
        lib.Exec("UPDATE saves SET star=$0 WHERE id=$1", older.Star, older.Id);
        var window = new MainWindow(lib);
        try
        {
            window.CheckBinUI(older, live);
        }
        finally { window.Close(); }
        lib.RecycleBin.Recycle(older);
        SaveFiles.Write(path, a, older.Stamp);
        Denied(() => lib.RecycleBin.Purge([older]));
        Assert(lib.RecycleBin.BinCount() == 1, "stale purge");
        lib.Capture.Scan(true);
        Assert(lib.RecycleBin.BinCount() == 0 && lib.List().Any(e => lib.Live(e) && e.Id == older.Id), "reappearing live version");
        SaveFiles.Write(path, b, live.Stamp);
        lib.Capture.Scan(true);
        var candidates = lib.List().Where(e => e.Slot == 13 && e.Id != older.Id && e.Id != live.Id && e.Fields == "").Take(2).ToArray();
        Assert(candidates.Length == 2, "fixture");
        foreach (var e in candidates)
        {
            lib.Annotate(e.Id, "discard", "discard", "discard");
            lib.Exec("INSERT INTO save_campaign VALUES($0,$1,'')", e.Id, Guid.NewGuid().ToString("N"));
            lib.RecycleBin.Recycle(e);
        }
        var exported = Path.Combine(root, "bin.sqlite");
        lib.Backups.Export(exported);
        var folder = Directory.CreateDirectory(Path.Combine(root, "bin-export")).FullName;
        File.Move(exported, Path.Combine(folder, Storage.DefaultName));
        using (var copy = new ArchiveStore(folder, paths))
        {
            Assert(copy.RecycleBin.BinCount() == 2 && copy.List(true).All(e => e.Tags == "discard"), "portable bin");
            copy.RecycleBin.Purge([candidates[0]]);
            Assert(copy.RecycleBin.BinCount() == 1, "single purge");
        }
        Denied(() => lib.RecycleBin.Purge([candidates[0], live]));
        Denied(() => lib.RecycleBin.Purge([candidates[0], older]));
        Assert(lib.RecycleBin.BinCount() == 2, "batch rollback");
        lib.RecycleBin.Purge(candidates);
        Assert(lib.RecycleBin.BinCount() == 0 && lib.List().Count == before - 2, "empty");
        Assert(File.ReadAllBytes(path).SequenceEqual(b) && File.GetLastWriteTimeUtc(path).Ticks == live.Stamp, "game file unchanged");
    }
}
static partial class ScenarioWindow
{
    internal static void CheckBinUI(this MainWindow w, Entry older, Entry live)
    {
        void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.SelectCard(w.all.Single(c => c.Save.Id == live.Id));
        if (w.RemoveVersion.IsEnabled)
            throw new Exception("Live delete enabled");
        w.Query.Text = older.Sha;
        if (!w.RemoveVersion.IsEnabled || w.shown.Count != 1)
            throw new Exception("Archive delete disabled");
        Click(w.RemoveVersion);
        if (w.shown.Count != 0)
            throw new Exception("Still in search");
        Click(w.Bin);
        if (!w.inBin || w.Selected?.Id != older.Id || w.Query.Text != "" || !w.EmptyBin.IsEnabled)
            throw new Exception("Bin navigation");
        Click(w.Restore);
        Click(w.Bin);
        if (w.inBin || w.Selected?.Id != older.Id || w.Query.Text != older.Sha)
            throw new Exception("Return to archive");
    }
}
