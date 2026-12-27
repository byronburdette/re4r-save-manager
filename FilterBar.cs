using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public partial class ArchiveWindow{
 void LinkScopes(ComboBox changed){
  rebuilding=true;
  try{
   if(changed==LineageBox){
    // An explicit origin choice always starts with its entire family.
    CampaignBox.SelectedIndex=0;
   }else if(CampaignBox.SelectedItem is Scope {Key:string id}){
    var origin=all.First(c=>c.Save.Campaign==id).Save.Origin;
    LineageBox.SelectedItem=LineageBox.Items.Cast<Scope>().First(s=>s.Key==origin);
   }
   CampaignOptions();
  }finally{rebuilding=false;}
 }

 void UpdateFilterBar(){
  var expanded=FilterPanel.Visibility==Visibility.Visible;
  var boxes=new[]{ChapterBox,LocationBox,ModeBox,RunBox,SlotBox,TagBox};
  var active=boxes.Where(b=>b.SelectedIndex>0).ToArray();
  MoreFilters.Content="Filters"+(active.Length>0?$"  ({active.Length})":"")+(expanded?"   ▴":"   ▾");
  MoreFilters.Foreground=expanded||active.Length>0?accent:Brushes.White;
  Chips.Children.Clear();
  Chips.Visibility=active.Length==0||expanded?Visibility.Collapsed:Visibility.Visible;
  foreach(var box in active){
   string value=(box==TagBox?"Tag · ":"")+box.SelectedItem;
   var text=new TextBlock{Text=value,MaxWidth=154,TextTrimming=TextTrimming.CharacterEllipsis};
   var panel=new StackPanel{Orientation=Orientation.Horizontal};
   panel.Children.Add(text);
   panel.Children.Add(new TextBlock{Text="×",Margin=new Thickness(9,0,0,0),Foreground=accent});
   var chip=new Button{Content=panel,Padding=new Thickness(10,4,10,4),Margin=new Thickness(0,6,7,0),
    FontSize=12,Background=normal,ToolTip="Remove "+value};
   System.Windows.Automation.AutomationProperties.SetName(chip,"Remove "+value);
   chip.Click+=(_,_)=>box.SelectedIndex=0;
   Chips.Children.Add(chip);
  }
 }
}
