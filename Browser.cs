using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Media;
using System.Text.Json;
using System.ComponentModel;

public sealed class HeightRatio:System.Windows.Data.IValueConverter{
 public object Convert(object value,Type target,object parameter,System.Globalization.CultureInfo culture)=>value is double w&&w>0?w*9/16:140d;
 public object ConvertBack(object value,Type target,object parameter,System.Globalization.CultureInfo culture)=>throw new NotSupportedException();
}

sealed class Card:INotifyPropertyChanged{
 public Entry Save{get;private set;}
 public BitmapImage? Image{get;}
 public bool Live{get;}
 public string ListSummary=>Save.Summary+"    /    "+Save.CampaignTitle;
 public string Heading=>Save.SlotName.ToUpperInvariant();
 public string Chapter=>ChapterNo==999?"CHAPTER  —":$"CHAPTER  {ChapterNo:00}";
 public int ChapterNo{get;}
 public int Progress{get;}
 public int Run{get;}
 public int Count{get;}
 public string RunLabel=>Run<0?"Unknown run":"Playthrough "+Run;
 public string ChapterLabel=>ChapterNo==999?"Unknown chapter":"Chapter "+ChapterNo;
 public string Mode=>Save.Mode==""?"Unknown difficulty":System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Save.Mode.ToLowerInvariant());
 public string Goal{get;}
 public string Location=>Save.Place;
 public string[] Labels=>Save.Tags.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
 public string Info=>Count<0?RunLabel:$"Save {Count}    ·    {RunLabel}";
 public string Search{get;private set;}="";
 public string? TagLine=>Save.Tags==""?null:Save.Tags;
 bool chosen;
 public bool Chosen{get=>chosen;set{chosen=value;PropertyChanged?.Invoke(this,new(nameof(Chosen)));}}
 public event PropertyChangedEventHandler? PropertyChanged;
 public Card(Entry e,BitmapImage? image,bool live){
  Save=e;Image=image;Live=live;
  var r=e.Fields==""?default:JsonSerializer.Deserialize<JsonElement>(e.Fields);
  int Field(string key)=>r.ValueKind==JsonValueKind.Object&&r.TryGetProperty(key,out var v)&&v.TryGetInt32(out int n)?n:-1;
  int Number(string s,int fallback)=>int.TryParse(s,out int n)?n:fallback;
  ChapterNo=Number(e.Chapter.Replace("Chapter ",""),999);
  Run=Number(e.Part("Number of Playthroughs:"),Field("MainCampaignClearCount")>=0?Field("MainCampaignClearCount")+1:-1);
  Progress=Field("SaveSlotProgressNo");Count=Number(e.Part("Times Saved:"),Field("SaveCount"));
  Goal=e.Part("Goal:") is {Length:>0} goal?goal:e.MatchedGoal??"";
  Update(e);
 }
 public void Update(Entry e){
  Save=e;Search=$"{e.Search} {e.CampaignTitle} {e.OriginName} {e.Campaign} {e.History} {e.Tags} {e.Notes} {Info} {Goal} {Mode}";
  PropertyChanged?.Invoke(this,new(null));
 }
}
record Shelf(Card[] Cards,int Columns,bool Compact);

public partial class ArchiveWindow{
 Card? selected;
 List<Card> shown=new();
 bool rebuilding,editing,compact;
 int columns;
 readonly Brush accent=new SolidColorBrush(Color.FromRgb(220,190,137));
 readonly Brush normal=new SolidColorBrush(Color.FromRgb(44,52,55));
 ComboBox[] Filters=>[ChapterBox,LocationBox,ModeBox,RunBox,TagBox,SlotBox,CampaignBox,LineageBox];
 void SetupBrowser(){
  Width=Math.Min(1360,SystemParameters.WorkArea.Width-30);
  Height=Math.Min(920,SystemParameters.WorkArea.Height-40);
  Query.TextChanged+=(_,_)=>{if(!rebuilding)Filter();};
  foreach(var box in Filters.Append(SortBox))box.SelectionChanged+=(_,_)=>{
   if(rebuilding)return;
   if(box==CampaignBox||box==LineageBox)LinkScopes(box);
   Filter();
  };
  SettingsButton.Click+=(_,_)=>SettingsPopup.IsOpen=true;
  SettingsPopup.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)SettingsPopup.IsOpen=false;};
  MoreFilters.Click+=(_,_)=>{
   FilterPanel.Visibility=FilterPanel.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
   UpdateFilterBar();
  };
  Stars.Click+=(_,_)=>{favorites=!favorites;Filter();};
  Reset.Click+=(_,_)=>ResetBrowser();
  GridView.Click+=(_,_)=>View(false);ListView.Click+=(_,_)=>View(true);
  Zoom.ValueChanged+=(_,_)=>ArrangeCards(false,true);
  Rows.SizeChanged+=(_,_)=>ArrangeCards(false);
  Rows.PreviewKeyDown+=(_,e)=>{
   int step=e.Key switch{Key.Left=>-1,Key.Right=>1,Key.Up=>-columns,Key.Down=>columns,_=>0};
   if(step==0||selected==null)return;
   var i=Math.Clamp(shown.IndexOf(selected)+step,0,shown.Count-1);
   SelectCard(shown[i]);Rows.ScrollIntoView(Rows.Items[i/columns]);e.Handled=true;
  };
  PreviewKeyDown+=(_,e)=>{
   if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){Query.Focus();Query.SelectAll();e.Handled=true;}
   if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S){if(editing)Do(()=>{});e.Handled=true;}
  };
  foreach(var t in new[]{Label,Tags,Notes,CampaignName,OriginName})t.TextChanged+=(_,_)=>{if(!rebuilding&&selected!=null)CheckEdits();};
  Update.Click+=(_,_)=>Do(()=>{});
  Closing+=(_,e)=>{try{Commit();}catch(Exception problem){e.Cancel=true;MessageBox.Show(problem.Message,"Could not save notes");}};
  var pref=Path.Combine(lib.Root,"Browse.json");
  bool useList=false;
  try{
   if(File.Exists(pref)){
    var settings=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(pref));
    useList=settings.GetProperty("list").GetBoolean();
    Zoom.Value=Math.Clamp(settings.GetProperty("size").GetDouble(),Zoom.Minimum,Zoom.Maximum);
    SortBox.SelectedIndex=Math.Clamp(settings.GetProperty("sort").GetInt32(),0,4);
   }
  }catch(Exception){/* An unreadable local preference must not block capture. */}
  Closed+=(_,_)=>{
   try{Library.Write(pref,JsonSerializer.SerializeToUtf8Bytes(new{list=compact,size=Zoom.Value,sort=inBin?savedSort:SortBox.SelectedIndex}));}
   catch(IOException){}catch(UnauthorizedAccessException){}
  };
  View(useList);
 }
 string NormalizedTags()=>string.Join(", ",Tags.Text.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase));
 void CheckEdits(){
  var e=Selected;
  OriginHint.Visibility=OriginName.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
  CampaignHint.Visibility=CampaignName.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
  editing=e!=null&&(Notes.Text!=e.Notes||Label.Text.Trim()!=e.Label||NormalizedTags()!=e.Tags||
   (e.Campaign!=""&&(CampaignName.Text.Trim()!=e.CustomName||OriginName.Text.Trim()!=e.OriginName)));
  Update.IsEnabled=editing;
 }
 void Commit(){
  if(!editing||selected==null)return;
  var tags=NormalizedTags();
  var e=selected.Save with{Label=Label.Text.Trim(),Tags=tags,Notes=Notes.Text};
  string campaign=CampaignName.Text.Trim(),origin=OriginName.Text.Trim();
  lib.Annotate(e.Id,e.Label,e.Tags,e.Notes,e,campaign,origin);
  if(e.Campaign!=""&&(campaign!=e.CustomName||origin!=e.OriginName)){
   e=e with{CustomName=campaign,OriginName=origin};
   foreach(var c in all.Where(c=>c.Save.Origin==e.Origin))
    c.Update(c.Save with{OriginName=origin,CustomName=c.Save.Campaign==e.Campaign?campaign:c.Save.CustomName});
   rebuilding=true;
   try{CampaignOptions();}finally{rebuilding=false;}
  }
  selected.Update(e);editing=false;Update.IsEnabled=false;
  rebuilding=true;
  try{Options(TagBox,"All tags",all.SelectMany(c=>c.Labels).Order(StringComparer.OrdinalIgnoreCase));}
  finally{rebuilding=false;}
 }
 void ResetBrowser(){
  rebuilding=true;Query.Clear();foreach(var b in Filters)b.SelectedIndex=0;favorites=false;CampaignOptions();rebuilding=false;Filter();
 }
 void View(bool list){
  compact=list;ScaleTools.Visibility=list?Visibility.Collapsed:Visibility.Visible;
  foreach(var b in new[]{GridView,ListView}){
   bool active=(b==ListView)==list;
   b.Background=active?accent:normal;b.Foreground=active?Brushes.Black:Brushes.White;
  }
  ArrangeCards(true,true);
 }
 void Options(ComboBox box,string first,IEnumerable<string> values){
  var old=box.SelectedItem as string;
  var options=values.Prepend(first).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  box.ItemsSource=options;box.SelectedIndex=Math.Max(0,options.FindIndex(x=>string.Equals(x,old,StringComparison.OrdinalIgnoreCase)));
 }
 sealed record Scope(string? Key,string Title){
  public override string ToString()=>Title;
 }
 void CampaignOptions(){
  var known=all.Select(c=>c.Save).Where(e=>e.Campaign!="").ToList();
  void Populate(ComboBox box,string title,Func<Entry,string> key){
   var prior=(box.SelectedItem as Scope)?.Key;
   var options=new List<Scope>{new(null,title)};
   var origin=box==CampaignBox?(LineageBox.SelectedItem as Scope)?.Key:null;
   foreach(var group in known.Where(e=>origin==null||origin==e.Origin).GroupBy(key)){
    var id=group.Key;
    var label=box==LineageBox?group.First().OriginName:group.First().CustomName;
    var name=label==""?"":label+"   ·   ";
    var prefix=box==LineageBox?"Origin ":"Run "+group.First().CampaignRound+"   ·   ";
    options.Add(new(id,$"{name}{prefix}{id[..8]}    ({group.Count()})"));
   }
   if((origin==null||origin=="")&&all.Count>known.Count)options.Add(new("",$"Unclassified    ({all.Count-known.Count})"));
   box.ItemsSource=options;box.SelectedIndex=Math.Max(0,options.FindIndex(o=>o.Key==prior));
  }
  Populate(LineageBox,"All origins",e=>e.Origin);
  Populate(CampaignBox,"All campaigns",e=>e.Campaign);
 }
 void RefreshList(){
  Install.IsEnabled=!File.Exists(lib.Plugin);Install.Content=Install.IsEnabled?"Enable REFramework":"REFramework connected";
  BinHeader();
  all=lib.List(inBin).Select(e=>new Card(e,Photo(e.Pattern),lib.Live(e))).ToList();
  rebuilding=true;
  CampaignOptions();
  Options(ChapterBox,"All chapters",all.OrderBy(c=>c.ChapterNo).Select(c=>c.ChapterLabel));
  Options(LocationBox,"All locations",all.Select(c=>c.Location).Order());
  Options(ModeBox,"All difficulties",all.Select(c=>c.Mode).Order());
  Options(RunBox,"All playthroughs",all.OrderBy(c=>c.Run).Select(c=>c.RunLabel));
  Options(TagBox,"All tags",all.SelectMany(c=>c.Labels).Order(StringComparer.OrdinalIgnoreCase));
  Options(SlotBox,"All slots",all.OrderBy(c=>c.Save.Slot).Select(c=>c.Save.SlotName));
  rebuilding=false;Filter(true);
 }
 void Filter(bool background=false){
  if(rebuilding)return;
  if(!background)try{Commit();}catch(Exception ex){Status.Text=ex.Message;return;}
  var tokens=Query.Text.Split(' ',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
  bool Match(ComboBox box,string value)=>box.SelectedIndex<=0||(string)box.SelectedItem==value;
  var campaign=(CampaignBox.SelectedItem as Scope)?.Key;
  var lineage=(LineageBox.SelectedItem as Scope)?.Key;
  var cards=all.Where(c=>(campaign==null||campaign==c.Save.Campaign)&&(lineage==null||lineage==c.Save.Origin)&&(!favorites||c.Save.Star)&&Match(ChapterBox,c.ChapterLabel)&&Match(LocationBox,c.Location)
    &&Match(ModeBox,c.Mode)&&Match(RunBox,c.RunLabel)&&Match(SlotBox,c.Save.SlotName)
    &&(TagBox.SelectedIndex<=0||c.Labels.Contains((string)TagBox.SelectedItem,StringComparer.OrdinalIgnoreCase))
    &&tokens.All(q=>c.Search.Contains(q,StringComparison.OrdinalIgnoreCase)));
  shown=(SortBox.SelectedIndex switch{
   1=>cards.OrderBy(c=>c.Save.Stamp).ThenBy(c=>c.Save.Id),
   2=>cards.OrderBy(c=>c.ChapterNo).ThenBy(c=>c.Progress<0?999:c.Progress).ThenBy(c=>c.Run).ThenBy(c=>c.Count).ThenBy(c=>c.Save.Stamp),
   3=>cards.OrderBy(c=>c.Location).ThenByDescending(c=>c.Save.Stamp),
   4=>cards.OrderBy(c=>c.Save.Slot).ThenByDescending(c=>c.Save.Stamp),
   _=>cards
  }).ToList();
  Stars.Foreground=favorites?accent:Brushes.White;Stars.Tag=favorites?"\uE735":"\uE734";
  UpdateFilterBar();
  Reset.IsEnabled=favorites||tokens.Length>0||Filters.Any(b=>b.SelectedIndex>0);
  var next=shown.Find(c=>c.Save.Id==Selected?.Id)??shown.FirstOrDefault();
  SelectCard(next);ArrangeCards(true,!background);
  Empty.Text=inBin&&all.Count==0?"The Recycle Bin is empty.":"No saves match these filters.";
  Empty.Visibility=shown.Count==0?Visibility.Visible:Visibility.Collapsed;
  CountText.Text=shown.Count==all.Count?(all.Count==1?"1 save":$"{all.Count:N0} saves"):$"{shown.Count:N0} of {all.Count:N0} saves";
  ShowStatus();
 }
 void ArrangeCards(bool force,bool reveal=false){
  var width=Rows.ActualWidth>0?Rows.ActualWidth:880;
  int n=compact?1:Math.Max(1,(int)((width-20)/Zoom.Value));
  if(!force&&n==columns)return;
  columns=n;Rows.ItemsSource=shown.Chunk(n).Select(chunk=>new Shelf(chunk,n,compact)).ToArray();
  if(reveal&&selected!=null)Rows.ScrollIntoView(Rows.Items[shown.IndexOf(selected)/columns]);
 }
 void Pick(object sender,RoutedEventArgs args){if(sender is Button{DataContext:Card card})SelectCard(card);}
 void SelectCard(Card? card){
  if(ReferenceEquals(selected,card)&&card!=null&&!editing)return;
  bool keepDraft=editing&&card!=null&&Selected?.Id==card.Save.Id;
  if(!keepDraft)try{Commit();}catch(Exception e){Status.Text=e.Message;return;}
  long? previous=Selected?.Id;
  var previousCampaign=Selected?.Campaign;
  if(selected!=null)selected.Chosen=false;
  selected=card;
  Panel.Visibility=card==null?Visibility.Collapsed:Visibility.Visible;
  if(card==null)return;
  card.Chosen=true;
  var e1=card.Save;
  Preview.Source=card.Image;Scene.Text=e1.Place;Summary.Text=e1.SlotName+"    /    "+card.ChapterLabel;
  Missing.Visibility=card.Image==null?Visibility.Visible:Visibility.Collapsed;
  var source=e1.Source is "Native menu" or "Menu observation"?"Observed in the game menu":"Matched from the game image table";
  PreviewArea.ToolTip=e1.Pattern is int id?$"Thumbnail {id:00}  ·  {source}\n{e1.Sha}":e1.Sha;
  Description.Visibility=card.Goal==""?Visibility.Collapsed:Visibility.Visible;
  Description.Text=card.Goal;
  Facts.Text=card.Mode+"    ·    "+card.Info;
  var playtime=e1.Detail.Split('\n').FirstOrDefault(s=>TimeSpan.TryParse(s.Trim(),out _)&&s.Contains(':'));
  When.Text=e1.Date+(playtime==null?"":"    ·    "+playtime.Trim()+" played");
  Description.ToolTip=e1.Detail;Facts.ToolTip=e1.Detail;
  Naming.Visibility=e1.Campaign==""?Visibility.Collapsed:Visibility.Visible;
  Family.Visibility=e1.Campaign==""?Visibility.Visible:Visibility.Collapsed;
  if(e1.Campaign!=""){
   OriginHint.Text=e1.Origin[..8];CampaignHint.Text=e1.Campaign[..8];
   var chain=string.Join("\n→ ",e1.History.Split(',',StringSplitOptions.RemoveEmptyEntries).Append(e1.Campaign));
   OriginName.ToolTip=$"Shared across the entire lineage\n{chain}";
   CampaignName.ToolTip=$"Shared across this run\n{e1.Campaign}";
  }
  // Metadata can arrive while the user is already typing a note.
  if(keepDraft&&previousCampaign!=e1.Campaign){
   rebuilding=true;CampaignName.Text=e1.CustomName;OriginName.Text=e1.OriginName;rebuilding=false;
  }
  if(!keepDraft){
  rebuilding=true;
  CampaignName.Text=e1.CustomName;
  OriginName.Text=e1.OriginName;
  if(Label.Text!=e1.Label)Label.Text=e1.Label;
  if(Tags.Text!=e1.Tags)Tags.Text=e1.Tags;
  if(Notes.Text!=e1.Notes)Notes.Text=e1.Notes;
  rebuilding=false;editing=false;Update.IsEnabled=false;
  }
  CheckEdits();
  if(previous!=e1.Id)Inspector.ScrollToTop();
  Star.Content=e1.Star?"\uE735":"\uE734";Star.Foreground=e1.Star?accent:Brushes.White;
  RemoveVersion.IsEnabled=!card.Live;
  RemoveVersion.Content=inBin?"Delete forever":"Delete";
  RemoveVersion.ToolTip=inBin?"Permanently delete this archived version":"Move to Recycle Bin  •  Delete";
  Restore.Tag=inBin?"\uE7A7":card.Live?"\uE73E":e1.Slot==0?"\uE8B7":"\uE777";
  if(inBin){
   Restore.IsEnabled=true;Restore.Content="Recover";
   Hint.Visibility=Visibility.Visible;Hint.Text="Recover returns this version to the archive. Game files stay unchanged.";
   return;
  }
  Restore.IsEnabled=!card.Live&&e1.Slot>0;
  Restore.Content=card.Live?"Current version":e1.Slot==0?"Autosave • archive only":"Restore to "+e1.SlotName;
  Hint.Visibility=card.Live||e1.Slot==0?Visibility.Collapsed:Visibility.Visible;
  Hint.Text="Close RE4R and disable Steam Cloud to restore.";
 }
 void ShowStatus()=>Status.Text=monitor is {Status.Length:>0}?monitor.Status:"Watching saves    /    Keep the archive open during play";
}
