using System.IO;
using System.Windows;

public partial class ArchiveWindow{
 static int TrayChecks(string app,bool hiddenOnly){
  var root=Path.Combine(app,"Tests",Guid.NewGuid().ToString("N"));
  var paths=new Paths(Path.Combine(root,"saves"),Path.Combine(root,"framework"));
  foreach(var p in new[]{paths.Saves,Path.Combine(paths.Framework,"autorun"),Path.Combine(paths.Framework,"data")})Directory.CreateDirectory(p);
  Bootstrap.Create(app,root,true);
  File.WriteAllText(Path.Combine(root,"Desktop.json"),"""{"CloseToTray":true,"StartHidden":true,"Explained":true}""");
  using var store=new Library(root,paths);
  using var signal=new EventWaitHandle(false,EventResetMode.AutoReset);
  var ui=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
  var w=new ArchiveWindow(store);
  ui.MainWindow=w;
  w.StartDesktop(signal);
  static void Require(bool ok,string stage){if(!ok)throw new Exception(stage);}
  Exception? failure=null;
  byte[] bytes=new byte[4796];"DSSS"u8.CopyTo(bytes);bytes[^1]=42;
  Task? writer=null;
  ui.Startup+=async (_,_)=>{
   try{
    Require(!w.IsVisible&&w.tray?.Visible==true&&w.monitor!=null,"hidden startup");
    w.UpdateTray(new string('x',160));
    Require(w.tray!.Icon==w.warningIcon,"warning");
    w.UpdateTray("");
    if(!hiddenOnly){
     signal.Set();
     for(int i=0;i<50&&!w.IsVisible;i++)await Task.Delay(50);
     Require(w.IsVisible,"activation");
     w.WindowState=WindowState.Minimized;
     Require(w.IsVisible,"minimize to taskbar");
     w.Close();
     Require(!w.IsVisible&&w.tray.Visible,"close to tray");
     Library.Write(store.Name(18),bytes);
     for(int i=0;i<60&&!store.List().Any(x=>x.Slot==18);i++)await Task.Delay(50);
     Require(store.List().Any(x=>x.Slot==18&&x.Sha==Library.Hash(bytes)),"hidden capture");
     w.trayMenu!.Items[4].PerformClick();
     await Task.Delay(250);
     Require(w.IsVisible&&w.WindowState!=WindowState.Minimized&&w.SettingsPopup.IsOpen,"tray settings");
     var toggle=w.StartHidden;
     var peer=new System.Windows.Automation.Peers.CheckBoxAutomationPeer(toggle);
     var control=(System.Windows.Automation.Provider.IToggleProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle)!;
     var knob=(FrameworkElement)toggle.Template.FindName("Knob",toggle);
     Require(knob.HorizontalAlignment==HorizontalAlignment.Right,"checked state");
     control.Toggle();
     Require(knob.HorizontalAlignment==HorizontalAlignment.Left&&!w.preferences.StartHidden,"unchecked state");
     control.Toggle();
     Require(knob.HorizontalAlignment==HorizontalAlignment.Right&&w.preferences.StartHidden,"rechecked state");
     w.SettingsPopup.IsOpen=false;
     w.Close();
    }
    var stream=new FileStream(store.Name(19),FileMode.Create,FileAccess.Write,FileShare.ReadWrite|FileShare.Delete);
    stream.Write(bytes,0,1500);stream.Flush();
    writer=Task.Run(()=>{
     using(stream){Thread.Sleep(1150);stream.Write(bytes,1500,bytes.Length-1500);stream.Flush(true);}
    });
    w.trayMenu!.Items[6].PerformClick();
    await Task.Delay(10000);
    throw new Exception("exit timeout");
   }catch(Exception ex){failure=ex;w.exiting=true;ui.Shutdown(1);}
  };
  ui.Run();
  if(failure!=null)throw failure;
  Require(w.tray==null&&writer?.IsCompletedSuccessfully==true,"exit before write completed");
  using var reopened=new Library(root,paths);
  Require(reopened.List().Single(x=>x.Slot==19).Sha==Library.Hash(bytes),"final bytes");
  return 0;
 }
}
