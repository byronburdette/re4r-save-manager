using System.IO;
using System.Text.Json;
using Xunit;

namespace RE4RSaveManager.Tests;

public class MetadataTests : IDisposable
{
    readonly TestWorkspace workspace = new();
    readonly ArchiveStore store;
    readonly Entry sample;
    readonly long tick = DateTime.UtcNow.AddMinutes(-2).Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond;

    public MetadataTests()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        var root = workspace.Root;
        Directory.CreateDirectory(Path.Combine(root, "data"));
        Bootstrap.Create(root, SyntheticArchive.Seed);
        store = new ArchiveStore(root, new Paths(root, root));
        sample = store.List().First();
    }

    void Capture(byte marker, long when)
    {
        var bytes = store.Fetch(sample.Slot, sample.Sha);
        bytes[^1] = marker;
        SaveFiles.Write(store.Name(sample.Slot), bytes, when);
        Assert.True(store.Capture.Scan(true));
    }

    object Report(long when) => new
    {
        description = sample.Detail,
        detail = sample.Detail,
        restored = false,
        row = JsonSerializer.Deserialize<JsonElement>(sample.Fields),
        stamp = new DateTime(when, DateTimeKind.Utc).ToLocalTime().Ticks.ToString()
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SameSecondCollisionCannotPopulateCurrentVersion(bool startup)
    {
        Capture(1, tick);
        Capture(2, tick + 700 * TimeSpan.TicksPerMillisecond);
        var report = Report(tick);
        if (startup)
        {
            SaveFiles.Write(store.Data("RE4RStartup.json"), JsonSerializer.SerializeToUtf8Bytes(
                new
                {
                    session = "test",
                    slots = new
                    {
                        s13 = report
                    }
                }), tick + TimeSpan.TicksPerSecond);
            Assert.False(store.Metadata.CaptureStartup());
        }
        else
        {
            SaveFiles.Write(store.Data("RE4RRows0.json"), JsonSerializer.SerializeToUtf8Bytes(
                new Dictionary<int, object> { [sample.Slot] = report }));
            Assert.False(store.Metadata.Feed());
        }
        Assert.All(store.List().Where(e => e.Stamp >= tick), e => Assert.Empty(e.Fields));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BrokenLoadReportDoesNotBlockMenuOrStartup(bool locked)
    {
        Capture(1, tick);
        SaveFiles.Write(store.Data("RE4RLoadedSave.json"), "{"u8.ToArray(), tick);
        SaveFiles.Write(store.Data("RE4RRows0.json"), JsonSerializer.SerializeToUtf8Bytes(
            new Dictionary<int, object> { [sample.Slot] = Report(tick) }));
        SaveFiles.Write(store.Data("RE4RStartup.json"), JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                session = "test",
                slots = new
                {
                }
            }), tick + TimeSpan.TicksPerSecond);
        using (locked ? File.Open(store.Data("RE4RLoadedSave.json"), FileMode.Open, FileAccess.Read, FileShare.None) : null)
            Assert.True(store.Metadata.ProcessReports());
        Assert.Contains("RE4RLoadedSave", store.Warning);
        Assert.True(File.Exists(store.Data("RE4RMissing.json")));
        File.Delete(store.Data("RE4RLoadedSave.json"));
        store.Metadata.ProcessReports();
        Assert.Empty(store.Warning);
    }

    [Theory]
    [InlineData(3, 9, 7, 1)]
    [InlineData(11, 2, 6, -1)]
    public void TransitionUsesTheActualOffsetOnEitherSide(int month, int day, int hour, int shift)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        var boundary = new DateTime(2025, month, day, hour, 0, 0, DateTimeKind.Utc);
        var stamp = NativeTime.For(boundary.AddSeconds(-1).Ticks, boundary, zone);
        Assert.Equal(shift * 3600, stamp.Session - stamp.Saved);
        Assert.Equal(0, stamp.Delta(stamp.Session * TimeSpan.TicksPerSecond));
        Assert.Equal(0, stamp.Delta(stamp.Saved * TimeSpan.TicksPerSecond));
    }

    [Theory]
    [InlineData(1, 7)]
    [InlineData(7, 1)]
    public void NativeTimeAcceptsOnlySaveAndSessionOffsets(int saved, int launched)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        var utc = new DateTime(2025, saved, 15, 12, 0, 0, DateTimeKind.Utc);
        var session = new DateTime(2025, launched, 15, 12, 0, 0, DateTimeKind.Utc);
        var time = NativeTime.For(utc.Ticks, session, zone);
        long local = utc.AddHours(saved == 1 ? -5 : -4).Ticks;
        long alternate = utc.AddHours(launched == 1 ? -5 : -4).Ticks;
        Assert.Equal(0, time.Delta(local));
        Assert.Equal(0, time.Delta(alternate));
        Assert.Equal(1, time.Delta(alternate - TimeSpan.TicksPerSecond));
        Assert.Null(time.Delta(utc.Ticks));
        Assert.Null(time.Delta(local + TimeSpan.TicksPerSecond));
    }

    [Fact]
    public void ReorderedJournalEventsKeepDistinctVersionsAndRejectConflictingReplay()
    {
        var older = store.List().Last();
        Capture(1, tick);
        var second = tick + 700 * TimeSpan.TicksPerMillisecond;
        Capture(2, second);
        void Send(string name, Entry entry, long stamp)
        {
            var report = new
            {
                revision = 2,
                row = JsonSerializer.Deserialize<JsonElement>(entry.Fields),
                detail = entry.Detail
            };
            SaveFiles.Write(store.Data(name), JsonSerializer.SerializeToUtf8Bytes(report), stamp);
        }
        Send("RE4RMeta01.json", sample, second);
        Assert.True(store.Metadata.CaptureEvents());
        Send("RE4RMeta00.json", older, tick);
        Assert.True(store.Metadata.CaptureEvents());
        Send("RE4RMeta02.json", sample, tick + 1);
        Assert.False(store.Metadata.CaptureEvents());
        Assert.Equal(older.Detail, store.List().Single(e => e.Stamp == tick).Detail);
        Assert.Equal(sample.Detail, store.List().Single(e => e.Stamp == second).Detail);
    }

    [Fact]
    public void BadRecoveryFileDoesNotBlockAnotherSlot()
    {
        Capture(1, tick);
        SaveFiles.Write(store.Name(14), store.Fetch(sample.Slot, sample.Sha), tick);
        store.Capture.Scan(true);
        SaveFiles.Write(store.Data("RE4RStartup.json"), JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                session = "run",
                slots = new
                {
                }
            }), tick);
        store.Metadata.CaptureStartup();
        var ticket = JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(store.Data("RE4RMissing.json")))
            .GetProperty("ticket").GetString();
        var guid = Guid.NewGuid().ToString("N");
        SaveFiles.Write(store.Data("RE4RRecovered13.json"), "{"u8.ToArray(), tick);
        SaveFiles.Write(store.Data("RE4RRecovered14.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            session = "run",
            ticket,
            slot = 14,
            completed = true,
            sha = sample.Sha,
            campaign = new
            {
                count = 1,
                clears = 0,
                difficulty = 40,
                guid,
                history = ""
            }
        }), tick);
        Assert.True(store.Metadata.CaptureStartup());
        Assert.Equal(guid, store.List().Single(e => e.Slot == 14).Campaign);
        Assert.Contains("RE4RRecovered13", store.Warning);
        File.Delete(store.Data("RE4RRecovered13.json"));
        store.Metadata.CaptureStartup();
        Assert.Empty(store.Warning);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EarlyRestoredMenuTimeRequiresMatchingLiveBytes(bool intact)
    {
        var bytes = store.Fetch(sample.Slot, sample.Sha);
        SaveFiles.Write(store.Name(sample.Slot), bytes, sample.Stamp);
        store.Capture.Scan(true);
        var local = NativeTime.For(sample.Stamp, DateTime.UtcNow);
        SaveFiles.Write(store.Data("RE4RRestore13.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            slot = sample.Slot,
            stamp = local.Saved.ToString(),
            detail = sample.Detail,
            row = JsonSerializer.Deserialize<JsonElement>(sample.Fields)
        }));
        if (!intact)
        {
            bytes[^1] ^= 42;
            SaveFiles.Write(store.Name(sample.Slot), bytes, sample.Stamp);
        }
        var item = new
        {
            restored = true,
            detail = sample.Detail,
            stamp = ((local.Saved - 1) * TimeSpan.TicksPerSecond).ToString()
        };
        SaveFiles.Write(store.Data("RE4RStartup.json"), JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                session = "run",
                slots = new
                {
                    s13 = item
                }
            }), tick);
        store.Metadata.CaptureStartup();
        var response = JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(store.Data("RE4RMissing.json")));
        Assert.Equal(intact, response.GetProperty("confirmed").TryGetProperty("s13", out var proof));
        if (intact)
            Assert.Equal(sample.Sha, proof.GetProperty("sha").GetString());
    }

    public void Dispose()
    {
        store.Dispose();
        workspace.Dispose();
    }
}
