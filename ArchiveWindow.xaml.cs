using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

public partial class ArchiveWindow:Window{
 readonly Library lib;
 readonly Dictionary<int,BitmapImage> pics=new();
 List<Card> all=new();
 Library.MonitorLoop? monitor;
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(100)};
 Entry? Selected=>selected?.Save;
 static Application CreateApplication(){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var dictionaries=app.Resources.MergedDictionaries;
  dictionaries.Add(new Wpf.Ui.Markup.ThemesDictionary{Theme=Wpf.Ui.Appearance.ApplicationTheme.Dark});
  dictionaries.Add(new Wpf.Ui.Markup.ControlsDictionary());
  dictionaries.Add(new ResourceDictionary{Source=new Uri("ArchiveStyles.xaml",UriKind.Relative)});
  Wpf.Ui.Appearance.ApplicationAccentColorManager.Apply(Color.FromRgb(220,190,137),
   Color.FromRgb(236,209,163),Color.FromRgb(220,190,137),Color.FromRgb(196,158,98));
  return app;
 }
 internal ArchiveWindow(Library store){
  lib=store;
  InitializeComponent();
  SetupBrowser();
  SetupBin();
  Star.Checked+=FavoriteChanged;
  Star.Unchecked+=FavoriteChanged;
  void FavoriteChanged(object sender,RoutedEventArgs args){
   bool value=Star.IsChecked==true;
   if(Selected is not Entry entry||entry.Star==value)return;
   Do(()=>lib.Exec("UPDATE saves SET star=$0 WHERE id=$1",value?1:0,entry.Id));
   Star.IsChecked=Selected?.Star==true;
  }
  Backup.Click+=async (_,_)=>await RunDialogAction(async ()=>{
   var folder=lib.FullBackup();
   if(await Prompt("Backup complete","Verified the full save folder backup.\n\n"+folder+"\n\nOpen the backup folder?","Open folder"))
    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder){UseShellExecute=true});
  });
  Export.Click+=async (_,_)=>await RunDialogAction(async ()=>{
   var dialog=new SaveFileDialog{InitialDirectory=lib.Root,FileName=$"Archive-{DateTime.Now:yyyyMMdd-HHmmss}.sqlite",Filter="SQLite library|*.sqlite"};
   if(dialog.ShowDialog(this)==true){Commit();lib.Export(dialog.FileName);await Prompt("Export complete","Verified library copy saved to "+dialog.FileName);}
  });
  Install.Click+=async (_,_)=>await RunDialogAction(async ()=>{
   SettingsPopup.IsOpen=false;
   if(await Prompt("Enable integration","Add ONArchive.lua to REFramework autorun? It captures menu metadata, reads missing campaign IDs at the title screen and corrects matching restored rows during drawing. Close RE4R first.","Enable"))lib.Install();
  });
  Restore.Click+=async (_,_)=>await RunDialogAction(async ()=>{
   if(Selected is not Entry e)return;
   if(inBin){lib.Recover(e);return;}
   var plan=lib.Prepare(e);
   if(plan.CurrentHash==e.Sha){lib.Scan(true);await Prompt("Restore","This save is already in "+e.SlotName+".");return;}
   string warning=!File.Exists(lib.Plugin)||e.Detail==""||e.Fields==""?"\nMenu correction unavailable. The game may show the previous save's details.":"";
   if(await Prompt("Restore original slot",$"Replace {e.SlotName} with {e.Title} from {e.Date}?\n\n{plan.Message}\n\nKeep Steam Cloud off and RE4R closed until this finishes.{warning}","Restore")){
    lib.Restore(plan);await Prompt("Restore complete","Verified "+e.SlotName+". Use Load Game to select it.");
   }
  });
  timer.Tick+=(_,_)=>{
   try{
    if(!IsVisible||WindowState==WindowState.Minimized){UpdateTray(monitor?.Status??"");return;}
    if(monitor?.Update()==true)RefreshList();else ShowStatus();
   }
   catch(Exception ex){Status.Text="Display error • "+ex.Message;}
  };
  RefreshList();
  Closed+=(_,_)=>{timer.Stop();DisposeTray();monitor?.Dispose();};
 }
 void Do(Action a){
  try{lock(lib){Commit();a();RefreshList();}}catch(Exception e){MessageBox.Show(e.Message,"Archive");}
 }
 readonly HashSet<int> missingPictures=new();
 BitmapImage? Photo(int? n){
  if(n is not int id)return null;
  if(missingPictures.Contains(id))return null;
  if(!pics.TryGetValue(id,out var image))try{
   using var s=new MemoryStream(lib.Picture(id));image=new();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=s;image.EndInit();image.Freeze();pics[id]=image;
  }catch(Exception ex)when(ex is InvalidDataException or IOException or NotSupportedException or ArgumentException or FormatException or System.Runtime.InteropServices.COMException){
   missingPictures.Add(id);return null;
  }
  return image;
 }
 [STAThread] public static int Main(string[] args){
  try{
   SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
   var root=AppContext.BaseDirectory;
   if(args.Length==1&&args[0] is "--tray-test" or "--hidden-test")return TrayChecks(root,args[0]=="--hidden-test");
   if(args.Length==1&&args[0] is "--test" or "--load-test" or "--self-test"){
    CreateApplication();
    return Checks.Run(root,args[0]!="--test",args[0]=="--load-test");
   }
   if(args.Length==1&&args[0]=="--init"){Bootstrap.Create(root,root,false);return 0;}
   using var activate=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\ONRE4Archive.Show");
   using var mutex=new Mutex(true,@"Local\ONRE4Archive",out bool first);
   if(!first){activate.Set();return 0;}
   using var lib=new Library(root,JsonSerializer.Deserialize<Paths>(File.ReadAllText(Path.Combine(root,"Paths.json")))!);
   try{lib.RecoverRestore();}catch(Exception ex){MessageBox.Show(ex.Message,"Restore recovery");}
   lib.Scan(true);
   var app=CreateApplication();var window=new ArchiveWindow(lib);
   app.MainWindow=window;
   app.ShutdownMode=ShutdownMode.OnMainWindowClose;
   app.SessionEnding+=(_,_)=>window.exiting=true;
   window.StartDesktop(activate);
   return app.Run();
  }catch(Exception e){
   if(args.Length>0)File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"test.log"),e.ToString());else MessageBox.Show(e.Message,"RE4R Archive");return 1;
  }
 }
}
