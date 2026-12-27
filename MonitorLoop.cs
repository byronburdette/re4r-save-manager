using System.IO;
using System.Diagnostics;
using System.Collections.Concurrent;

sealed partial class Library{
 // The capture loop owns a separate SQLite connection and never waits for the WPF dispatcher.
 internal sealed class MonitorLoop:IDisposable{
  readonly Library ui;
  readonly FileSystemWatcher watcher;
  readonly Thread worker;
  readonly AutoResetEvent wake=new(false);
  readonly ConcurrentDictionary<int,byte> dirty=new();
  readonly Dictionary<string,int> names;
  Dictionary<int,(long stamp,string sha)>? snapshot;
  volatile bool stopping;
  volatile bool rescan;
  public volatile string Status="";
  public MonitorLoop(Library owner){
   ui=owner;
   names=Enumerable.Range(0,21).ToDictionary(i=>Path.GetFileName(ui.Name(i)),StringComparer.OrdinalIgnoreCase);
   watcher=new FileSystemWatcher(ui.paths.Saves,"*.bin"){
    NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.Size|NotifyFilters.FileName|NotifyFilters.CreationTime
   };
   watcher.Created+=Notice;watcher.Changed+=Notice;watcher.Deleted+=Notice;
   watcher.Renamed+=(_,e)=>{Notify(e.OldName);Notify(e.Name);};
   watcher.Error+=(_,_)=>{rescan=true;Signal();};
   watcher.EnableRaisingEvents=true;
   worker=new Thread(Run){IsBackground=true,Name="RE4 archive capture"};
   worker.Start();
  }
  void Signal(){try{wake.Set();}catch(ObjectDisposedException){}}
  void Notice(object sender,FileSystemEventArgs args)=>Notify(args.Name);
  void Notify(string? name){
   if(!stopping&&name!=null&&names.TryGetValue(name,out int i)){dirty[i]=1;Signal();}
  }
  void Run(){
   do{
    try{
     using var store=new Library(ui.Root,ui.paths);
     long nextScan=0,nextFull=0,nextFeed=0;
     bool changed=true;
     do{
      long now=Environment.TickCount64;
      foreach(var slot in dirty.Keys)if(dirty.TryRemove(slot,out _))changed|=store.ScanSlot(slot,true);
      if(rescan||now>=nextScan||stopping){
       bool full=rescan||now>=nextFull||stopping;
       rescan=false;
       changed|=store.Scan(full);
       nextScan=now+100;
       if(full)nextFull=now+30000;
      }
      string problem="";
      if(now>=nextFeed||stopping){
       try{
        changed|=store.CaptureEvents()|store.Feed();
        store.PublishFiles();
        changed|=store.CaptureLoad()|store.CaptureStartup();
       }catch(Exception e){problem="Metadata retry • "+e.Message;}
       nextFeed=now+150;
      }else if(Status.StartsWith("Metadata retry"))problem=Status;
      Status=problem.Length>0?problem:store.Warning;
      if(changed){Interlocked.Exchange(ref snapshot,new(store.current));changed=false;}
      if(stopping)break;
      wake.WaitOne(50);
     }while(true);
    }catch(Exception e){Status="Capture retry • "+e.Message;if(!stopping)wake.WaitOne(250);}
   }while(!stopping);
  }
  public bool Update(){
   var latest=Interlocked.Exchange(ref snapshot,null);
   if(latest==null)return false;
   ui.current.Clear();foreach(var item in latest)ui.current[item.Key]=item.Value;
   return true;
  }
  public void Dispose(){
   watcher.Dispose();stopping=true;Signal();worker.Join();wake.Dispose();
  }
 }
}
