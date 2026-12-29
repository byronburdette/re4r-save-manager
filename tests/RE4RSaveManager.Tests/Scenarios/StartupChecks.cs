using System.IO;
using System.Text.Json;

namespace RE4RSaveManager.Tests;

static partial class Checks
{
    static void StartupChecks(ArchiveStore lib, Paths paths, Entry original, byte[] bytes)
    {
        string data = Path.Combine(paths.Framework, "data");
        long tick = DateTime.UtcNow.AddSeconds(-4).Ticks;
        void Send(string file, object report) => SaveFiles.Write(Path.Combine(data, file), JsonSerializer.SerializeToUtf8Bytes(report), tick += 10000);
        void Require(bool test, string reason)
        {
            if (!test)
                throw new Exception("Startup recovery: " + reason);
        }
        var prior = JsonSerializer.Deserialize<JsonElement>(original.Fields);
        var target = lib.Name(13);
        SaveFiles.Write(target, bytes, original.Stamp);
        lib.Capture.Scan(true);
        lib.Exec("DELETE FROM save_campaign WHERE save_id=$0", original.Id);
        var session = "isolated";
        var info = new
        {
            row = prior,
            restored = false
        };
        Send("RE4RStartup.json", new
        {
            session,
            slots = new
            {
                s13 = info
            }
        });
        lib.Metadata.CaptureStartup();
        var job = JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(Path.Combine(data, "RE4RMissing.json")));
        var ticket = job.GetProperty("ticket").GetString();
        Require(job.GetProperty("slots").GetProperty("s13").GetString() == original.Sha, "job");
        var id = Guid.NewGuid().ToString("N");
        var ancestor = Guid.NewGuid().ToString("N");
        var campaign = new
        {
            count = 419,
            difficulty = 40,
            clears = 2,
            guid = id,
            history = ancestor + "," + id
        };
        var result = new
        {
            session,
            ticket,
            sha = original.Sha,
            slot = 13,
            completed = true,
            campaign
        };
        Send("RE4RRecovered13.json", result with
        {
            ticket = "expired"
        });
        Require(!lib.Metadata.CaptureStartup(), "old ticket");
        Send("RE4RRecovered13.json", result);
        Require(!lib.Metadata.CaptureStartup(), "ordinary self link");
        void Restart()
        {
            Send("RE4RStartup.json", new
            {
                session,
                slots = new
                {
                    s13 = info
                }
            });
            lib.Metadata.CaptureStartup();
        }
        var completed = original.Fields.Replace("\"JustMainCampaignCleared\":false", "\"JustMainCampaignCleared\":true");
        Require(completed != original.Fields, "clear fixture");
        lib.Exec("UPDATE saves SET fields=$0 WHERE id=$1", completed, original.Id);
        Restart();
        string Ticket() => JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(Path.Combine(data, "RE4RMissing.json"))).GetProperty("ticket").GetString()!;
        Send("RE4RRecovered13.json", result with
        {
            ticket = Ticket()
        });
        SaveFiles.Write(target, bytes, original.Stamp + 100);
        Require(!lib.Metadata.CaptureStartup(), "changed timestamp");
        SaveFiles.Write(target, bytes, original.Stamp);
        Restart();
        Send("RE4RRecovered13.json", result with
        {
            ticket = Ticket()
        });
        Require(lib.Metadata.CaptureStartup(), "completed campaign");
        var linked = lib.List().Single(s => s.Id == original.Id);
        Require(linked.Campaign == id && linked.History == ancestor, "completed chain");
        Restart();
        Require(!JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(Path.Combine(data, "RE4RMissing.json"))).GetProperty("slots").TryGetProperty("s13", out _), "already known");
        lib.Exec("UPDATE saves SET fields='' WHERE id=$0", original.Id);
        var stale = JsonSerializer.Deserialize<JsonElement>(original.Fields.Replace("\"SaveCount\":419", "\"SaveCount\":420"));
        Send("RE4RStartup.json", new
        {
            session,
            slots = new
            {
                s13 = new
                {
                    row = stale,
                    restored = false
                }
            }
        });
        Require(!lib.Metadata.CaptureStartup() && lib.List().Single(s => s.Id == original.Id).Fields == "", "stale menu row");
        // Exercise the normal save journal independently of the startup reader.
        var clear = System.Text.Json.Nodes.JsonNode.Parse(completed)!;
        clear["SlotIndex"] = 1;
        clear["ChapterID"] = 25400;
        clear["MainCampaignClearCount"] = 1;
        var saved = (byte[])bytes.Clone();
        saved[^15] ^= 73;
        SaveFiles.Write(lib.Name(1), saved, tick + 10000);
        lib.Capture.Scan(true);
        string firstId = Guid.NewGuid().ToString("N");
        Send("RE4RMeta01.json", new
        {
            revision = 2,
            row = clear,
            campaign = campaign with
            {
                clears = 1,
                history = firstId,
                guid = firstId
            }
        });
        Require(lib.Metadata.CaptureEvents(), "completed save journal");
        var first = lib.List().Single(x => x.Slot == 1);
        Require(first.Campaign == firstId && first.History == "" && first.Pattern == 16, "first clear");
    }
}
