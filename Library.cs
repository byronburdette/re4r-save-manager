using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

record Paths(string Saves,string Framework);
record Entry(long Id,int Slot,string Sha,long Stamp,string Detail,string Fields,int? Pattern,string Source,string Label,bool Star){
 public int? LoadedCount {get;init;}
 public string Campaign {get;init;}="";
 public string History {get;init;}="";
 public string OriginName {get;init;}="";
 public string CustomName {get;init;}="";
 public int CampaignRound=>History.Length==0?1:History.Count(c=>c==',')+2;
 public string Origin=>History.Length==0?Campaign:History.Split(',')[0];
 public string CampaignTitle=>Campaign==""?"Unclassified":CustomName!=""?CustomName:"Campaign "+Campaign[..8];
 public string Tags {get;init;}="";
 public string Notes {get;init;}="";
 public string? MatchedGoal {get;init;}
 public string? MatchedMode {get;init;}
 public string Mode=>Part("Game Mode:") is {Length:>0} m?m:MatchedMode??"";
 public string EventSummary(){
  if(Fields=="")return Summary+"\n"+Date+"\nMenu details pending";
  var r=JsonSerializer.Deserialize<JsonElement>(Fields);
  return string.Join("\n",new[]{Summary,Place,MatchedGoal,
   $"Times saved   {r.GetProperty("SaveCount")}",$"Playthrough   {r.GetProperty("MainCampaignClearCount").GetInt32()+1}",Date,
   "Full menu description pending"}.Where(t=>!string.IsNullOrEmpty(t)));
 }
 public string? MatchedPlace {get;init;}
 public string? MatchedChapter {get;init;}
 public string Part(string start)=>Detail.Split('\n').FirstOrDefault(x=>x.StartsWith(start))?[start.Length..].Trim()??"";
 public string Place=>Part("Area:") is {Length:>0} area?area:Detail.Contains("CHAPTER 16")?"Chapter 16": MatchedPlace??"Location pending";
 public string Title=>Label.Length>0?Label:Place;
 public string Chapter=>Part("CHAPTER ") is {Length:>0} n?"Chapter "+n:MatchedChapter??"";
 public string SlotName=>Slot==0?"Autosave":$"Slot {Slot:00}";
 public string Date=>new DateTime(Stamp,DateTimeKind.Utc).ToLocalTime().ToString("MMM d, yyyy    HH:mm:ss");
 public string Summary=>string.Join("   /   ",new[]{SlotName,Chapter,Mode}.Where(x=>x!=""));
 public string Search=>$"{Label} {Summary} {Place} {MatchedGoal} {Detail} {Date} {Sha} Slot {Slot}";
}
sealed partial class Library:IDisposable{
 readonly SqliteConnection db;
 readonly Paths paths;
 public readonly string Root;
 public string Plugin=>Path.Combine(paths.Framework,"autorun","ONArchive.lua");
 string Data(string file)=>Path.Combine(paths.Framework,"data",file);
 public string Name(int n)=>Path.Combine(paths.Saves,n switch{0=>"data000.bin",>=1 and <=20=>$"data{n:000}Slot.bin",_=>throw new InvalidDataException()});
 public static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
 public static void Closed(){
  var ps=Process.GetProcessesByName("re4");foreach(var p in ps)p.Dispose();
  if(ps.Length>0)throw new IOException("Close RE4R first.");
 }
 public Library(string root,Paths config){
  Root=root;paths=config;
  if(!Directory.Exists(paths.Saves))throw new DirectoryNotFoundException(paths.Saves);
  db=Open(Path.Combine(root,"Archive.sqlite"));EnsureCampaigns();Exec("CREATE TABLE IF NOT EXISTS thumbnail_conflicts(chapter INTEGER,progress INTEGER,complete INTEGER,expected INTEGER,observed INTEGER,PRIMARY KEY(chapter,progress,complete,expected,observed));");Exec("CREATE TABLE IF NOT EXISTS recycled(save_id INTEGER PRIMARY KEY REFERENCES saves(id),deleted_at INTEGER NOT NULL);");Exec("CREATE TABLE IF NOT EXISTS annotations(save_id INTEGER PRIMARY KEY REFERENCES saves(id), tags TEXT NOT NULL, notes TEXT NOT NULL)");Exec("PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; CREATE INDEX IF NOT EXISTS slot_time ON saves(slot,stamp); CREATE INDEX IF NOT EXISTS cards ON saves(stamp DESC,id DESC,slot,sha,detail,fields,pattern,source,label,star)");
 }
 static SqliteConnection Open(string f){
  var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=f,Pooling=false,Mode=SqliteOpenMode.ReadWrite}.ToString());
  c.Open();return c;
 }
 public void Dispose()=>db.Dispose();
 SqliteCommand Cmd(string sql,params object?[] a){
  var c=db.CreateCommand();c.CommandText=sql;
  for(int i=0;i<a.Length;i++)c.Parameters.AddWithValue("$"+i,a[i]??DBNull.Value);
  return c;
 }
 public void Exec(string sql,params object?[] a){using var c=Cmd(sql,a);c.ExecuteNonQuery();}
 public void Annotate(long id,string label,string tags,string notes,Entry? prior=null,string? campaign=null,string? origin=null){
  using var tx=db.BeginTransaction();
  using var c=Cmd("UPDATE saves SET label=$0 WHERE id=$1",label,id);c.Transaction=tx;
  if(c.ExecuteNonQuery()!=1)throw new InvalidDataException("Version unavailable");
  using var a=Cmd("INSERT OR REPLACE INTO annotations(save_id,tags,notes) VALUES($0,$1,$2)",id,tags,notes);
  a.Transaction=tx;a.ExecuteNonQuery();
  if(prior!=null&&prior.Campaign!=""){
   if(campaign!=null&&campaign!=prior.CustomName)SaveName(tx,false,prior.Campaign,campaign);
   if(origin!=null&&origin!=prior.OriginName)SaveName(tx,true,prior.Origin,origin);
  }
  tx.Commit();
 }
 public List<Entry> List(bool bin=false){
  using var c=Cmd("SELECT id,slot,sha,stamp,detail,fields,pattern,source,label,star, tags, notes, sc.guid, sc.history, cn.name, roots.name,lf.chapter,lf.save_count,lf.difficulty FROM saves INDEXED BY cards LEFT JOIN loaded_facts lf ON lf.save_id=saves.id LEFT JOIN annotations ON annotations.save_id=saves.id LEFT JOIN save_campaign sc ON sc.save_id=saves.id LEFT JOIN campaign_names cn ON cn.guid=sc.guid LEFT JOIN origin_names roots ON roots.guid=CASE WHEN sc.history='' THEN sc.guid ELSE substr(sc.history,1,32) END LEFT JOIN recycled b ON b.save_id=saves.id "+(bin?"WHERE b.save_id IS NOT NULL ORDER BY b.deleted_at DESC,id DESC":"WHERE b.save_id IS NULL ORDER BY stamp DESC,id DESC"));
  using var r=c.ExecuteReader();var rows=new List<Entry>();
  while(r.Read()){
   bool recovered=!r.IsDBNull(16)&&r.GetString(4)==""&&r.GetString(5)==""&&!r.IsDBNull(12);
   int number=recovered?Array.IndexOf(new[]{21100,21200,21300,22100,22200,22300,23100,23200,23300,24100,24200,24300,25100,25200,25300,25400},r.GetInt32(16))+1:0;
   rows.Add(new(r.GetInt64(0),r.GetInt32(1),r.GetString(2),r.GetInt64(3),r.GetString(4),r.GetString(5),r.IsDBNull(6)?null:r.GetInt32(6),r.GetString(7),r.GetString(8),r.GetBoolean(9)){
    LoadedCount=recovered?r.GetInt32(17):null,MatchedChapter=number>0?"Chapter "+number:null,
    MatchedMode=recovered&&r.GetInt32(18)==40?"PROFESSIONAL":null,
    Campaign=r.IsDBNull(12)?"":r.GetString(12),History=r.IsDBNull(13)?"":r.GetString(13),OriginName=r.IsDBNull(15)?"":r.GetString(15),CustomName=r.IsDBNull(14)?"":r.GetString(14),Tags=r.IsDBNull(10)?"":r.GetString(10),Notes=r.IsDBNull(11)?"":r.GetString(11)});
  }
  r.Close();
  // Older libraries may have fields but no stored thumbnail.
  for(int i=0;i<rows.Count;i++){
   var e=rows[i];
   if(e.Fields=="")continue;
   if(!TryFields(e.Fields,e.Slot,out var parsed)){rows[i]=e with{Fields=""};continue;}
   if(ThumbnailMap.Resolve(parsed) is int id&&id!=e.Pattern)
    rows[i]=e with{Pattern=id};
  }
  // Derive only evidence-backed display values. Keep the exact file description separate.
  if(!rows.Any(e=>e.Detail==""&&e.Fields!=""))return rows;
  var places=new Dictionary<string,HashSet<(string place,string chapter,string goal)>>();
  var modes=new Dictionary<int,HashSet<string>>();
  foreach(var e in rows.Where(e=>e.Fields!=""&&e.Detail!="").DistinctBy(e=>(e.Fields,e.Detail))){
   var row=JsonSerializer.Deserialize<JsonElement>(e.Fields);
   int id=row.GetProperty("Difficulty").GetInt32();
   if(!modes.TryGetValue(id,out var names))modes[id]=names=new();
   if(e.Mode!="")names.Add(e.Mode);
   if(e.Part("Area:")=="")continue;
   string key=Signature(row);
   if(!places.TryGetValue(key,out var choices))places[key]=choices=new();
   choices.Add((e.Place,e.Chapter,e.Part("Goal:")));
  }
  for(int i=0;i<rows.Count;i++){
   var e=rows[i];if(e.Fields==""||e.Detail!="")continue;
   var row=JsonSerializer.Deserialize<JsonElement>(e.Fields);
   if(places.TryGetValue(Signature(row),out var choices)&&choices.Count==1){
    var choice=choices.First();
    e=e with{MatchedPlace=choice.place,MatchedChapter=choice.chapter,MatchedGoal=choice.goal};
   }
   if(modes.TryGetValue(row.GetProperty("Difficulty").GetInt32(),out var names)&&names.Count==1)e=e with{MatchedMode=names.First()};
   rows[i]=e;
  }
  return rows;
 }
 public byte[] Picture(int n){
  using var c=Cmd("SELECT png,sha FROM pictures WHERE pattern=$0",n);using var r=c.ExecuteReader();
  if(!r.Read()||Hash((byte[])r[0])!=r.GetString(1))throw new InvalidDataException("Image verification failed");
  return (byte[])r[0];
 }
 static void Validate(byte[] b){
  // All observed PC slot payloads have 156 bytes plus complete 4640-byte blocks.
  if(b.Length<4796||b.Length%4640!=156||b.Length>134217728||!b.AsSpan(0,4).SequenceEqual("DSSS"u8))throw new InvalidDataException("Unexpected save format");
 }
 byte[] Fetch(int slot,string sha){
  using var c=Cmd("SELECT bytes FROM saves WHERE slot=$0 AND sha=$1",slot,sha);
  var b=(byte[]?)c.ExecuteScalar()??throw new InvalidDataException("Missing save");
  Validate(b);if(Hash(b)!=sha)throw new InvalidDataException("Save checksum mismatch");return b;
 }
 static (long stamp,byte[] bytes) Read(string file,bool exclusive){
  var stamp=File.GetLastWriteTimeUtc(file).Ticks;
  using var s=new FileStream(file,FileMode.Open,FileAccess.Read,exclusive?FileShare.Read:FileShare.ReadWrite|FileShare.Delete);
  if(s.Length>134217728)throw new InvalidDataException();
  var b=new byte[s.Length];s.ReadExactly(b);
  if(s.Length!=b.Length||File.GetLastWriteTimeUtc(file).Ticks!=stamp)throw new IOException("Save in progress");
  Validate(b);return(stamp,b);
 }
 bool Put(int slot,long stamp,byte[] b,string sha){
  using var c=Cmd("INSERT OR IGNORE INTO saves(slot,stamp,bytes,sha) VALUES($0,$1,$2,$3)",slot,stamp,b,sha);
  return c.ExecuteNonQuery()==1;
 }
 readonly Dictionary<int,(long,long)> seen=new();
 readonly Dictionary<int,(long stamp,string sha)> current=new();
 public bool Live(Entry e)=>current.TryGetValue(e.Slot,out var pair)&&pair.sha==e.Sha;
 readonly Dictionary<int,string> issues=new();
 public string Warning=>string.Join(" • ",issues.Values.Distinct().Take(3));
 public bool Scan(bool force=false){
  bool changed=false;
  for(int i=0;i<=20;i++)changed|=ScanSlot(i,force);
  return changed;
 }
 bool ScanSlot(int i,bool force){
  try{
   var f=new FileInfo(Name(i));
   if(!f.Exists){seen.Remove(i);issues.Remove(i);return current.Remove(i);}
   var key=(f.LastWriteTimeUtc.Ticks,f.Length);
   if(!force&&seen.GetValueOrDefault(i)==key)return false;
   var (t,b)=Read(f.FullName,false);
   var h=Hash(b);
   var second=Read(f.FullName,false);
   if(second.stamp!=t||!second.bytes.AsSpan().SequenceEqual(b))throw new IOException("Save in progress");
   var changed=current.GetValueOrDefault(i)!=(t,h);
   // Two reads can agree while the game is paused halfway through a write.
   // Probe only at commit time, releasing the handle before any database work.
   if(changed){
    using var probe=File.OpenHandle(f.FullName,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
    if(RandomAccess.GetLength(probe)!=b.Length||File.GetLastWriteTimeUtc(probe).Ticks!=t)
     throw new IOException("Save still changing");
   }
   if(changed){
    if(!Put(i,t,b,h))Fetch(i,h);
    // If this version has returned to disk, put it back in the main library.
    Exec("DELETE FROM recycled WHERE save_id=(SELECT id FROM saves WHERE slot=$0 AND sha=$1)",i,h);
    current[i]=(t,h);
   }
   seen[i]=(t,b.Length);issues.Remove(i);
   return changed;
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException or InvalidDataException or SqliteException){
   seen.Remove(i);issues[i]=$"Slot {i} • capture retrying • {e.Message}";
   return current.Remove(i);
  }
 }
 public static void Write(string path,byte[] b,long? stamp=null,Action? check=null,bool replace=true){
  var temp=path+"."+Guid.NewGuid()+".tmp";
  try{
   using(var s=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){s.Write(b);s.Flush(true);}
   if(stamp.HasValue)File.SetLastWriteTimeUtc(temp,new(stamp.Value,DateTimeKind.Utc));
   if(!File.ReadAllBytes(temp).AsSpan().SequenceEqual(b))throw new IOException("Staged write mismatch");
   // A Windows reader can briefly prevent a replacement. Revalidate the
   // destination on every attempt so a stale restore can never be retried blindly.
   for(int attempt=0;;attempt++){
    check?.Invoke();
    try{File.Move(temp,path,replace);break;}
    catch(Exception ex)when(replace&&attempt<4&&ex is IOException or UnauthorizedAccessException
     &&(ex.HResult&0xffff) is 5 or 32 or 33&&File.Exists(temp)&&File.Exists(path)){
     Thread.Sleep(5<<attempt);
    }
   }
  }finally{File.Delete(temp);}
 }
 public void Install(){
  Closed();var b=File.ReadAllBytes(Path.Combine(Root,"Observer.lua"));
  if(File.Exists(Plugin)){if(!File.ReadAllBytes(Plugin).SequenceEqual(b))throw new IOException("Different ONArchive.lua already installed");return;}
  Write(Plugin,b,replace:false);
 }
 public void Export(string path){
  if(File.Exists(path))throw new IOException("Choose a new filename.");
  var temp=path+"."+Guid.NewGuid()+".tmp";
  try{
   using(File.Create(temp)){}
   using(var copy=Open(temp)){
    db.BackupDatabase(copy);
    using var c=copy.CreateCommand();c.CommandText="PRAGMA journal_mode=DELETE";c.ExecuteScalar();c.CommandText="PRAGMA integrity_check";
    if((string?)c.ExecuteScalar()!="ok")throw new InvalidDataException("SQLite verification failed");
    c.CommandText="SELECT sha,bytes FROM saves UNION ALL SELECT sha,png FROM pictures";
    using var r=c.ExecuteReader();while(r.Read())if(Hash((byte[])r[1])!=r.GetString(0))throw new InvalidDataException("Backup checksum mismatch");
   }
   File.Move(temp,path);
  }finally{File.Delete(temp);}
 }
 public string FullBackup(){
  Closed();
  string source=Path.GetFullPath(paths.Saves);
  string parent=Path.GetFullPath(Path.Combine(Root,"Backups"));
  if((parent+Path.DirectorySeparatorChar).StartsWith(Path.TrimEndingDirectorySeparator(source)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
   throw new IOException("Backup destination is inside the save folder.");
  string[] Inventory(string dir){
   var names=new List<string>();
   void Visit(string folder){
    foreach(var item in new DirectoryInfo(folder).EnumerateFileSystemInfos()){
     if(item.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("Cannot safely copy link "+item.Name);
     names.Add(Path.GetRelativePath(dir,item.FullName));
     if(item is DirectoryInfo sub)Visit(sub.FullName);
    }
   }
   Visit(dir);
   return names.Order(StringComparer.Ordinal).ToArray();
  }
  var files=Inventory(source);
  if(!files.Any(f=>f.EndsWith(".bin",StringComparison.OrdinalIgnoreCase)))throw new IOException("No game save files found.");
  var folder=Path.Combine(parent,DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff"));
  var stage=folder+".partial-"+Guid.NewGuid().ToString("N");
  Directory.CreateDirectory(stage);
  try{
   foreach(var name in files){
    var from=Path.Combine(source,name);var to=Path.Combine(stage,name);
    if(Directory.Exists(from))Directory.CreateDirectory(to);
    else File.Copy(from,to);
   }
   if(!files.SequenceEqual(Inventory(stage)))throw new IOException("Incomplete backup.");
   foreach(var name in files){
    var from=Path.Combine(source,name);var to=Path.Combine(stage,name);
    if(Directory.Exists(to))continue;
    using var input=File.OpenRead(from);using var output=File.OpenRead(to);
    if(!SHA256.HashData(input).SequenceEqual(SHA256.HashData(output))||File.GetLastWriteTimeUtc(from)!=File.GetLastWriteTimeUtc(to))
     throw new IOException("Backup verification failed for "+name);
   }
   if(!files.SequenceEqual(Inventory(source)))throw new IOException("The save directory changed during backup.");
   Closed();Directory.Move(stage,folder);return folder;
  }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
 }
 public record RestorePlan(Entry Incoming,string CurrentHash,long CurrentStamp,bool Archived){
  public string Message=>Archived
   ?"The current save is already archived. No duplicate will be created."
   :"The current save will be archived and verified before replacement.";
 }
 public RestorePlan Prepare(Entry e){
  Closed();
  if(e.Slot is <1 or >20)throw new IOException("Manual slots only");
  Fetch(e.Slot,e.Sha);
  var old=Read(Name(e.Slot),true);var h=Hash(old.bytes);
  using var c=Cmd("SELECT 1 FROM saves WHERE slot=$0 AND sha=$1",e.Slot,h);
  bool archived=c.ExecuteScalar()!=null;
  if(archived)Fetch(e.Slot,h);
  return new(e,h,old.stamp,archived);
 }
 public void Restore(RestorePlan plan){
  Closed();
  var e=plan.Incoming;
  if(e.Slot is <1 or >20)throw new IOException("Manual slots only");
  var target=Name(e.Slot);var b=Fetch(e.Slot,e.Sha);
  var old=Read(target,true);var h=Hash(old.bytes);
  if(h!=plan.CurrentHash||old.stamp!=plan.CurrentStamp)throw new IOException("The slot changed while the prompt was open. Review it again.");
  if(h==e.Sha)return;
  if(!plan.Archived)Put(e.Slot,old.stamp,old.bytes,h);
  Fetch(e.Slot,h);
  RecoverRestore();
  if(File.Exists(Plugin)){
   // Record the intent on D before committing the slot. Publish the menu correction
   // only after the new save is verified. A crash can be reconciled at next startup.
   Write(Pending,JsonSerializer.SerializeToUtf8Bytes(new Intent(e.Slot,e.Sha,e.Stamp)),replace:false);
  }
  try{
  Write(target,b,e.Stamp,()=>{
   Closed();var now=Read(target,true);
   if(now.stamp!=old.stamp||Hash(now.bytes)!=h)throw new IOException("Slot changed during restore");
  });
  var result=Read(target,true);
  if(result.stamp!=e.Stamp||Hash(result.bytes)!=e.Sha)throw new IOException("Restore verification failed. The previous version is in the archive under "+e.SlotName+" ("+h[..12]+").");
  }finally{RecoverRestore();}
  ScanSlot(e.Slot,true);
 }
 record Intent(int Slot,string Sha,long Stamp);
 string Pending=>Path.Combine(Root,"restore-pending.json");
 public void RecoverRestore(){
  if(!File.Exists(Pending))return;
  Closed();
  var intent=JsonSerializer.Deserialize<Intent>(File.ReadAllBytes(Pending))??throw new InvalidDataException("Restore record unreadable");
  if(intent.Slot is <1 or >20)throw new InvalidDataException("Bad restore record");
  var live=Read(Name(intent.Slot),true);
  if(live.stamp==intent.Stamp&&Hash(live.bytes)==intent.Sha){
   Fetch(intent.Slot,intent.Sha);
   using var cmd=Cmd("SELECT fields,detail FROM saves WHERE slot=$0 AND sha=$1",intent.Slot,intent.Sha);
   using var r=cmd.ExecuteReader();
   if(!r.Read())throw new InvalidDataException("Missing restore record");
   var fields=r.GetString(0);var detail=r.GetString(1);
   object payload=TryFields(fields,intent.Slot,out var validated)&&detail!=""?new {slot=intent.Slot,stamp=(new DateTime(intent.Stamp,DateTimeKind.Utc).ToLocalTime().Ticks/10000000).ToString(),detail,row=validated}:new {slot=-1};
   try{Write(Data($"ONArchive{intent.Slot}.json"),JsonSerializer.SerializeToUtf8Bytes(payload));}
   catch(Exception ex){throw new IOException("Save restored. Menu update pending. Close RE4R and retry the archive. "+ex.Message,ex);}
  }
  File.Delete(Pending);
 }
 readonly Dictionary<string,long> feeds=new();
 static string Signature(JsonElement row)=>string.Join("/",new[]{"ChapterID","Stage","Purpose","SaveSlotProgressNo","LastSaveGimmickCotextID","JustMainCampaignCleared","JustChapterCleared"}.Select(k=>row.GetProperty(k).ToString()));
 JsonDocument? Report(FileInfo file,int key){
  try{
   var doc=JsonDocument.Parse(File.ReadAllBytes(file.FullName));
   if(!ValidReport(doc.RootElement,key)){doc.Dispose();throw new JsonException();}
   issues.Remove(key);return doc;
  }catch(Exception e)when(e is JsonException or IOException or UnauthorizedAccessException){
   issues[key]="Retrying incomplete metadata • "+file.Name;return null;
  }
 }
 public bool CaptureEvents(){
  var changed=CaptureJournal()|CaptureLegacyEvents();
  // File details can arrive before the journal has associated an event with its save.
  if(changed){feeds.Remove(Data("ONRows0.json"));feeds.Remove(Data("ONRows1.json"));}
  return changed;
 }
 bool CaptureJournal(){
  bool changed=false;
  var folder=Data("");
  if(!Directory.Exists(folder))return false;
  foreach(var key in issues.Keys.Where(k=>k>=100&&k<132).ToArray())
   if(!File.Exists(Data($"ONMeta{key-100:00}.json")))issues.Remove(key);
  foreach(var path in Directory.EnumerateFiles(folder,"ONMeta??.json")){
   var f=new FileInfo(path);long tick=f.LastWriteTimeUtc.Ticks;
   if(feeds.GetValueOrDefault(path)==tick)continue;
   if(!int.TryParse(Path.GetFileNameWithoutExtension(path)[6..],out var seq)||seq is <0 or >31)continue;
   using var doc=Report(f,100+seq);if(doc==null)continue;
   var root=doc.RootElement;
   if(root.GetProperty("revision").GetInt32()!=2)continue;
   var r=root.GetProperty("row");
   int slot=r.GetProperty("SlotIndex").GetInt32();
   if(slot<0||slot>20)continue;
   // Events can precede file completion. Keep trying until the slot is stable.
   if(DateTime.UtcNow.Ticks-tick<TimeSpan.TicksPerMillisecond*300)continue;
   var window=TimeSpan.TicksPerSecond;
   using var query=Cmd("SELECT id,stamp,fields,detail FROM saves WHERE slot=$0 AND stamp BETWEEN $1 AND $2 ORDER BY abs(stamp-$3) LIMIT 2",slot,tick-window,tick+window,tick);
   long id;string oldFields,oldDetail;
   using(var reader=query.ExecuteReader()){
    if(!reader.Read()){
     if(DateTime.UtcNow.Ticks-tick>5*window)feeds[path]=tick;
     continue;
    }
    id=reader.GetInt64(0);long distance=Math.Abs(reader.GetInt64(1)-tick);
    oldFields=reader.GetString(2);oldDetail=reader.GetString(3);
    if(reader.Read()&&(distance>window/5||Math.Abs(reader.GetInt64(1)-tick)-distance<window/5)){
     feeds[path]=tick;continue;
    }
   }
   if(File.GetLastWriteTimeUtc(path).Ticks!=tick)continue;
   if(oldFields!=""&&!SameRow(oldFields,r)){feeds[path]=tick;continue;}
   if(oldFields!=""||oldDetail=="")changed|=LinkCampaign(id,root,r);
   if(oldDetail!=""){feeds[path]=tick;continue;}
   string detail=root.TryGetProperty("detail",out var d)?d.GetString()??"":"";
   var lines=detail.Replace("\r","").Split('\n');
   if(!lines.Contains("Times Saved: "+r.GetProperty("SaveCount"))||
      !lines.Contains("Number of Playthroughs: "+(r.GetProperty("MainCampaignClearCount").GetInt32()+1)))detail="";
   if(oldFields!=""&&detail==""){feeds[path]=tick;continue;}
   Exec("UPDATE saves SET fields=$0,detail=$1,pattern=COALESCE($2,pattern),source='Save event' WHERE id=$3",r.GetRawText(),detail,ThumbnailMap.Resolve(r),id);
   feeds[path]=tick;changed=true;
  }
  return changed;
 }
 bool CaptureLegacyEvents(){
  bool changed=false;
  foreach(var (slot,now) in current){
   if(slot==0)continue;
   var f=new FileInfo(Data($"ONEvent{slot}.json"));
   if(!f.Exists||feeds.GetValueOrDefault(f.FullName)==f.LastWriteTimeUtc.Ticks||Math.Abs(now.stamp-f.LastWriteTimeUtc.Ticks)>TimeSpan.TicksPerSecond)continue;
   using var doc=Report(f,200+slot);if(doc==null)continue;
   var row=doc.RootElement;var text=row.GetRawText();
   if(row.GetProperty("SlotIndex").GetInt32()!=slot)continue;
   long tick=f.LastWriteTimeUtc.Ticks;
   var near=Window(slot,tick,TimeSpan.TicksPerSecond);
   if(near.Count==1&&near[0].Sha==now.sha&&near[0].Fields==""&&near[0].Detail==""){
    Exec("UPDATE saves SET fields=$0,pattern=$1,source=$2 WHERE id=$3",text,ThumbnailMap.Resolve(row),"Save event",near[0].Id);
    changed=true;
   }
   feeds[f.FullName]=f.LastWriteTimeUtc.Ticks;
  }
  return changed;
 }
 static bool SameRow(string fields,JsonElement row){
  var source=JsonSerializer.Deserialize<JsonElement>(fields);
  return source.EnumerateObject().All(p=>row.TryGetProperty(p.Name,out var v)&&v.GetRawText()==p.Value.GetRawText())&&source.EnumerateObject().Count()==row.EnumerateObject().Count();
 }
 List<Entry> Window(int slot,long stamp,long radius){
  using var c=Cmd("SELECT id,sha,stamp,fields,detail,pattern,source FROM saves WHERE slot=$0 AND stamp BETWEEN $1 AND $2",slot,stamp-radius,stamp+radius);
  using var r=c.ExecuteReader();var rows=new List<Entry>();
  while(r.Read())rows.Add(new(r.GetInt64(0),slot,r.GetString(1),r.GetInt64(2),r.GetString(4),r.GetString(3),r.IsDBNull(5)?null:r.GetInt32(5),r.GetString(6),"",false));
  return rows;
 }
 public bool Feed(){
  bool changed=false;
  for(int n=0;n<2;n++){
   var f=new FileInfo(Data($"ONRows{n}.json"));
   if(!f.Exists||feeds.GetValueOrDefault(f.FullName)==f.LastWriteTimeUtc.Ticks)continue;
   using var doc=Report(f,300+n);if(doc==null)continue;
   if(doc.RootElement.ValueKind!=JsonValueKind.Object)continue;
   foreach(var prop in doc.RootElement.EnumerateObject()){
    var x=prop.Value;
    if(!int.TryParse(prop.Name,out int i)||!current.TryGetValue(i,out var now))continue;
    if(x.ValueKind!=JsonValueKind.Object||!x.TryGetProperty("stamp",out var ts)||ts.ValueKind!=JsonValueKind.String||
       !long.TryParse(ts.GetString(),out long stamp)||stamp<0||stamp>DateTime.MaxValue.Ticks||
       !x.TryGetProperty("row",out var incoming)||!ValidRow(incoming,i)||
       !x.TryGetProperty("description",out var description)||description.ValueKind!=JsonValueKind.String)continue;
    var seconds=new DateTime(now.stamp,DateTimeKind.Utc).ToLocalTime().Ticks/TimeSpan.TicksPerSecond;
    var delta=seconds-stamp/TimeSpan.TicksPerSecond;
    if(delta is <0 or >1)continue;
    var entries=Window(i,now.stamp,2*TimeSpan.TicksPerSecond);
    var rec=entries.FirstOrDefault(e=>e.Slot==i&&e.Sha==now.sha);
    if(rec==null)continue;
    // RE4R can timestamp the menu row just before the file is committed.
    if(rec.Fields!=""&&!SameRow(rec.Fields,x.GetProperty("row")))continue;
    if(delta!=0){
     if(delta!=1||rec.Fields==""||rec.Source!="Save event")continue;
     if(entries.Any(e=>e.Id!=rec.Id&&e.Slot==i&&Math.Abs(e.Stamp-now.stamp)<2*TimeSpan.TicksPerSecond))continue;
    }
    int? observed=null;
    var key=new DateTime(stamp).ToString("MM/dd/yyyy HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
    if(x.TryGetProperty("observed",out var observations)&&observations.ValueKind==JsonValueKind.Object&&observations.TryGetProperty(key,out var uv)&&uv.ValueKind==JsonValueKind.Number&&uv.TryGetInt32(out int image)&&image>=0&&image<32)observed=image;
    var detail=x.GetProperty("description").GetString()!;
    if(rec.Detail!=""&&rec.Detail!=detail)continue;
    if(!detail.Replace("\r","").Split('\n').Contains("Times Saved: "+incoming.GetProperty("SaveCount")))continue;
    int? mapped=ThumbnailMap.Resolve(incoming);
    bool mismatch=mapped.HasValue&&observed.HasValue&&mapped!=observed;
    if(mismatch){
     Exec("INSERT OR IGNORE INTO thumbnail_conflicts VALUES($0,$1,$2,$3,$4)",
      incoming.GetProperty("ChapterID").GetInt32(),incoming.GetProperty("SaveSlotProgressNo").GetInt32(),
      incoming.GetProperty("JustMainCampaignCleared").GetBoolean(),mapped,observed);
    }
    int? pattern=mapped??observed??rec.Pattern;
    string origin=observed.HasValue&&!mismatch?"Native menu":
     rec.Fields!=""?rec.Source:mapped.HasValue?"Game image table":"Game metadata";
    if(rec.Fields!=""&&rec.Detail==detail&&rec.Pattern==pattern&&rec.Source==origin)continue;
    Exec("UPDATE saves SET detail=$0,fields=$1,pattern=$2,source=$3 WHERE id=$4",
     detail,rec.Fields==""?incoming.GetRawText():rec.Fields,pattern,origin,rec.Id);
    changed=true;
   }
   feeds[f.FullName]=f.LastWriteTimeUtc.Ticks;
  }
  return changed;
 }
}

