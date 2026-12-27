using System.Text.Json;

// Main Story only. Measured by setChapterImage on this installation.
// Research/ThumbnailTrial/Result.json records both starting-texture checks.
// Normal and chapter-clear returned identical IDs. Zero is a real pattern.
static class ThumbnailMap{
 public static int? Resolve(JsonElement row){
  if(!row.TryGetProperty("ChapterID",out var ch)||!ch.TryGetInt32(out int chapter)||
     !row.TryGetProperty("SaveSlotProgressNo",out var p)||!p.TryGetInt32(out int progress)||
     !row.TryGetProperty("JustMainCampaignCleared",out var clear))return null;
  return Resolve(chapter,progress,clear.GetBoolean());
 }
 public static int? Resolve(int chapter,int progress,bool complete){
  if(complete)return chapter==25400&&progress==0?16:null;
  return chapter switch {
   21100 => progress switch { 0 => 17, 1 => 0, 2 => 0, _ => null },
   21200 => progress switch { 0 => 18, 1 => 1, 2 => 19, _ => null },
   21300 => progress switch { 0 => 20, 1 => 21, 2 => 2, _ => null },
   22100 => progress switch { 0 => 3, 1 => 22, 2 => 0, _ => null },
   22200 => progress switch { 0 => 4, 1 => 0, 2 => 0, _ => null },
   22300 => progress switch { 0 => 5, 1 => 0, 2 => 0, _ => null },
   23100 => progress switch { 0 => 6, 1 => 23, 2 => 0, _ => null },
   23200 => progress switch { 0 => 24, 1 => 7, 2 => 0, _ => null },
   23300 => progress switch { 0 => 8, 1 => 25, 2 => 26, _ => null },
   24100 => progress switch { 0 => 9, 1 => 27, 2 => 0, _ => null },
   24200 => progress switch { 0 => 28, 1 => 10, 2 => 29, _ => null },
   24300 => progress switch { 0 => 11, 1 => 0, 2 => 0, _ => null },
   25100 => progress switch { 0 => 30, 1 => 12, 2 => 0, _ => null },
   25200 => progress switch { 0 => 13, 1 => 31, 2 => 0, _ => null },
   25300 => progress switch { 0 => 14, 1 => 0, 2 => 0, _ => null },
   25400 => progress switch { 0 => 15, 1 => 0, 2 => 0, _ => null },
   _=>null
  };
 }
}
