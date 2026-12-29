using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace RE4RSaveManager.Tests;

static class SyntheticArchive
{
    public static void Seed(SqliteCommand cmd)
    {
        // Structurally plausible test buffers only. Never use these in the game.
        Add(3, 21300, 1, 419, "Merchant Hideout", "Cross the lake", 21);
        Add(6, 22300, 0, 507, "Gorge", "Escape from the village", 5);
        void Add(int chapter, int code, int progress, int count, string place, string goal, int pattern)
        {
            byte[] b = new byte[4796];
            "DSSS"u8.CopyTo(b);
            b[5] = (byte)chapter;
            string detail = $"Game Mode: PROFESSIONAL\nTimes Saved: {count}\n12:34:56\nCHAPTER {chapter}\nArea: {place}\nGoal: {goal}\nNumber of Playthroughs: 3\nLanguage: English";
            string fields = JsonSerializer.Serialize(new
            {
                SlotIndex = 13,
                ChapterID = code,
                Difficulty = 40,
                SaveCount = count,
                MainCampaignClearCount = 2,
                Stage = 1,
                Purpose = 1,
                SaveSlotProgressNo = progress,
                LastSaveGimmickCotextID = 1,
                JustChapterCleared = false,
                JustMainCampaignCleared = false
            });
            cmd.Parameters.Clear();
            cmd.CommandText = "INSERT INTO saves(slot,sha,stamp,bytes,detail,fields,pattern) VALUES(13,$sha,$time,$b,$detail,$fields,$pattern)";
            cmd.Parameters.AddWithValue("$sha", SaveFiles.Hash(b));
            cmd.Parameters.AddWithValue("$time", DateTime.UtcNow.AddDays(-10 + chapter).Ticks);
            cmd.Parameters.AddWithValue("$b", b);
            cmd.Parameters.AddWithValue("$detail", detail);
            cmd.Parameters.AddWithValue("$fields", fields);
            cmd.Parameters.AddWithValue("$pattern", pattern);
            cmd.ExecuteNonQuery();
        }
    }
}
