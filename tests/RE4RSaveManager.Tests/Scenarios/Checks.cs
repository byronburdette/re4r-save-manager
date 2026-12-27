using System.IO;
using System.Text.Json;

namespace RE4RSaveManager.Tests;

static partial class Checks
{
    public static int Run(string app, bool syntheticLibrary = false, bool loadOnly = false)
    {
        string root = Path.Combine(app, "Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var paths = new Paths(Path.Combine(root, "saves"), Path.Combine(root, "framework"));
        foreach (var p in new[] { paths.Saves, Path.Combine(paths.Framework, "autorun"), Path.Combine(paths.Framework, "data") })
            Directory.CreateDirectory(p);
        File.Copy(Path.Combine(app, "Observer.lua"), Path.Combine(root, "Observer.lua"));
        if (syntheticLibrary)
            Bootstrap.Create(app, root, SyntheticArchive.Seed);
        else
            File.Copy(Path.Combine(app, "Archive.sqlite"), Path.Combine(root, "Archive.sqlite"));
        using var lib = new ArchiveStore(root, paths);
        void Check(bool value)
        {
            if (!value)
                throw new Exception("Check failed");
        }
        var collision = Path.Combine(root, "replace-test.bin");
        File.WriteAllBytes(collision, [1]);
        int attempts = 0;
        using (var hold = File.OpenRead(collision))
        {
            SaveFiles.Write(collision, [2], check: () => { if (++attempts == 2) hold.Dispose(); });
        }
        Check(attempts >= 2 && File.ReadAllBytes(collision)[0] == 2);
        attempts = 0;
        using (var hold = File.OpenRead(collision))
        {
            try
            {
                SaveFiles.Write(collision, [3], check: () =>
                {
                    if (++attempts == 2)
                    {
                        hold.Dispose();
                        throw new InvalidDataException("Destination changed");
                    }
                });
                throw new Exception("Revalidation skipped");
            }
            catch (InvalidDataException) { Check(attempts == 2 && File.ReadAllBytes(collision)[0] == 2); }
        }
        Check(ThumbnailMap.Resolve(21300, 1, false) == 21 && ThumbnailMap.Resolve(21300, 2, false) == 2);
        Check(ThumbnailMap.Resolve(21300, 99, false) == 0 && ThumbnailMap.Resolve(25400, 7, true) == 16);
        Check(ThumbnailMap.Resolve(99999, 0, false) == null);
        var records = lib.List();
        var reference = Path.Combine(app, "Result.json");
        if (!syntheticLibrary && File.Exists(reference))
        {
            using var report = JsonDocument.Parse(File.ReadAllText(reference));
            var seen = new HashSet<int>();
            foreach (var ch in report.RootElement.GetProperty("matrix").EnumerateObject())
            {
                foreach (var state in new[] { "normal", "chapterClear" })
                    foreach (var progress in ch.Value.GetProperty(state).EnumerateObject())
                    {
                        int expected = progress.Value.GetInt32();
                        Check(ThumbnailMap.Resolve(int.Parse(ch.Name), int.Parse(progress.Name), false) == expected);
                        seen.Add(expected);
                    }
            }
            Check(ThumbnailMap.Resolve(25400, 0, true) == 16);
            seen.Add(16);
            Check(seen.Count == 32 && seen.All(id => lib.Picture(id).Length > 0));
            Check(ThumbnailMap.Resolve(21300, 3, false) == 0 && ThumbnailMap.Resolve(99999, 0, false) == null);
            foreach (var e in records.Where(e => e.Fields != "" && e.Source == "Native menu"))
                Check(ThumbnailMap.Resolve(JsonSerializer.Deserialize<JsonElement>(e.Fields)) == e.Pattern);
        }
        var slot = records.Where(x => x.Slot == 13).OrderBy(x => x.Stamp).ToList();
        var original = slot.First(x => x.Detail.Contains("CHAPTER 3"));
        var other = slot.First(x => x.Detail.Contains("CHAPTER 6"));
        using var db = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + Path.Combine(root, "Archive.sqlite") + ";Pooling=False");
        db.Open();
        using var cmd = db.CreateCommand();
        byte[] Bytes(Entry e)
        {
            cmd.CommandText = "select bytes from saves where id=" + e.Id;
            return (byte[])cmd.ExecuteScalar()!;
        }
        if (syntheticLibrary || File.Exists(Path.Combine(app, "browser.check")))
            new MainWindow(lib).BrowserChecks();
        var replay = Path.Combine(app, "Replay");
        if (!syntheticLibrary && Directory.Exists(replay))
        {
            foreach (var f in Directory.GetFiles(replay, "ONRows*.json"))
                File.Copy(f, Path.Combine(paths.Framework, "data", Path.GetFileName(f)));
            foreach (var v in records.Where(e => e.Id >= 20 && e.Id <= 24))
                SaveFiles.Write(lib.Name(v.Slot), Bytes(v), v.Stamp);
            lib.Scan();
            Check(lib.Metadata.Feed());
            foreach (var v in lib.List().Where(e => e.Id >= 20 && e.Id <= 24))
            {
                Check(v.Id switch
                {
                    20 => v.Place == "Merchant Hideout" && v.Pattern == 21,
                    21 => v.Place == "Gorge" && v.Pattern == 5,
                    22 => v.Place == "Village Path" && v.Pattern == 17,
                    _ => v.MatchedPlace == "Merchant Hideout" && v.Pattern == 21
                });
                Check(v.Id < 23 ? v.Source == "Native menu" && v.Detail != "" : v.Source == "Save event" && v.Detail == "");
            }
            File.WriteAllText(Path.Combine(app, "replay.log"), "All five records passed");
        }
        var b = Bytes(other);
        var target = lib.Name(13);
        var guard = Path.Combine(paths.Saves, "data00-1.bin");
        File.WriteAllText(guard, "unchanged");
        if (loadOnly)
        {
            var missing = Bytes(original);
            missing[^14] ^= 93;
            SaveFiles.Write(target, missing);
            Check(lib.Scan());
            var key = Guid.NewGuid().ToString("N");
            var ev = new
            {
                slot = 13,
                loaded = 13,
                chapter = 22300,
                sha = SaveFiles.Hash(missing),
                started = key,
                campaign = new
                {
                    guid = key,
                    count = 503,
                    difficulty = 40,
                    clears = 0,
                    history = ""
                }
            };
            var report = Path.Combine(paths.Framework, "data", "ONLoadedSave.json");
            void Send(object value) => SaveFiles.Write(report, JsonSerializer.SerializeToUtf8Bytes(value), DateTime.UtcNow.AddSeconds(-3).Ticks);
            Send(ev with
            {
                loaded = 12
            });
            Check(!lib.Metadata.CaptureLoad());
            Send(ev with
            {
                sha = "stale"
            });
            Check(!lib.Metadata.CaptureLoad());
            Send(ev with
            {
                started = "wrong"
            });
            Check(!lib.Metadata.CaptureLoad());
            Send(ev);
            Check(lib.Metadata.CaptureLoad() && !lib.Metadata.CaptureLoad());
            var item = lib.List().Single(v => v.Sha == ev.sha);
            var card = new SaveCardViewModel(item, null, true);
            Check(item.Fields == "" && item.Detail == "" && card.ChapterNo == 6 && card.Run == 1 && card.Count == 503 && item.Mode == "PROFESSIONAL");
            Check(SaveFiles.Hash(File.ReadAllBytes(target)) == ev.sha);
            StartupChecks(lib, paths, original, Bytes(original));
            File.WriteAllText(Path.Combine(app, "load-test.log"), "PASS " + root);
            return 0;
        }
        lib.Install();
        var start = DateTime.UtcNow.AddMinutes(-10);
        for (int i = 0; i < 50; i++)
        {
            b[^1] = (byte)i;
            b[^2] = 132;
            SaveFiles.Write(target, b, start.AddSeconds(i).Ticks);
            Check(lib.Scan());
            Check(!lib.Scan());
        }
        Check(lib.List().Count == records.Count + 50);
        b[^2] = 133;
        SaveFiles.Write(target, b);
        // A paused writer can expose a correct header and complete block count.
        var unfinished = (byte[])b.Clone();
        unfinished[^10] ^= 27;
        using (var writer = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
        {
            writer.Write(unfinished);
            writer.Flush(true);
            lib.Scan(true);
            Check(!lib.List().Any(e => e.Sha == SaveFiles.Hash(unfinished)) && lib.Warning.Contains("Slot 13"));
            writer.Position = 0;
            writer.Write(b);
            writer.Flush(true);
        }
        var first = lib.Restores.Prepare(original);
        Check(!first.Archived && first.Message.Contains("will be archived"));
        Check(lib.List().Count == records.Count + 50);
        lib.Restores.Restore(first);
        Check(lib.List().Any(x => x.Sha == SaveFiles.Hash(b)) && SaveFiles.Hash(File.ReadAllBytes(target)) == original.Sha);
        Check(File.GetLastWriteTimeUtc(target).Ticks == original.Stamp);
        lib.Restores.Restore(lib.Restores.Prepare(other));
        Check(SaveFiles.Hash(File.ReadAllBytes(target)) == other.Sha);
        Check(File.ReadAllText(guard) == "unchanged");
        var count = lib.List().Count;
        for (int i = 0; i < 10; i++)
        {
            var swap = lib.Restores.Prepare(i % 2 == 0 ? original : other);
            Check(swap.Archived && swap.Message.Contains("already archived"));
            lib.Restores.Restore(swap);
        }
        Check(lib.List().Count == count && !Directory.Exists(Path.Combine(root, "Backups")));
        var stale = lib.Restores.Prepare(original);
        File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(target).AddSeconds(2));
        try
        {
            lib.Restores.Restore(stale);
            throw new Exception("Stale confirmation accepted");
        }
        catch (IOException) { }
        Check(SaveFiles.Hash(File.ReadAllBytes(target)) == other.Sha);
        SaveFiles.Write(target, Bytes(other), other.Stamp);
        // Simulate interruptions before and after the atomic move, then a blocked menu write.
        var pending = Path.Combine(root, "restore-pending.json");
        var menu = Path.Combine(paths.Framework, "data", "ONArchive13.json");
        void IntentFor(Entry entry) => SaveFiles.Write(pending, JsonSerializer.SerializeToUtf8Bytes(new
        {
            entry.Slot,
            entry.Sha,
            entry.Stamp
        }));
        var prior = File.ReadAllBytes(menu);
        IntentFor(original);
        using (var restart = new ArchiveStore(root, paths))
            restart.Restores.RecoverRestore();
        Check(!File.Exists(pending) && prior.SequenceEqual(File.ReadAllBytes(menu)) && SaveFiles.Hash(File.ReadAllBytes(target)) == other.Sha);
        IntentFor(other);
        File.Delete(menu);
        Directory.CreateDirectory(menu);
        try
        {
            lib.Restores.RecoverRestore();
            throw new Exception("Blocked menu write accepted");
        }
        catch (IOException) { }
        Check(File.Exists(pending));
        Directory.Delete(menu);
        using (var restart = new ArchiveStore(root, paths))
        {
            restart.Restores.RecoverRestore();
            restart.Restores.RecoverRestore();
        }
        Check(!File.Exists(pending) && prior.SequenceEqual(File.ReadAllBytes(menu)));
        CheckRecycle(lib, root, paths, original, other, Bytes(original), Bytes(other));
        var sub = Directory.CreateDirectory(Path.Combine(paths.Saves, "sub"));
        File.WriteAllText(Path.Combine(sub.FullName, "test.txt"), "extra");
        var backup = lib.Backups.FullBackup();
        Check(File.ReadAllText(Path.Combine(backup, "sub", "test.txt")) == "extra" && File.ReadAllText(Path.Combine(backup, "data00-1.bin")) == "unchanged");
        Check(SaveFiles.Hash(File.ReadAllBytes(Path.Combine(backup, Path.GetFileName(target)))) == other.Sha);
        Check(lib.Backups.FullBackup() != backup);
        Check(lib.List().Count == count - 2);
        var sample = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { { "13", new { description = other.Detail, row = JsonSerializer.Deserialize<JsonElement>(other.Fields), stamp = new DateTime(other.Stamp, DateTimeKind.Utc).ToLocalTime().Ticks.ToString() } } });
        lib.Exec("UPDATE saves SET fields='',detail='',pattern=NULL WHERE id=$0", other.Id);
        File.WriteAllBytes(Path.Combine(paths.Framework, "data", "ONRows0.json"), sample);
        Check(lib.Metadata.Feed());
        Check(lib.List().Single(x => x.Id == other.Id).Pattern == other.Pattern);
        var synthetic = Bytes(other);
        synthetic[^3] ^= 41;
        var eventTime = DateTime.UtcNow.AddMinutes(-4);
        SaveFiles.Write(target, synthetic, eventTime.Ticks);
        lib.Scan();
        var eventPath = Path.Combine(paths.Framework, "data", "ONEvent13.json");
        SaveFiles.Write(eventPath, System.Text.Encoding.UTF8.GetBytes(other.Fields), eventTime.Ticks);
        Check(lib.Metadata.CaptureEvents());
        Check(lib.List().Any(x => x.Sha == SaveFiles.Hash(synthetic) && x.Fields == other.Fields));
        lib.Exec("UPDATE saves SET pattern=NULL WHERE sha=$0", SaveFiles.Hash(synthetic));
        eventTime = eventTime.AddSeconds(-1);
        var obs = new Dictionary<string, int> { { eventTime.ToLocalTime().ToString("MM/dd/yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture), 5 } };
        var feed = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { { "13", new { description = other.Detail, row = JsonSerializer.Deserialize<JsonElement>(other.Fields), stamp = eventTime.ToLocalTime().Ticks.ToString(), observed = obs } } });
        File.WriteAllBytes(Path.Combine(paths.Framework, "data", "ONRows1.json"), feed);
        Check(lib.Metadata.Feed());
        Check(lib.List().Any(x => x.Sha == SaveFiles.Hash(synthetic) && x.Pattern == 5 && x.Detail == other.Detail && x.Source == "Native menu"));
        var mismatch = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { { "13", new { description = other.Detail, row = JsonSerializer.Deserialize<JsonElement>(other.Fields), stamp = eventTime.AddSeconds(1).ToLocalTime().Ticks.ToString(), observed = new Dictionary<string, int> { { eventTime.AddSeconds(1).ToLocalTime().ToString("MM/dd/yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture), 27 } } } } });
        SaveFiles.Write(Path.Combine(paths.Framework, "data", "ONRows1.json"), mismatch, DateTime.UtcNow.AddSeconds(-7).Ticks);
        lib.Metadata.Feed();
        cmd.CommandText = "SELECT count(*) FROM thumbnail_conflicts WHERE expected=5 AND observed=27";
        Check(Convert.ToInt32(cmd.ExecuteScalar()) >= 1 && lib.List().Single(e => e.Sha == SaveFiles.Hash(synthetic)).Pattern == 5);
        lib.Restores.Restore(lib.Restores.Prepare(other));
        // Three rapid overwrites were captured before the event reader ran.
        var dataDir = Path.Combine(paths.Framework, "data");
        var invalid = Path.Combine(dataDir, "ONMeta31.json");
        SaveFiles.Write(invalid, "{\"revision\":2,\"row\":{}}"u8.ToArray(), DateTime.UtcNow.AddMinutes(-3).Ticks);
        Check(!lib.Metadata.CaptureEvents() && lib.Warning.Contains("ONMeta31"));
        var testStart = DateTime.UtcNow.AddSeconds(-40);
        for (int j = 0; j < 3; j++)
        {
            var sampleBytes = Bytes(original);
            sampleBytes[^8] = (byte)(231 + j);
            var instant = testStart.AddMilliseconds(j * 600);
            SaveFiles.Write(target, sampleBytes, instant.Ticks);
            Check(lib.Scan());
            var row = JsonSerializer.Deserialize<JsonElement>(original.Fields);
            var campaign = new
            {
                guid = j == 1 ? Guid.Empty.ToString("N") : Guid.NewGuid().ToString("N"),
                history = string.Join(",", Enumerable.Range(0, row.GetProperty("MainCampaignClearCount").GetInt32()).Select(_ => Guid.NewGuid().ToString("N"))),
                clears = row.GetProperty("MainCampaignClearCount").GetInt32(),
                count = row.GetProperty("SaveCount").GetInt32() + (j == 2 ? 1 : 0),
                difficulty = row.GetProperty("Difficulty").GetInt32()
            };
            var ev = new
            {
                revision = 2,
                sequence = j,
                campaign,
                row,
                detail = j == 0 ? original.Detail : j == 1 ? other.Detail : null
            };
            SaveFiles.Write(Path.Combine(dataDir, $"ONMeta{j:00}.json"), JsonSerializer.SerializeToUtf8Bytes(ev), instant.AddMilliseconds(35).Ticks);
        }
        var finalStamp = testStart.AddMilliseconds(1200).AddSeconds(-1);
        var early = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { { "13", new { description = original.Detail, row = JsonSerializer.Deserialize<JsonElement>(original.Fields), stamp = finalStamp.ToLocalTime().Ticks.ToString() } } });
        SaveFiles.Write(Path.Combine(dataDir, "ONRows0.json"), early);
        Check(!lib.Metadata.Feed());
        Check(lib.Metadata.CaptureEvents());
        Check(!lib.Metadata.CaptureEvents());
        File.Delete(invalid);
        lib.Metadata.CaptureEvents();
        Check(!lib.Warning.Contains("ONMeta31"));
        var captured = lib.List().Where(v => v.Stamp >= testStart.Ticks && v.Stamp <= testStart.AddMilliseconds(1200).Ticks).OrderBy(v => v.Stamp).ToList();
        Check(captured.Count == 3 && captured.All(e => e.Pattern == 21 && e.Source == "Save event" && e.Mode == "PROFESSIONAL"));
        Check(captured[0].Campaign.Length == 32 && captured.Skip(1).All(e => e.Campaign == ""));
        Check(captured[0].Detail == original.Detail && captured.Skip(1).All(e => e.Detail == "" && e.MatchedGoal == "Cross the lake" && e.EventSummary().Contains("Merchant Hideout")));
        {
            var pick = captured[^1];
            var row = JsonSerializer.Deserialize<JsonElement>(pick.Fields);
            int Value(string field) => row.GetProperty(field).GetInt32();
            string id = Guid.NewGuid().ToString("N");
            var campaign = new
            {
                guid = id,
                count = Value("SaveCount"),
                difficulty = Value("Difficulty"),
                clears = Value("MainCampaignClearCount"),
                history = string.Join(",", Enumerable.Range(0, Value("MainCampaignClearCount")).Select(_ => Guid.NewGuid().ToString("N")))
            };
            var report = new
            {
                slot = 13,
                loaded = 13,
                started = id,
                chapter = Value("ChapterID"),
                sha = pick.Sha,
                campaign
            };
            bool Accept(object x) => lib.Metadata.AcceptLoad(JsonSerializer.SerializeToElement(x));
            Check(!Accept(report with
            {
                loaded = 12
            }) && !Accept(report with
            {
                sha = captured[0].Sha
            }));
            Check(!Accept(report with
            {
                started = "wrong"
            }) && !Accept(report with
            {
                chapter = 22300
            }));
            Check(!Accept(report with
            {
                campaign = campaign with
                {
                    count = campaign.count + 1
                }
            }));
            Check(Accept(report) && !Accept(report));
            Check(lib.List().Single(v => v.Id == pick.Id).Campaign == id);
        }
        // Three competing candidates within two seconds must not be linked by time alone.
        Check(!lib.Metadata.Feed());
        var last = Bytes(original);
        last[^7] ^= 87;
        var at = testStart.AddSeconds(20);
        SaveFiles.Write(target, last, at.Ticks);
        Check(lib.Scan());
        var beforeEvent = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { { "13", new { description = original.Detail, row = JsonSerializer.Deserialize<JsonElement>(original.Fields), stamp = at.AddSeconds(-1).ToLocalTime().Ticks.ToString() } } });
        SaveFiles.Write(Path.Combine(dataDir, "ONRows0.json"), beforeEvent, at.Ticks);
        Check(!lib.Metadata.Feed());
        SaveFiles.Write(Path.Combine(dataDir, "ONMeta04.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            revision = 2,
            sequence = 4,
            row = JsonSerializer.Deserialize<JsonElement>(original.Fields)
        }), at.AddMilliseconds(30).Ticks);
        Check(lib.Metadata.CaptureEvents());
        Check(lib.Metadata.Feed());
        Check(lib.List().Single(e => e.Sha == SaveFiles.Hash(last)).Detail == original.Detail);
        lib.Restores.Restore(lib.Restores.Prepare(other));
        // No Chapter 11 save or matching location is needed to resolve this image.
        var novel = Bytes(other);
        novel[^6] ^= 121;
        var future = at.AddSeconds(5);
        SaveFiles.Write(target, novel, future.Ticks);
        Check(lib.Scan());
        var unseen = System.Text.Json.Nodes.JsonNode.Parse(other.Fields)!;
        unseen["ChapterID"] = 24200;
        unseen["SaveSlotProgressNo"] = 2;
        unseen["Stage"] = 98765;
        SaveFiles.Write(Path.Combine(dataDir, "ONMeta05.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            revision = 2,
            sequence = 5,
            row = unseen
        }), future.AddMilliseconds(27).Ticks);
        Check(lib.Metadata.CaptureEvents());
        cmd.CommandText = "SELECT pattern FROM saves WHERE sha='" + SaveFiles.Hash(novel) + "'";
        Check(Convert.ToInt32(cmd.ExecuteScalar()) == 29);
        lib.Restores.Restore(lib.Restores.Prepare(other));
        var auto = Bytes(original);
        auto[^20] ^= 72;
        var autoStamp = DateTime.UtcNow.AddSeconds(-6).Ticks;
        SaveFiles.Write(lib.Name(0), auto, autoStamp);
        Check(lib.Scan());
        var fresh = System.Text.Json.Nodes.JsonNode.Parse(original.Fields)!;
        fresh["SlotIndex"] = 0;
        fresh["MainCampaignClearCount"] = 0;
        fresh["SaveCount"] = 0;
        var freshId = Guid.NewGuid().ToString("N");
        var reportAuto = new
        {
            revision = 2,
            row = fresh,
            campaign = new
            {
                guid = freshId,
                history = "",
                count = 0,
                clears = 0,
                difficulty = fresh["Difficulty"]!.GetValue<int>()
            }
        };
        SaveFiles.Write(Path.Combine(dataDir, "ONMeta06.json"), JsonSerializer.SerializeToUtf8Bytes(reportAuto), autoStamp);
        Check(lib.Metadata.CaptureEvents() && lib.List().Single(e => e.Sha == SaveFiles.Hash(auto)).Origin == freshId);
        var hidden = new MainWindow(lib) { ShowInTaskbar = false, ShowActivated = false, Opacity = 0, WindowState = System.Windows.WindowState.Minimized };
        hidden.StartCapture();
        hidden.Show();
        hidden.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Check(hidden.IsLoaded && hidden.WindowState == System.Windows.WindowState.Minimized);
        int initial = lib.List().Count;
        // Block the dispatcher deliberately, as a worst case for minimized capture.
        Thread.Sleep(300);
        for (int i = 0; i < 25; i++)
        {
            var small = Bytes(other);
            BitConverter.GetBytes(70000 + i).CopyTo(small, small.Length - 16);
            SaveFiles.Write(target, small);
            Thread.Sleep(45);
        }
        Thread.Sleep(400);
        hidden.Close();
        Check(lib.List().Count == initial + 25);
        lib.Restores.Restore(lib.Restores.Prepare(other));
        lib.Backups.Export(Path.Combine(root, "export.sqlite"));
        lib.Exec("UPDATE saves SET fields='{' WHERE id=$0", original.Id);
        Check(lib.List().Single(v => v.Id == original.Id).Fields == "");
        lib.Exec("UPDATE saves SET bytes=zeroblob(50) WHERE id=$0", original.Id);
        try
        {
            lib.Restores.Restore(lib.Restores.Prepare(original));
            throw new Exception("Corruption accepted");
        }
        catch (InvalidDataException) { }
        Check(SaveFiles.Hash(File.ReadAllBytes(target)) == other.Sha);
        var rejected = Path.Combine(root, "corrupt-export.sqlite");
        try
        {
            lib.Backups.Export(rejected);
            throw new Exception("Corrupt export accepted");
        }
        catch (InvalidDataException) { }
        Check(!File.Exists(rejected));
        lib.Exec("UPDATE pictures SET png=zeroblob(20) WHERE pattern=5");
        var w = new MainWindow(lib);
        w.Measure(new System.Windows.Size(1160, 800));
        w.Arrange(new System.Windows.Rect(0, 0, 1160, 800));
        w.UpdateLayout();
        w.Close();
        File.WriteAllText(Path.Combine(app, "test.log"), "PASS " + root);
        return 0;
    }
}
