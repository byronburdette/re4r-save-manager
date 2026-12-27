using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

static class Bootstrap{
 public static void Create(string app,string root,bool fixture){
  var target=Path.Combine(root,"Archive.sqlite");
  if(File.Exists(target))throw new IOException("Archive.sqlite already exists");
  var temp=target+"."+Guid.NewGuid()+".tmp";
  try{
   using(var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=temp,Pooling=false}.ToString())){
    db.Open();
    using var cmd=db.CreateCommand();
    cmd.CommandText=File.ReadAllText(Path.Combine(app,"schema.sql"));cmd.ExecuteNonQuery();
    if(fixture){
     // Structurally plausible test buffers only. Never use these in the game.
     Add(3,21300,1,419,"Merchant Hideout","Cross the lake",21);
     Add(6,22300,0,507,"Gorge","Escape from the village",5);
     void Add(int chapter,int code,int progress,int count,string place,string goal,int pattern){
      byte[] b=new byte[4796];"DSSS"u8.CopyTo(b);b[5]=(byte)chapter;
      string detail=$"CHAPTER {chapter}\nGame Mode: PROFESSIONAL\nArea: {place}\nGoal: {goal}\nTimes Saved: {count}\nNumber of Playthroughs: 3";
      string fields=JsonSerializer.Serialize(new{SlotIndex=13,ChapterID=code,Difficulty=40,SaveCount=count,MainCampaignClearCount=2,
       Stage=1,Purpose=1,SaveSlotProgressNo=progress,LastSaveGimmickCotextID=1,JustChapterCleared=false,JustMainCampaignCleared=false});
      cmd.Parameters.Clear();
      cmd.CommandText="INSERT INTO saves(slot,sha,stamp,bytes,detail,fields,pattern) VALUES(13,$sha,$time,$b,$detail,$fields,$pattern)";
      cmd.Parameters.AddWithValue("$sha",Library.Hash(b));cmd.Parameters.AddWithValue("$time",DateTime.UtcNow.AddDays(-10+chapter).Ticks);
      cmd.Parameters.AddWithValue("$b",b);cmd.Parameters.AddWithValue("$detail",detail);
      cmd.Parameters.AddWithValue("$fields",fields);cmd.Parameters.AddWithValue("$pattern",pattern);cmd.ExecuteNonQuery();
     }
    }else{
     for(int i=0;i<32;i++){
      var path=Path.Combine(app,"Pictures",$"{i:00}.png");
      if(!File.Exists(path))continue;
      var png=File.ReadAllBytes(path);
      cmd.Parameters.Clear();
      cmd.CommandText="INSERT INTO pictures VALUES($i,$png,$sha)";
      cmd.Parameters.AddWithValue("$i",i);cmd.Parameters.AddWithValue("$png",png);
      cmd.Parameters.AddWithValue("$sha",Library.Hash(png));cmd.ExecuteNonQuery();
     }
    }
   }
   File.Move(temp,target);
  }finally{File.Delete(temp);}
 }
}
