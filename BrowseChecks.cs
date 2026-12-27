using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public partial class ArchiveWindow{
 internal void BrowserChecks(){
  void Assert(bool ok,string name){if(!ok)throw new Exception("Browser test failed "+name);}
  void Click(System.Windows.Controls.Button b)=>b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  void Layout(){
   Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
   UpdateLayout();
  }
  void Snapshot(string name){
   Layout();var v=(FrameworkElement)Content;
   var bmp=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(v);
   var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
   using var file=File.Create(Path.Combine(lib.Root,name+".png"));enc.Save(file);
  }
  Width=1360;Height=920;ShowInTaskbar=false;ShowActivated=false;Opacity=0;Show();
  Layout();Snapshot("Grid");
  Assert(BrowserTitle.Visibility==Visibility.Collapsed,"no archive heading");
  ListView.IsChecked=true;Layout();
  Assert(compact&&GridView.IsChecked==false&&ScaleTools.Visibility==Visibility.Collapsed,"list option");
  GridView.IsChecked=true;Layout();
  Assert(!compact&&ListView.IsChecked==false&&ScaleTools.IsVisible,"grid option");
  var favoriteSample=Selected!;
  Star.IsChecked=!favoriteSample.Star;
  Assert(lib.List().Single(e=>e.Id==favoriteSample.Id).Star!=favoriteSample.Star,"favorite toggled");
  Star.IsChecked=favoriteSample.Star;
  Stars.IsChecked=true;
  Assert(shown.All(c=>c.Save.Star)&&Reset.IsEnabled,"favorites only");
  Click(Reset);Assert(!favorites&&shown.Count==all.Count,"reset favorites");
  Click(Bin);Layout();
  Assert(BrowserTitle.IsVisible&&BrowserTitle.Text=="Recycle Bin","bin heading");
  Click(Bin);Layout();
  Assert(BrowserTitle.Visibility==Visibility.Collapsed&&Bin.IsVisible,"archive toolbar after bin");
  if(all.Any(c=>c.Save.Campaign.StartsWith("3877ca6f"))){
   void ScopeBy(System.Windows.Controls.ComboBox box,string prefix)=>box.SelectedItem=box.Items.Cast<Scope>().Single(s=>prefix==""?s.Key=="":s.Key?.StartsWith(prefix)==true);
   ScopeBy(CampaignBox,"3877ca6f");Assert(shown.Any(c=>c.Save.Slot==18)&&shown.All(c=>c.Save.Slot!=19),"fresh A");
   var oldCampaign=CampaignName.Text;
   CampaignName.Text="First run";OriginName.Clear();DoTestCommit();
   ScopeBy(LineageBox,"3877ca6f");
   Assert(!LineageBox.SelectedItem.ToString()!.Contains("First run"),"no origin inheritance");
   OriginName.Text="Family A";DoTestCommit();
   Assert(CampaignName.Text=="First run"&&LineageBox.SelectedItem.ToString()!.Contains("Family A"),"same GUID separate names");
   CampaignName.Text=oldCampaign;DoTestCommit();
   Assert(OriginName.Text=="Family A","campaign rename independent");
   OriginName.Clear();DoTestCommit();
   Assert(CampaignName.Text==oldCampaign,"origin clear independent");
   Assert(LineageBox.SelectedIndex>0&&CampaignBox.Items.Count==2,"origin limits options");
   LineageBox.SelectedIndex=0;
   Assert(CampaignBox.SelectedIndex==0&&CampaignBox.Items.Count>2,"clear origin");
   ScopeBy(CampaignBox,"74e83c39");Assert(shown.Any(c=>c.Save.Slot==19)&&shown.All(c=>c.Save.Slot!=18),"fresh B");
   // Metadata backfills can add older versions to this lineage.
   var family=all.Where(c=>c.Save.Origin.StartsWith("1df46165")).ToArray();
   var run=family.Where(c=>c.Save.Campaign.StartsWith("4325f61c")).ToArray();
   bool Matches(IEnumerable<Card> expected)=>shown.Select(c=>c.Save.Id).ToHashSet().SetEquals(expected.Select(c=>c.Save.Id));
   Assert(run.Length>=2&&family.Length>run.Length,"lineage fixture");
   ScopeBy(LineageBox,"1df46165");
   Assert(CampaignBox.Items.Count==1+family.Select(c=>c.Save.Campaign).Distinct().Count()&&Matches(family),"origin change");
   ScopeBy(CampaignBox,"4325f61c");Assert(Matches(run),"same run");
   CampaignName.Text="Reference loop";DoTestCommit();
   Assert(Matches(run)&&shown.All(c=>c.Save.CustomName=="Reference loop"),"filter survives rename");
   Click(Bin);Click(Bin);
   Assert(Matches(run)&&LineageBox.SelectedIndex>0&&CampaignBox.SelectedIndex>0,"bin return");
   CampaignBox.SelectedIndex=0;Assert(Matches(family)&&shown.Any(c=>c.Save.Slot==6),"shared origin");
   Assert(!LineageBox.SelectedItem.ToString()!.Contains("Reference loop"),"no descendant fallback");
   OriginName.Text="Reference family";DoTestCommit();
   Assert(Matches(family)&&shown.All(c=>c.Save.OriginName=="Reference family"),"shared origin name");
   Assert(shown.Single(c=>c.Save.Slot==6).Save.CustomName!="Reference loop","distinct child names");
   Notes.Text+="Test annotation";Assert(Update.IsEnabled,"dirty notes");
   Snapshot("Family");Notes.Text=selected!.Save.Notes;Assert(!Update.IsEnabled,"reverted");

   RunBox.SelectedItem="Playthrough 3";Assert(Matches(family.Where(c=>c.Run==3)),"lineage intersection");
   ResetBrowser();Query.Text="Reference family";Assert(Matches(family),"origin search");
   ResetBrowser();Query.Text="Reference loop";Assert(Matches(run),"search shared name");
   ResetBrowser();
   var unknown=all.Where(c=>c.Save.Campaign=="").ToList();
   if(unknown.Count>0){
    ScopeBy(CampaignBox,"");
    Assert(Matches(unknown)&&Naming.Visibility==Visibility.Collapsed,"unknown");
   }else Assert(!CampaignBox.Items.Cast<Scope>().Any(s=>s.Key==""),"no unclassified campaigns");
   ResetBrowser();
  }
  int n=columns;Zoom.Value=375;Layout();Assert(columns<n,"resize");Zoom.Value=253;
  var original=selected!;var old=original.Save;
  try{
   Assert(!Update.IsEnabled,"no edits");
   Notes.Text=old.Notes+"x";Assert(Update.IsEnabled,"notes edited");
   Notes.Text=old.Notes;Assert(!Update.IsEnabled,"notes reverted");
   Tags.Text="interior, Combat, combat";Notes.Text="Test sight lines\nLeft stairwell";Label.Text="Test capture";
   RefreshList();Assert(Notes.Text.Contains("stairwell")&&editing,"draft during capture");
   var second=shown.First(c=>c.Save.Id!=old.Id);SelectCard(second);Assert(TagBox.Items.Contains("Combat"),"tag available after switching");
   SelectCard(shown.Single(c=>c.Save.Id==old.Id));Assert(Notes.Text.Contains("stairwell"),"draft saved after switching");
   DoTestCommit();
   Assert(!Update.IsEnabled,"disabled after saving");
   var rec=lib.List().Single(e=>e.Id==old.Id);
   Assert(rec.Tags=="interior, Combat"&&rec.Notes.Contains("stairwell")&&rec.Label==Label.Text,"saved");
   Query.Text="sight Combat";Assert(shown.Count==1,"keyword search");Query.Clear();
   TagBox.SelectedItem="Combat";Assert(shown.Count==1,"tag filter");ResetBrowser();
   ChapterBox.SelectedItem="Chapter 3";LocationBox.SelectedItem="Merchant Hideout";ModeBox.SelectedItem="Professional";RunBox.SelectedItem="Playthrough 3";
   Assert(shown.Count>0&&shown.All(c=>c.Save.Chapter=="Chapter 3"&&c.Run==3&&c.Location=="Merchant Hideout"),"combination");
   SlotBox.SelectedItem="Slot 13";Assert(shown.All(c=>c.Save.Slot==13)&&shown.Count>0,"slot");
   Assert(Chips.Items.Count==5&&FilterPanel.Visibility==Visibility.Collapsed,"collapsed filters");
   MoreFilters.IsChecked=!MoreFilters.IsChecked;Layout();Width=990;Height=620;Snapshot("Filters");
   Assert(Update.TranslatePoint(new Point(),Panel).Y+Update.ActualHeight<=Panel.ActualHeight&&Update.ActualHeight>0,"save button stays visible");
   Assert(FilterPanel.Visibility==Visibility.Visible&&Rows.ActualHeight>180,"expanded at minimum");
   MoreFilters.IsChecked=!MoreFilters.IsChecked;Layout();
   var container=(System.Windows.Controls.ContentPresenter)Chips.ItemContainerGenerator.ContainerFromIndex(0);
   Click((Wpf.Ui.Controls.Button)VisualTreeHelper.GetChild(container,0));
   Assert(ChapterBox.SelectedIndex==0&&Chips.Items.Count==4&&SlotBox.SelectedIndex>0,"remove one filter");
   Query.Text="doesnotexist358030909";Assert(shown.Count==0&&Selected==null,"empty");
   ResetBrowser();SortBox.SelectedIndex=2;Assert(shown.Select(c=>c.ChapterNo).SequenceEqual(shown.Select(c=>c.ChapterNo).Order()),"campaign sort");
   SortBox.SelectedIndex=1;Assert(shown.First().Save.Stamp<=shown.Last().Save.Stamp,"oldest");
   SortBox.SelectedIndex=0;View(true);Width=1000;Height=695;Snapshot("List");
   lib.Export(Path.Combine(lib.Root,"browse-export.sqlite"));
   ResetBrowser();View(false);Width=1360;Height=920;
   var sample=selected!.Save;var photo=selected.Image;
   for(int i=1;i<=5000;i++)all.Add(new Card(sample with{Id=-i,Label="Stress reference "+i},photo,false));
   Filter();Layout();
   Assert(shown.Count>=5000&&Rows.Items.Count>=1000,"large gallery");
   Rows.ScrollIntoView(Rows.Items[Rows.Items.Count-1]);Layout();
   Assert(Rows.ItemContainerGenerator.ContainerFromIndex(0)==null,"offscreen rows virtualized");
   Query.Text="Stress reference 4999";Assert(shown.Count==1,"large search");
   Query.Clear();RefreshList();
  }finally{lib.Annotate(old.Id,old.Label,old.Tags,old.Notes);Close();}
 }
 void DoTestCommit(){Commit();RefreshList();}
}

