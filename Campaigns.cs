using System.Text.Json;

sealed partial class Library{
 void EnsureCampaigns()=>Exec("""
CREATE TABLE IF NOT EXISTS campaign_names(guid TEXT PRIMARY KEY, name TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS save_campaign(save_id INTEGER PRIMARY KEY REFERENCES saves(id), guid TEXT NOT NULL, history TEXT NOT NULL);
CREATE INDEX IF NOT EXISTS by_campaign ON save_campaign(guid);
""");
 public void RenameCampaign(string guid,string name){
  if(name.Length==0)Exec("DELETE FROM campaign_names WHERE guid=$0",guid);
  else Exec("INSERT OR REPLACE INTO campaign_names(guid,name) VALUES($0,$1)",guid,name);
 }
 bool LinkCampaign(long id,JsonElement root,JsonElement row){
  if(!root.TryGetProperty("campaign",out var c)||c.ValueKind!=JsonValueKind.Object)return false;
  bool Same(string key,string field)=>c.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&
   v.TryGetInt32(out var n)&&row.GetProperty(field).GetInt32()==n;
  if(!Same("count","SaveCount")||!Same("difficulty","Difficulty")||!Same("clears","MainCampaignClearCount"))return false;
  string? Text(string k)=>c.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
  if(Text("guid") is not string guid||Text("history") is not string history)return false;
  var chain=history.Length==0?Array.Empty<string>():history.Split(',');
  if(chain.Length!=c.GetProperty("clears").GetInt32())return false;
  var unique=new HashSet<Guid>();
  foreach(var s in chain.Append(guid))
   if(!Guid.TryParseExact(s,"N",out var key)||key==Guid.Empty||!unique.Add(key))return false;
  using var cmd=Cmd("INSERT OR IGNORE INTO save_campaign(save_id,guid,history) VALUES($0,$1,$2)",id,guid.ToLowerInvariant(),history.ToLowerInvariant());
  return cmd.ExecuteNonQuery()==1;
 }
}
