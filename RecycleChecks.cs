using System.IO;
using System.Windows;
using System.Windows.Controls;

static partial class Checks{
 static void CheckRecycle(Library lib,string root,Paths paths,Entry older,Entry live,byte[] a,byte[] b){
  void Assert(bool ok,string test){if(!ok)throw new Exception("Recycle Bin failure "+test);}
  void Denied(Action action){
   try{action();throw new Exception("Protected version accepted");}catch(IOException){}
  }
  string path=lib.Name(live.Slot);
  var before=lib.List().Count;
  Denied(()=>lib.Recycle(live));
  // A stale card says the version is archived but the game has changed it.
  Library.Write(path,a,older.Stamp);
  Denied(()=>lib.Recycle(older));
  Library.Write(path,b,live.Stamp);
  using(var held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None))Denied(()=>lib.Recycle(older));
  lib.Annotate(older.Id,"Bin check","retained","remember me");
  lib.Exec("UPDATE saves SET star=1 WHERE id=$0",older.Id);
  lib.Recycle(older);
  Assert(lib.List().Count==before-1&&!lib.List().Any(e=>e.Id==older.Id),"hidden");
  using(var restart=new Library(root,paths)){
   var entry=restart.List(true).Single(e=>e.Id==older.Id);
   Assert(entry.Tags=="retained"&&entry.Notes=="remember me"&&entry.Star&&entry.Campaign==older.Campaign,"metadata");
   restart.Recover(entry);
  }
  Assert(lib.List().Single(e=>e.Id==older.Id).Label=="Bin check","recovered");
  lib.Annotate(older.Id,older.Label,older.Tags,older.Notes);
  lib.Exec("UPDATE saves SET star=$0 WHERE id=$1",older.Star,older.Id);
  var window=new ArchiveWindow(lib);
  try{window.CheckBinUI(older,live);}finally{window.Close();}
  lib.Recycle(older);
  Library.Write(path,a,older.Stamp);
  Denied(()=>lib.Purge([older]));
  Assert(lib.BinCount()==1,"stale purge");
  lib.Scan(true);
  Assert(lib.BinCount()==0&&lib.List().Any(e=>lib.Live(e)&&e.Id==older.Id),"reappearing live version");
  Library.Write(path,b,live.Stamp);lib.Scan(true);
  var candidates=lib.List().Where(e=>e.Slot==13&&e.Id!=older.Id&&e.Id!=live.Id&&e.Fields=="").Take(2).ToArray();
  Assert(candidates.Length==2,"fixture");
  foreach(var e in candidates){
   lib.Annotate(e.Id,"discard","discard","discard");
   lib.Exec("INSERT INTO save_campaign VALUES($0,$1,'')",e.Id,Guid.NewGuid().ToString("N"));
   lib.Recycle(e);
  }
  var exported=Path.Combine(root,"bin.sqlite");lib.Export(exported);
  var folder=Directory.CreateDirectory(Path.Combine(root,"bin-export")).FullName;
  File.Move(exported,Path.Combine(folder,"Archive.sqlite"));
  using(var copy=new Library(folder,paths)){
   Assert(copy.BinCount()==2&&copy.List(true).All(e=>e.Tags=="discard"),"portable bin");
   copy.Purge([candidates[0]]);Assert(copy.BinCount()==1,"single purge");
  }
  Denied(()=>lib.Purge([candidates[0],live]));
  Denied(()=>lib.Purge([candidates[0],older]));
  Assert(lib.BinCount()==2,"batch rollback");
  lib.Purge(candidates);
  Assert(lib.BinCount()==0&&lib.List().Count==before-2,"empty");
  Assert(File.ReadAllBytes(path).SequenceEqual(b)&&File.GetLastWriteTimeUtc(path).Ticks==live.Stamp,"game file unchanged");
 }
}
public partial class ArchiveWindow{
 internal void CheckBinUI(Entry older,Entry live){
  void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  SelectCard(all.Single(c=>c.Save.Id==live.Id));
  if(RemoveVersion.IsEnabled)throw new Exception("Live delete enabled");
  Query.Text=older.Sha;
  if(!RemoveVersion.IsEnabled||shown.Count!=1)throw new Exception("Archive delete disabled");
  Click(RemoveVersion);
  if(shown.Count!=0)throw new Exception("Still in search");
  Click(Bin);
  if(!inBin||Selected?.Id!=older.Id||Query.Text!=""||!EmptyBin.IsEnabled)throw new Exception("Bin navigation");
  Click(Restore);
  Click(Bin);
  if(inBin||Selected?.Id!=older.Id||Query.Text!=older.Sha)throw new Exception("Return to archive");
 }
}
