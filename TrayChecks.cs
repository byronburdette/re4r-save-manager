using System.IO;
using System.Windows;

public partial class ArchiveWindow{
 async Task CheckDialogs(){
  // Exercise real modal buttons against only the synthetic archive.
  var sample=lib.List().First(e=>e.Slot==13);
  Library.Write(lib.Name(13),File.ReadAllBytes(lib.Name(18)));
  lib.Scan(true);
  lib.Recycle(sample);
  Do(SwitchBin);
  foreach(bool approve in new[]{false,true}){
   Exception? problem=null;
   var inspect=Dispatcher.InvokeAsync(()=>{
    var dialog=OwnedWindows.OfType<Wpf.Ui.Controls.MessageBox>().Single();
    try{
     var focus=System.Windows.Input.Keyboard.FocusedElement as System.Windows.Controls.Button;
     if(focus?.IsCancel!=true||dialog.IsPrimaryButtonEnabled)
      throw new Exception($"Unsafe initial focus {focus?.Content} or default action");
     var button=approve?Wpf.Ui.Controls.MessageBoxButton.Secondary:Wpf.Ui.Controls.MessageBoxButton.Close;
     dialog.TemplateButtonCommand.Execute(button);
    }catch(Exception ex){problem=ex;((Window)dialog).Close();}
   },System.Windows.Threading.DispatcherPriority.ApplicationIdle);
   await ConfirmRemoval([sample],false);
   await inspect;
   if(problem!=null)throw problem;
   if(lib.BinCount()!=(approve?0:1))throw new Exception("Incorrect deletion result");
  }
 }
 static int TrayChecks(string app,bool hiddenOnly){
  var root=Path.Combine(app,"Tests",Guid.NewGuid().ToString("N"));
  var paths=new Paths(Path.Combine(root,"saves"),Path.Combine(root,"framework"));
  foreach(var p in new[]{paths.Saves,Path.Combine(paths.Framework,"autorun"),Path.Combine(paths.Framework,"data")})Directory.CreateDirectory(p);
  Bootstrap.Create(app,root,true);
  File.WriteAllText(Path.Combine(root,"Desktop.json"),"""{"CloseToTray":true,"StartHidden":true,"Explained":true}""");
  using var store=new Library(root,paths);
  using var signal=new EventWaitHandle(false,EventResetMode.AutoReset);
  var ui=CreateApplication();
  ui.ShutdownMode=ShutdownMode.OnMainWindowClose;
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
     var popup=(FrameworkElement)System.Windows.Media.VisualTreeHelper.GetParent(System.Windows.Media.VisualTreeHelper.GetParent(w.SettingsContent));
     var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)popup.ActualWidth,(int)popup.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
     image.Render(popup);
     var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
     png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
     using(var output=File.Create(Path.Combine(root,"Settings.png")))png.Save(output);
     var toggle=w.StartHidden;
     var peer=System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(toggle)!;
     var control=(System.Windows.Automation.Provider.IToggleProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle)!;
     Require(toggle.IsChecked==true,"checked state");
     control.Toggle();
     Require(toggle.IsChecked==false&&!w.preferences.StartHidden,"unchecked state");
     control.Toggle();
     Require(toggle.IsChecked==true&&w.preferences.StartHidden,"rechecked state");
     w.SettingsPopup.IsOpen=false;
     await w.CheckDialogs();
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
