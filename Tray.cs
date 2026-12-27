using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using Icon=System.Drawing.Icon;

public partial class ArchiveWindow{
 sealed record DesktopPreferences(bool CloseToTray=true,bool StartHidden=false,bool Explained=false);
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string RunName="RE4R Save Manager";
 string PreferencesPath=>Path.Combine(lib.Root,"Desktop.json");
 DesktopPreferences preferences=new();
 Forms.NotifyIcon? tray;
 Forms.ContextMenuStrip? trayMenu;
 Forms.ToolStripMenuItem? trayStatus;
 Icon? normalIcon,warningIcon;
 RegisteredWaitHandle? activation;
 bool exiting;
 string? previousIssue;
 static string StartupCommand=>"\""+Environment.ProcessPath+"\"";
 static bool AutoStart(){
  using var key=Registry.CurrentUser.OpenSubKey(RunKey);
  return string.Equals(key?.GetValue(RunName) as string,StartupCommand,StringComparison.OrdinalIgnoreCase);
 }
 void ChangeAutoStart(){
  try{
   using var key=Registry.CurrentUser.CreateSubKey(RunKey);
   if(StartWindows.IsChecked==true)key.SetValue(RunName,StartupCommand);
   else if(AutoStart())key.DeleteValue(RunName,false);
   StartWindows.IsChecked=AutoStart();
  }catch(Exception ex){
   StartWindows.IsChecked=StartWindows.IsChecked!=true;
   MessageBox.Show(this,ex.Message,"Could not change Windows startup");
  }
 }
 void SaveDesktop(DesktopPreferences next){
  Library.Write(PreferencesPath,JsonSerializer.SerializeToUtf8Bytes(next));
  preferences=next;
 }
 bool applyingOptions;
 void ApplyOptions(){
  applyingOptions=true;
  CloseToTray.IsChecked=preferences.CloseToTray;
  StartHidden.IsChecked=preferences.StartHidden;
  applyingOptions=false;
 }
 void ChangeOptions(){
  try{SaveDesktop(preferences with{CloseToTray=CloseToTray.IsChecked==true,StartHidden=StartHidden.IsChecked==true});}
  catch(Exception ex){ApplyOptions();MessageBox.Show(this,ex.Message,"Could not save preferences");}
 }
 static Icon TrayIcon(string file){
  using var stream=Application.GetResourceStream(new Uri(file,UriKind.Relative)).Stream;
  using var icon=new Icon(stream,Forms.SystemInformation.SmallIconSize);
  return (Icon)icon.Clone();
 }
 void StartDesktop(EventWaitHandle activate){
  if(File.Exists(PreferencesPath)){
   try{preferences=JsonSerializer.Deserialize<DesktopPreferences>(File.ReadAllBytes(PreferencesPath))??new();}
   catch(Exception ex)when(ex is IOException or JsonException or UnauthorizedAccessException){preferences=new();}
  }
  ApplyOptions();
  foreach(var toggle in new[]{CloseToTray,StartHidden}){
   toggle.Checked+=Changed;
   toggle.Unchecked+=Changed;
  }
  void Changed(object sender,RoutedEventArgs args){if(!applyingOptions)ChangeOptions();}
  try{StartWindows.IsChecked=AutoStart();}
  catch(UnauthorizedAccessException){StartWindows.IsEnabled=false;}
  StartWindows.Checked+=StartupChanged;
  StartWindows.Unchecked+=StartupChanged;
  void StartupChanged(object sender,RoutedEventArgs args){
   if(applyingOptions)return;
   applyingOptions=true;
   try{ChangeAutoStart();}finally{applyingOptions=false;}
  }
  try{
   normalIcon=TrayIcon("Archive.ico");
   warningIcon=TrayIcon("Attention.ico");
   trayMenu=new Forms.ContextMenuStrip();
   trayMenu.Items.Add(new Forms.ToolStripMenuItem("RE4R Save Manager"){Enabled=false});
   trayStatus=new Forms.ToolStripMenuItem("Watching saves"){Enabled=false};
   trayMenu.Items.Add(trayStatus);
   trayMenu.Items.Add(new Forms.ToolStripSeparator());
   trayMenu.Items.Add("Open Archive",null,(_,_)=>DispatchTray(()=>OpenArchive()));
   trayMenu.Items.Add("Settings",null,(_,_)=>DispatchTray(()=>OpenArchive(true)));
   trayMenu.Items.Add(new Forms.ToolStripSeparator());
   trayMenu.Items.Add("Exit",null,(_,_)=>DispatchTray(()=>{exiting=true;Close();}));
   tray=new Forms.NotifyIcon{Icon=normalIcon,Text="RE4R Save Manager • Watching saves",ContextMenuStrip=trayMenu};
   tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)DispatchTray(()=>OpenArchive());};
   tray.Visible=true;
  }catch(Exception ex){
   DisposeTray();
   CloseToTray.IsEnabled=StartHidden.IsEnabled=false;
   MessageBox.Show("The tray icon is unavailable. Closing the window will exit.\n"+ex.Message,"RE4R Save Manager");
  }
  activation=ThreadPool.RegisterWaitForSingleObject(activate,(_,_)=>DispatchTray(()=>OpenArchive()),null,Timeout.Infinite,false);
  StartCapture();
  IsVisibleChanged+=(_,_)=>AdjustTimer();
  StateChanged+=(_,_)=>AdjustTimer();
  if(!preferences.StartHidden||tray==null)Show();
 }
 internal void StartCapture(){
  monitor??=new Library.MonitorLoop(lib);
  AdjustTimer();
  timer.Start();
 }
 void AdjustTimer()=>timer.Interval=TimeSpan.FromMilliseconds(IsVisible&&WindowState!=WindowState.Minimized?100:1000);
 void DispatchTray(Action action){
  if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(()=>{
   if(!exiting&&!Dispatcher.HasShutdownStarted)action();
  }));
 }
 void OpenArchive(bool settings=false){
  if(!IsVisible)Show();
  if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
  Activate();
  if(monitor?.Update()==true)RefreshList();
  if(settings){
   if(inBin)Do(SwitchBin);
   UpdateLayout();
   SettingsPopup.IsOpen=true;
  }
 }
 void OnArchiveClosing(object? sender,CancelEventArgs e){
  try{Commit();}
  catch(Exception problem){
   e.Cancel=true;exiting=false;OpenArchive();
   MessageBox.Show(this,problem.Message,"Could not save notes");return;
  }
  if(exiting||tray==null||!preferences.CloseToTray){exiting=true;return;}
  e.Cancel=true;
  SettingsPopup.IsOpen=false;
  Hide();
  if(preferences.Explained)return;
  try{
   tray.ShowBalloonTip(4500,"RE4R Save Manager","Save capture continues in the system tray. Right-click the icon and choose Exit to stop.",Forms.ToolTipIcon.Info);
   SaveDesktop(preferences with{Explained=true});
  }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidOperationException){
   previousIssue=null;UpdateTray(ex.Message);
  }
 }
 void UpdateTray(string issue){
  if(tray==null||previousIssue==issue)return;
  previousIssue=issue;
  bool ok=issue.Length==0;
  tray.Icon=ok?normalIcon:warningIcon;
  trayStatus!.Text=ok?"Watching saves":"Capture needs attention";
  string tip="RE4R Save Manager • "+(ok?"Watching saves":issue);
  tray.Text=tip.Length>120?tip[..119]+"…":tip;
 }
 void DisposeTray(){
  activation?.Unregister(null);
  if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
  trayMenu?.Dispose();normalIcon?.Dispose();warningIcon?.Dispose();
 }
}
