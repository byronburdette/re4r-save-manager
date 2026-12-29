-- Run with Lua 5.4 from the repository root. No game or user files required.
local function plan(slot, chapter)
    return {slot=slot, stamp="123456", detail="fixture "..slot, row={
        SlotIndex=slot, ChapterID=chapter, Difficulty=1, SaveCount=slot,
        MainCampaignClearCount=0, Stage=1, Purpose=2, SaveSlotProgressNo=0,
        LastSaveGimmickCotextID=3, JustChapterCleared=false, JustMainCampaignCleared=false
    }}
end
p13,p17=plan(13,21100),plan(17,21200)

for _,debugMode in ipairs({false,true}) do
local writes={}
local healthReport
hooks={};ticks={};lastError=nil
sdk={find_type_definition=function()return {get_method=function(_,k)return k end,get_fields=function()return {}end,get_methods=function()return {}end} end,hook=function(n,a,b)hooks[n]={a,b}end,to_managed_object=function(a)return a end}
re={on_frame=function(f)table.insert(ticks,f)end}
json={load_file=function(f)
if f=="RE4RRequest.json" then return {token=string.rep("a",32)} end
if f=="RE4RDiagnostics.json" and debugMode then return {expires=os.time()+600} end
if f=="RE4RRestore13.json" then return p13 elseif f=="RE4RRestore17.json" then return p17 end end,dump_file=function(f,v)writes[f]=true;if f=="RE4RHealth.json" then healthReport=v end end}
log={error=function(e)lastError=e end}

-- Share a chunk so the test can inspect the observer's draw diagnostics.
local function source(path)
    local file = assert(io.open(path, "r"))
    local text = file:read("a")
    file:close()
    return text
end
local observer = source("src/RE4RSaveManager/Integration/REFramework/Observer.lua")
local scenarios = [=[


local function obj(t)
 function t:get_field(k)return self[k]end
 function t:set_field(k,v)self[k]=v end
 function t:get_address()return self end
 function t:add_ref() self.refs=1 end
 function t:get_reference_count()return self.refs end
 return t
end
sdk.create_instance=function()return obj({})end
sdk.find_type_definition=function()return {get_method=function()return {call=function(_,c,o)for _,k in ipairs(fields) do c[k]=o[k] end end}end}end

local initial=sdk.find_type_definition
local function param(n)return {get_full_name=function()return n end}end
local getter={get_name=function()return "get"end,
 get_param_types=function()return {param("System.Guid"),param("via.Language")}end,
 call=function(_,host,guid,lang)assert(host==nil and lang==1);return guid end}
sdk.find_type_definition=function(name)
 if name=="via.gui.message" then return {get_methods=function()return {getter} end} end
 if name=="chainsaw.SaveLoadMenuGuiBehavior" or name=="chainsaw.PurposeManager" then
  return {get_method=function(_,method)
   return {is_static=function()return method=="getPurposeAsGuid"end,call=function(_,owner,id)
    if method=="getSavePointText" then assert(owner._CurrSaveSlotDetails);return "Location "..id end
    assert(owner==nil);return "Objective "..id
   end}
  end}
 end
 return initial(name)
end
local localized="Modus: Profi\nGespeichert: 5\n12:00:00\nKapitel 2\nOrt: Haus\nZiel: Weg\nDurchgänge: 3\nSprache: Deutsch"
assert(matchingCounts(localized,{SaveCount=5,MainCampaignClearCount=2}))
assert(not matchingCounts(localized,{SaveCount=6,MainCampaignClearCount=2}))
assert(not matchingCounts(localized,{SaveCount=5,MainCampaignClearCount=1}))
assert(not labels(nil,{JustMainCampaignCleared=true}))
local function list(n)
 return {call=function(s,k,i)if k=="get_Count" then return n end;assert(i>=0 and i<n);return s[i] or obj({}) end}
end
local function trial(nf,nd,mode,misalign,invalid)
 local ds,fs=list(nd),list(nf)
 local m=obj({_CurrSaveFileDetails=fs,_CurrSaveSlotDetails=ds,["<CurrMode>k__BackingField"]=mode,["<CurrCampaignIdentifier>k__BackingField"]=1})
 local orig,items={},{}
 for _,p in ipairs({p13,p17}) do
  local i=p.slot
  orig[i]=obj({SlotIndex=i,SaveCount=421,ChapterID=21300,Purpose=42,LastSaveGimmickCotextID=43})
  local d=obj({[key]=orig[i],call=function(s,k,v)assert(k=="set_Info");s[key]=v end})
  items[i]=d
  ds[i+nd-21]=d
  local f={get_Slot=i,get_LastUpdateTimeStamp=tonumber(p.stamp)*10000000,get_Detail=p.detail,get_EmptyData=false,get_DataCrashed=false}
  if i==17 then
   if p.sessionStamp then f.get_LastUpdateTimeStamp=tonumber(p.sessionStamp)*10000000 end
   if invalid=="wrongSlot" then f.get_Slot=16 end
   if invalid=="wrongTime" then f.get_LastUpdateTimeStamp=0 end
   if invalid=="empty" then f.get_EmptyData=true end
   if invalid=="crashed" then f.get_DataCrashed=true end
   if invalid=="changed" then f.get_Detail="Another save" end
  end
  local x=obj({["<SaveFileDetail>k__BackingField"]={call=function(_,k)return f[k] end}})
  fs[misalign and 20-i or i+nf-21]=x
  if invalid=="duplicate" and i==17 then fs[1]=x end
 end
 for j=1,250 do
  hooks.draw[1]({[2]=m})
  check(items[13][key],p13.row)
  assert(rows["13"].labels.area=="Location 3" and rows["13"].labels.goal=="Objective 2")
  assert(not rows["13"].row.labels)
  if invalid then assert(items[17][key]==orig[17]) else check(items[17][key],p17.row) end
  assert(hooks.draw[2](7)==7)
  assert(items[13][key]==orig[13] and items[17][key]==orig[17] and not failed)
 end
end
local job={session="launch",confirmed={s17={stamp="123455",sha="known"}}}
confirmTimes(job,"old",{s17="known"})
confirmTimes(job,"launch",{s17="other"})
assert(not matchesStamp(p17,"123455"))
confirmTimes(job,"launch",{s17="known"})
assert(matchesStamp(p17,"123455") and not matchesStamp(p17,"123454"))
trial(21,21,1,false)
trial(20,20,2,false)
p17.sessionStamp="127056"
trial(21,20,2,false)
trial(20,21,2,true)
trial(20,20,2,true)
for _,x in ipairs({"empty","wrongTime","wrongSlot","crashed","changed","duplicate"}) do trial(20,20,2,true,x) end
assert(not lastError,lastError)
if diagnostics then assert(diag.screens['2/1/20/20'].draw==2000)
else assert(next(diag.screens)==nil and next(trace.calls)==nil) end
for j=1,3 do for _,tick in ipairs(ticks) do tick() end end

]=]
assert(load(observer .. "\n" .. scenarios, "@ObserverLayouts", "t", _ENV))()
assert(healthReport.ready and not healthReport.failure and healthReport.diagnostics==debugMode)
assert(healthReport.protocol==2 and healthReport.observer=="2.0.0" and healthReport.token==string.rep("a",32))
assert(writes["RE4RRows1.json"])
assert((writes["RE4RMenuCheck.json"] or false)==debugMode)
assert((writes["RE4RMetaReport.json"] or false)==debugMode)
end
print("Passed 2,750 draws per mode and verified diagnostic file gating")
