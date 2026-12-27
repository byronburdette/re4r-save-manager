using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

public partial class ArchiveWindow{
 bool inBin;
 string savedQuery="";
 bool savedFavorites;
 object?[] savedFilters=[];
 long? lastArchiveId;
 int savedSort;
 void SetupBin(){
  Bin.Click+=(_,_)=>{
   Do(SwitchBin);
   if(!inBin&&shown.Find(c=>c.Save.Id==lastArchiveId) is Card prior){
    SelectCard(prior);Rows.ScrollIntoView(Rows.Items[shown.IndexOf(prior)/columns]);
   }
  };
  EmptyBin.Click+=(_,_)=>Do(()=>ConfirmRemoval(all.Select(c=>c.Save).ToArray(),true));
  RemoveVersion.Click+=(_,_)=>RemoveSelected();
  PreviewKeyDown+=(_,e)=>{
   if(e.Key!=Key.Delete||Keyboard.Modifiers!=ModifierKeys.None||inBin||
      Keyboard.FocusedElement is TextBox or ComboBox||!Rows.IsKeyboardFocusWithin)return;
   e.Handled=true;
   if(!e.IsRepeat)RemoveSelected();
  };
 }
 void SwitchBin(){
  rebuilding=true;
  try{
   if(!inBin){
    savedQuery=Query.Text;savedFavorites=favorites;savedSort=SortBox.SelectedIndex;
    lastArchiveId=Selected?.Id;
    savedFilters=Filters.Select(b=>b.SelectedItem).ToArray();
    Query.Clear();favorites=false;SortBox.SelectedIndex=0;
    foreach(var box in Filters)box.SelectedIndex=0;
   }
   inBin=!inBin;
   var index=SortBox.SelectedIndex;
   SortBox.Items[0]=inBin?"Recently deleted":"Newest first";
   SortBox.SelectedIndex=index;
   if(!inBin){
    Query.Text=savedQuery;favorites=savedFavorites;SortBox.SelectedIndex=savedSort;
    foreach(var box in Filters)box.SelectedIndex=0;
    RefreshList();
    rebuilding=true;
    foreach(var (box,value) in Filters.Zip(savedFilters)){
     var item=value is Scope s?box.Items.Cast<Scope>().FirstOrDefault(o=>o.Key==s.Key):value;
     if(item!=null&&box.Items.Contains(item))box.SelectedItem=item;
    }
   }
  }finally{rebuilding=false;}
 }
 void BinHeader(){
  int count=lib.BinCount();
  Bin.Icon=new Wpf.Ui.Controls.SymbolIcon(inBin?Wpf.Ui.Controls.SymbolRegular.ArrowLeft24:Wpf.Ui.Controls.SymbolRegular.Delete24);
  Bin.Content=inBin?"Back to archive":$"Recycle Bin  ({count})";
  BrowserTitle.Visibility=inBin?Visibility.Visible:Visibility.Collapsed;
  EmptyBin.Visibility=inBin?Visibility.Visible:Visibility.Collapsed;
  EmptyBin.IsEnabled=count>0;
  foreach(var b in new[]{SettingsButton,Backup,Export})b.Visibility=inBin?Visibility.Collapsed:Visibility.Visible;

 }
 void RemoveSelected(){
  if(selected is not {Live:false} card)return;
  int index=shown.IndexOf(card);
  bool keyboard=Rows.IsKeyboardFocusWithin;
  Do(()=>{
   if(inBin)ConfirmRemoval([card.Save],false);
   else lib.Recycle(card.Save);
  });
  if(shown.Count>0&&index>=0&&!shown.Any(c=>c.Save.Id==card.Save.Id)){
   var next=shown[Math.Min(index,shown.Count-1)];
   SelectCard(next);Rows.ScrollIntoView(Rows.Items[shown.IndexOf(next)/columns]);
   if(keyboard)Rows.Focus();
  }
 }
 void ConfirmRemoval(Entry[] entries,bool entireBin){
  if(!inBin||entries.Length==0)return;
  var target=entireBin?$"all {entries.Length} versions in the Recycle Bin, including any hidden by filters":
   $"{entries[0].SlotName} from {entries[0].Date}";
  if(MessageBox.Show(this,$"Permanently delete {target}?\n\nThis also removes their notes and tags. This cannot be undone. Game files will stay unchanged.",
     "Delete permanently",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes)
   lib.Purge(entries);
 }
}
