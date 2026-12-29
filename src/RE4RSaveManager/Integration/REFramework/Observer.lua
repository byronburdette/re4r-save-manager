-- RE4R Save Manager observer 2.0.0 protocol 2
-- Main story. Read file details separately from the global menu cache.
-- Opt in at script startup only. See docs/REFramework.md.
local okConfig,config=pcall(json.load_file,"RE4RDiagnostics.json")
local expires=okConfig and type(config)=="table" and tonumber(config.expires) or 0
local diagnostics=expires>os.time() and expires<=os.time()+3600
local health={observer="2.0.0",protocol=2,session=tostring({}).."-"..os.time(),ready=false}
local lastHealth=-1
local function unhealthy(stage)
 if not health.failure then health.failure=stage;lastHealth=-1 end
end
-- Register before resolving game symbols so a failed startup cannot look healthy.
re.on_frame(function()
 local now=os.time()
 if now>=lastHealth and now-lastHealth<5 then return end
 lastHealth=now
 local ok,request=pcall(json.load_file,"RE4RRequest.json")
 if not ok or type(request)~="table" or type(request.token)~="string" or #request.token~=32 then return end
 health.token=request.token
 health.diagnostics=diagnostics
 pcall(json.dump_file,"RE4RHealth.json",health)
end)
local fields={"SlotIndex","ChapterID","Difficulty","SaveCount","MainCampaignClearCount","Stage","Purpose","SaveSlotProgressNo","LastSaveGimmickCotextID","JustChapterCleared","JustMainCampaignCleared"}
local key="<Info>k__BackingField"
local plans,rows={},{}
for i=1,20 do
 local ok,p=pcall(json.load_file,"RE4RRestore"..i..".json")
 if ok and p and p.slot==i and p.row and p.row.SlotIndex==i then plans[i]=p end
end
local verified={}
local function matchesStamp(plan,value)
 return value==plan.stamp or value==plan.sessionStamp or value==verified[plan.slot]
end
local function confirmTimes(job,session,hashes)
 if job.session~=session or type(job.confirmed)~="table" or type(hashes)~="table" then return end
 for i,p in pairs(plans) do
  local k="s"..i
  local proof=job.confirmed[k]
  if type(proof)=="table" and type(proof.sha)=="string" and proof.sha==hashes[k] and
     type(proof.stamp)=="string" and (tonumber(proof.stamp)==tonumber(p.stamp)-1 or
      (tonumber(p.sessionStamp) and tonumber(proof.stamp)==tonumber(p.sessionStamp)-1)) then
   verified[i]=proof.stamp
  end
 end
end
local function info(o)
 local r={}
 for _,k in ipairs(fields) do r[k]=o:get_field(k) end
 return r
end
local function check(o,r)
 for _,k in ipairs(fields) do assert(r[k]~=nil and o:get_field(k)==r[k],k) end
end
local function make(o,r)
 local t="chainsaw.gui.SaveSlotInfo"
 local c=assert(sdk.create_instance(t,true))
 c:add_ref()
 assert(c:get_reference_count()>0,"new row not retained")
 sdk.find_type_definition(t):get_method(".ctor(chainsaw.gui.SaveSlotInfo)"):call(c,o)
 assert(c:get_address()~=o:get_address())
 for _,k in ipairs(fields) do
  if r[k]~=o:get_field(k) then c:set_field(k,r[k]) end
 end
 check(c,r)
 return c
end
local frame,prior,since,done=0,nil,0,false
local dirty,seq,depth,active,failed=false,0,0,{},false
local function issue(e)
 unhealthy("menu restore")
 if not failed then log.error("RE4RRestore "..tostring(e)) end
 failed=true
end
-- A copy lives only for the current draw. Never read a cached game object later.
local diag={revision=2,slots={},visible={},screens={}}
local diagDirty=true
local function note(i)
 local key=tostring(i)
 if not diag.slots[key] then diag.slots[key]={draws=0,swaps=0,restores=0,errors=0} end
 return diag.slots[key]
end
local function restore(a)
 a.d:call("set_Info",a.o)
 assert(a.d:get_field(key):get_address()==a.o:get_address(),"original row not restored")
 if diagnostics then a.stat.restores=a.stat.restores+1 end
end
local function apply(i,d,o,p,stat)
 local c=make(o,p.row)
 local refs=c:get_reference_count()
 assert(refs>0,"temporary row not retained")
 local item={d=d,o=o,c=c,stat=stat}
 active[#active+1]=item
 d:call("set_Info",c)
 assert(d:get_field(key):get_address()==c:get_address(),"temporary row not installed")
 check(c,p.row)
 if diagnostics then stat.swaps=stat.swaps+1;stat.refs=refs end
 return c
end
-- The manual list can omit the autosave. Never treat a UI index as a slot ID.
local function screen(m,source)
 local fs=m:get_field("_CurrSaveFileDetails")
 local ds=m:get_field("_CurrSaveSlotDetails")
 local nf=fs and fs:call("get_Count") or 0
 local nd=ds and ds:call("get_Count") or 0
 if not diagnostics then return {files=nf,details=nd},fs,ds,"normal" end
 local mode=tostring(m:get_field("<CurrMode>k__BackingField"))
 local campaign=tostring(m:get_field("<CurrCampaignIdentifier>k__BackingField"))
 local id=table.concat({mode,campaign,nf,nd},"/")
 local view=diag.screens[id]
 if not view then
  view={mode=mode,campaign=campaign,files=nf,details=nd,draw=0,late=0,visible={},mapped={},first=frame}
  diag.screens[id]=view;diagDirty=true
 end
 view[source]=view[source]+1
 view.last=frame
 return view,fs,ds,id
end
-- Keep lookup results outside the restore row. Only cache plain strings and
-- method definitions. A menu instance is valid only inside its callback.
local messages,english={},nil
local function lookup(owner,method,host,id)
 if not id or id<=0 or id>=4294967295 then return end
 local cacheKey=method..":"..id
 if messages[cacheKey] then return messages[cacheKey] end
 local fn=sdk.find_type_definition(owner):get_method(method)
 if fn:is_static() then host=nil
 elseif not host then
  if owner~="chainsaw.PurposeManager" then return end
  host=sdk.get_managed_singleton(owner)
  if not host then return end
 end
 local guid=fn:call(host,id)
 if not guid then return end
 if not english then
  for _,candidate in ipairs(sdk.find_type_definition("via.gui.message"):get_methods()) do
   if candidate:get_name()=="get" then
    local args=candidate:get_param_types()
    if #args==2 and args[1]:get_full_name()=="System.Guid" and args[2]:get_full_name()=="via.Language" then
     english=candidate;break
    end
   end
  end
 end
 if not english then return end
 local text=english:call(nil,guid,1)
 if type(text)=="string" and text:find("%S") and not text:find("<",1,true) and not text:find("#Rejected#",1,true) then
  messages[cacheKey]=text
  return text
 end
end
local function labels(m,r)
 if r.JustMainCampaignCleared then return end
 local okArea,area=pcall(lookup,"chainsaw.SaveLoadMenuGuiBehavior","getSavePointText",m,r.LastSaveGimmickCotextID)
 local okGoal,goal=pcall(lookup,"chainsaw.PurposeManager","getPurposeAsGuid",nil,r.Purpose)
 if not okArea then area=nil end
 if not okGoal then goal=nil end
 if area or goal then return {point=r.LastSaveGimmickCotextID,purpose=r.Purpose,area=area,goal=goal} end
end
local function scan(args)
 if failed then return end
 local m=sdk.to_managed_object(args[2])
 local view,fs,ds=screen(m,"draw")
 if not fs or not ds or view.files>21 or view.details>21 then return end
 local files,positions={},{}
 for j=0,view.files-1 do
  local wrapper=fs:call("get_Item",j)
  local f=wrapper and wrapper:get_field("<SaveFileDetail>k__BackingField")
  if f and not f:call("get_EmptyData") and not f:call("get_DataCrashed") then
   local slot=f:call("get_Slot")
   if slot and slot>=0 and slot<=20 then
    if positions[slot]~=nil then files[slot]=nil else files[slot]=f;positions[slot]=j end
   end
  end
 end
 for j=0,view.details-1 do
  local d=ds:call("get_Item",j)
  local o=d and d:get_field(key)
  local i=o and o:get_field("SlotIndex")
  local f=i and files[i]
  if f and o then
   local stamp=f:call("get_LastUpdateTimeStamp")
   local detail=f:call("get_Detail")
   local k=tostring(i)
   local p=plans[i]
   if p then
    local stat=note(i)
    local matched=p.detail==detail and matchesStamp(p,tostring(stamp//10000000))
    if diagnostics then
     stat.draws=stat.draws+1
     stat.frame=frame
     stat.matched=matched
     stat.original=info(o)
     diagDirty=true
    end
    if matched then
     local n=#active
     local ok,c=pcall(apply,i,d,o,p,stat)
     if ok then o=c
     else
      unhealthy("menu correction")
      stat.errors=stat.errors+1
      stat.lastError=tostring(c)
      if stat.errors==1 then log.error("RE4RRestore slot "..k.." "..tostring(c)) end
      if #active>n then
       restore(active[n+1])
       active[n+1]=nil
      end
     end
    end
    if diagnostics then
     stat.display=info(o)
    view.mapped[k]={fileIndex=positions[i],detailIndex=j,matched=stat.matched,
     originalChapter=stat.original.ChapterID,originalCount=stat.original.SaveCount,
     chapter=stat.display.ChapterID,count=stat.display.SaveCount,frame=frame}
    end
   end
   if detail and (not rows[k] or rows[k].needsMenu or rows[k].stamp~=tostring(stamp) or rows[k].description~=detail or rows[k].row.SaveCount~=o:get_field("SaveCount") or rows[k].row.ChapterID~=o:get_field("ChapterID") or
      rows[k].row.Purpose~=o:get_field("Purpose") or rows[k].row.LastSaveGimmickCotextID~=o:get_field("LastSaveGimmickCotextID") or
      rows[k].row.JustMainCampaignCleared~=o:get_field("JustMainCampaignCleared")) then
    done=false;since=frame
    local row=info(o)
    rows[k]={stamp=tostring(stamp),description=detail,row=row,labels=labels(m,row)}
    dirty=true
   end
  end
 end
end
local function finish()
 for j=#active,1,-1 do
  local ok,e=pcall(restore,active[j])
  active[j]=nil
  if not ok then issue(e) end
 end
end
sdk.hook(sdk.find_type_definition("chainsaw.SaveLoadMenuGuiBehavior"):get_method("draw"),function(args)
 depth=depth+1
 if depth==1 then
  local ok,e=pcall(scan,args)
  if not ok then finish();issue(e) end
 end
end,function(ret)
 if depth==1 then finish() end
 depth=depth-1
 return ret
end)
re.on_frame(function()
 if dirty then
  seq=seq+1
  local ok,v=pcall(json.dump_file,"RE4RRows"..(seq%2)..".json",rows)
  dirty=not ok or v==false
  if dirty then unhealthy("menu write") end
 end
end)
-- Observe only stable menu items. Match by native date, time and count in the desktop app.
local function collect(o,depth,t)
 if not o or depth>10 then return end
 local name=o:call("get_Name")
 if name=="m_time" or name=="m_date" or name=="m_saves" then
  t[name]=o:call("get_Message")
 elseif diagnostics and (name=="m_chapter" or name=="m_area_purpose" or name=="m_rounds_num") then
  local ok,x=pcall(function()return o:call("get_Message") end)
  if ok and type(x)=="string" then t[name]=x end
 elseif name=="image_chp" then t.pattern=o:call("get_UVPatternNo") end
 local c=o:call("get_Child")
 for _=1,60 do
  if not c then break end
  collect(c,depth+1,t)
  c=c:call("get_Next")
 end
end
local lastRead,lastView,lastSeen=-100,nil,-100
local function inspect(a)
 local m=sdk.to_managed_object(a[2])
 local view,fs,ds,id=screen(m,"late")
 local index=m:get_field("<CurrSelectedIndex>k__BackingField")
 if lastView~=id or frame-lastSeen>5 or prior~=index then prior=index;since=frame;done=false;lastView=id end
 lastSeen=frame
 if (done and frame-lastRead<90) or frame-since<12 then return end
 lastRead=frame
 done=true
 if diagnostics then
  -- Record list identities independently of draw, including menus that bypass it.
  local layout={files={},details={},selected=index,at=frame}
  view.layout=layout
  diagDirty=true
  for j=0,math.min(32,view.files)-1 do
   local w=fs:call("get_Item",j)
   local f=w and w:get_field("<SaveFileDetail>k__BackingField")
   if f then
    local i=f:call("get_Slot")
    local v={slot=i}
    if plans[i] then
     v.stamp=tostring(f:call("get_LastUpdateTimeStamp")//10000000)
     v.detailMatch=plans[i].detail==f:call("get_Detail")
     v.stampMatch=matchesStamp(plans[i],v.stamp)
    end
    layout.files[tostring(j)]=v
   end
  end
  for j=0,math.min(32,view.details)-1 do
   local d=ds:call("get_Item",j)
   local o=d and d:get_field(key)
   if o then layout.details[tostring(j)]={slot=o:get_field("SlotIndex"),count=o:get_field("SaveCount")} end
  end
 end
 local list=m:get_field("_ScrollList")
 if not list then return end
 local c=list:call("get_Child")
 for _=1,40 do
  if not c then break end
  if c:get_type_definition():get_full_name()=="via.gui.SelectItem" then
   local t={}
   collect(c,0,t)
   if t.m_date and t.m_time and t.m_saves and t.pattern then
    local dateKey=t.m_date.." "..t.m_time
    if diagnostics and #dateKey==19 then
     diag.visible[dateKey]=t
     view.visible[dateKey]=t
     diagDirty=true
    end
    for _,v in pairs(rows) do
     local count=v.row.SaveCount
     if count and tonumber(t.m_saves:match("(%d+)%s*$"))==count and t.pattern>=0 and t.pattern<32 then
      v.observed=v.observed or {}
      local k=t.m_date.." "..t.m_time
      if v.observed[k]==nil then v.observed[k]=t.pattern;dirty=true
      elseif v.observed[k]~=t.pattern and v.observed[k]~=-1 then v.observed[k]=-1;dirty=true end
     end
    end
   end
  end
  c=c:call("get_Next")
 end
end
local warned=false
sdk.hook(sdk.find_type_definition("chainsaw.SaveLoadMenuGuiBehavior"):get_method("lateUpdateOnActive"),function(a)
 local ok,e=pcall(inspect,a)
 if not ok and not warned then unhealthy("thumbnail read");log.error("RE4RRestore image "..tostring(e));warned=true end
end,function(ret)return ret end)
local lastFlush=-100
re.on_frame(function()
 frame=frame+1
 if diagnostics and frame%60==0 and os.time()>=expires then diagnostics=false end
 if diagnostics and diagDirty and frame-lastFlush>=15 then
  diag.stopped=failed
  diag.frame=frame
  pcall(json.dump_file,"RE4RMenuCheck.json",diag)
  lastFlush=frame
  diagDirty=false
 end
end)
-- Read-only save-time observations. Store plain Lua values only across frames.
local trace={revision=3,types={},hooks={},calls={},errors={},events={}}
local traceDirty=true
local function reportError(name,e)
 unhealthy(name)
 if trace.errors[name]==nil then trace.errors[name]=tostring(e);traceDirty=true;log.error("RE4R observer "..name..": "..tostring(e)) end
end
local function describe(name)
 local t=sdk.find_type_definition(name)
 if not t then return end
 local item={fields={},methods={}}
 trace.types[name]=item
 for _,f in ipairs(t:get_fields()) do item.fields[f:get_name()]=f:get_type():get_full_name() end
 for _,method in ipairs(t:get_methods()) do
  local p={}
  for _,v in ipairs(method:get_param_types()) do p[#p+1]=v:get_full_name() end
  item.methods[method:get_name().."("..table.concat(p,",")..")"]=method:get_return_type():get_full_name()
 end
end
if diagnostics then
for _,n in ipairs({"share.SaveDataManager","share.GameSaveRequestArgs","chainsaw.ChainsawGameSaveRequestArgs","chainsaw.SaveFlowController","chainsaw.SaveSlotInfoManager","chainsaw.SaveDataSlot","via.storage.saveService.SaveService","chainsaw.SaveDataDetailSettingUserdata",
 "chainsaw.SaveDataDetailSetting","chainsaw.DifficultyMessageSetting","chainsaw.SaveLoadMenuGuiManager",
 "chainsaw.SaveLoadMenuGuiBehavior","chainsaw.gui.SaveSlotInfo",
 "chainsaw.GameSaveSlotDetailContents.GameSaveSlotDetailContents_Ver0x07"}) do
 local ok,e=pcall(describe,n)
 if not ok then trace.errors[n]=tostring(e) end
end
end
local function record(item)
 if not diagnostics then return end
 table.insert(trace.events,item)
 if #trace.events>64 then table.remove(trace.events,1) end
 traceDirty=true
end
local function watch(class,name,fn)
 local ok,e=pcall(function()
  local method=assert(sdk.find_type_definition(class):get_method(name))
  sdk.hook(method,function(a)
   if diagnostics then trace.calls[name]=(trace.calls[name] or 0)+1 end
   local success,err=pcall(fn,a)
   if not success then reportError(name,err) end
  end,function(ret)return ret end)
  if diagnostics then trace.hooks[name]=true end
 end)
 if not ok then reportError(name,e) end
end
local function guid(v)
 if not v then return nil end
 local function valid(s)
  if type(s)~="string" then return end
  local h=s:lower():gsub("[{}%-]","")
  if #h==32 and not h:find("[^0-9a-f]") then return h end
 end
 local id=valid(tostring(v))
 if id then return id end
 local ok,s=pcall(function()return v:call("ToString()")end)
 if ok and valid(s) then return valid(s) end
 local ok2,s2=pcall(function()return v:call("ToString")end)
 if ok2 and valid(s2) then return valid(s2) end
 reportError("guid format",type(v).." "..tostring(s2))
end

-- Consume each serialized identity once, including autosave events.
local identity
local function serializedCampaign(obj)
 if not obj or obj:get_type_definition():get_full_name()~="chainsaw.CampaignManager.GameData" then return end
 local info=obj:get_field("_MainCampaignGameClearInfo")
 local past=info and info:get_field("_ClearedCampaignGuids")
 if not past then return end
 local n=past:call("get_Count")
 if n<0 or n>1000 then return end
 local ids={}
 for i=0,n-1 do ids[i+1]=assert(guid(past:call("get_Item",i))) end
 return {guid=assert(guid(obj:get_field("_CurrentCampaignUniqueGuid"))),history=table.concat(ids,","),
  count=obj:get_field("_SaveCount"),difficulty=obj:get_field("_CurrentDifficulty"),clears=n,frame=frame}
end
local function campaignData(ret) return serializedCampaign(sdk.to_managed_object(ret)) end
local connected,why=pcall(function()
 local method=assert(sdk.find_type_definition("chainsaw.CampaignManager"):get_method("saveGameSaveData"))
 sdk.hook(method,function() identity=nil end,function(ret)
  identity=nil
  local ok,e=pcall(campaignData,ret)
  if ok then identity=e end
  if not ok then reportError("campaign",e) end
  return ret
 end)
end)
if not connected then reportError("campaign hook",why) end
-- A normal menu load provides the saved GUID before gameplay starts.
-- Keep only plain values across hooks, never managed object references.
local selected,loading,request
watch("chainsaw.SaveLoadMenuGuiManager","setInfo",function(a)
 selected=nil
 if request then return end
 local slot=sdk.to_int64(a[3]) & 0xffffffff
 if slot>20 then return end
 local files=json.load_file("RE4RCurrentFiles.json")
 local sha=files and files["s"..slot]
 if type(sha)=="string" then selected={slot=slot,sha=sha,frame=frame} end
end)
watch("chainsaw.CampaignManager","loadGameSaveData",function(a)
 loading=nil
 local pick=selected
 selected=nil
 if not pick or frame-pick.frame>1800 then return end
 local data=campaignData(a[3])
 if data then pick.campaign=data;loading=pick end
end)
watch("chainsaw.CampaignManager","onStartInGame",function(a)
 local event=loading
 loading=nil
 if not event then return end
 local o=sdk.to_managed_object(a[2])
 local id=guid(o:get_field("<CampaignUniqueGuid>k__BackingField"))
 if id~=event.campaign.guid or o:call("get_SaveCount")~=event.campaign.count then return end
 event.chapter=o:call("get_CurrentChapter")
 event.started=id
 local mgr=sdk.get_managed_singleton("share.SaveDataManager")
 event.loaded=mgr and mgr:call("get_LastLoadSuccessedGameSlot") or -1
 json.dump_file("RE4RLoadedSave.json",event)
end)
local pending,details,serial={},{},0
-- These are independent file values, not the system menu's counters.
-- The manager also checks chapter, record shape and file identity.
local function matchingCounts(text,r)
 local lines={}
 for line in text:gsub("\r",""):gmatch("([^\n]+)") do lines[#lines+1]=line end
 if #lines~=6 and #lines~=8 then return false end
 local function number(s)
  return tonumber(s:gsub("：",":"):match(":%s*(%d+)%s*$"))
 end
 return number(lines[2])==r.SaveCount and number(lines[#lines-1])==r.MainCampaignClearCount+1
end
local function captureFile(file,source)
 if not file then return end
 local slot=file:call("get_Slot")
 local text=file:call("get_Detail")
 if type(text)~="string" or #text>2048 or #text==0 or not slot or slot<0 or slot>20 then return end
 local item={source=source,frame=frame,slot=slot,text=text,stamp=tostring(file:call("get_LastUpdateTimeStamp"))}
 record(item)
 details[#details+1]=item
 if #details>16 then table.remove(details,1) end
end
-- Observe the file description passed to the save service. Never invoke a setter.
watch("via.storage.saveService.SaveService","setSaveFileDetail",function(a)
 captureFile(sdk.to_managed_object(a[3]),"service")
end)
local attempts={}
local function readList(ev)
 local mgr=sdk.get_managed_singleton("share.SaveDataManager")
 if not mgr then reportError("manager","not available");return end
 local list=mgr:call("getSaveFileDetailList",0,20)
 if not list then reportError("list","no list");return end
 local n=list:call("get_Count")
 trace.listCount=n
 if n<1 or n>21 then return end
 for i=0,n-1 do
  local d=list:call("get_Item",i)
  local f=d and d:get_field("<SaveFileDetail>k__BackingField")
  if f and f:call("get_Slot")==ev.row.SlotIndex and not f:call("get_EmptyData") and not f:call("get_DataCrashed") then
   local text=f:call("get_Detail")
   if type(text)~="string" then return end
   local stamp=tostring(f:call("get_LastUpdateTimeStamp"))
   if not matchingCounts(text,ev.row) then return end
   record({source="file list",frame=frame,slot=ev.row.SlotIndex,count=ev.row.SaveCount,stamp=stamp})
   local k=tostring(ev.row.SlotIndex)
   local previous=rows[k]
   local names=ev.labels
   if previous and previous.labels and previous.row.LastSaveGimmickCotextID==ev.row.LastSaveGimmickCotextID and
      previous.row.Purpose==ev.row.Purpose and not ev.row.JustMainCampaignCleared then names=previous.labels end
   rows[k]={stamp=stamp,description=text,row=ev.row,labels=names,needsMenu=true}
   dirty=true
   ev.listDetail=text
   return true
  end
 end
end
watch("chainsaw.SaveLoadMenuGuiManager","addSaveSlotInfo",function(a)
 local r=info(sdk.to_managed_object(a[3]))
 local id=identity;identity=nil
 if r.SlotIndex<0 or r.SlotIndex>20 then return end
 -- A natural overwrite ends any earlier restoration override in this session.
 plans[r.SlotIndex]=nil
 serial=serial+1
 local event={revision=2,sequence=serial,frame=frame,row=r}
 if id and frame-id.frame<=120 and id.count==r.SaveCount and id.clears==r.MainCampaignClearCount and id.difficulty==r.Difficulty then
  event.campaign=id
 end
 record(event)
 pending[#pending+1]=event
 attempts[r.SlotIndex]=event
end)
re.on_frame(function()
 for j=1,#pending do
  local event=pending[j]
  local r=event.row
  event.labels=labels(nil,r)
  local candidate=event.detail
  for _,v in ipairs(details) do
   if not v.used and v.slot==r.SlotIndex and math.abs(event.frame-v.frame)<=120 and
      matchingCounts(v.text,r) then
    v.used=true
    if candidate and candidate~=v.text then candidate=nil;break end
    candidate=v.text
   end
  end
  event.detail=candidate
  local ok,result=pcall(json.dump_file,string.format("RE4RMeta%02d.json",event.sequence%32),event)
  if ok and result~=false then event.sent=true
  elseif frame-event.frame>120 then reportError("event","write failed");event.sent=true end
 end
 for j=#pending,1,-1 do if pending[j].sent then table.remove(pending,j) end end
 for slot,event in pairs(attempts) do
  local elapsed=frame-event.frame
  if elapsed==1 or elapsed==6 or elapsed==24 or elapsed==60 then
   local ok,found=pcall(readList,event)
   traceDirty=true
   if not ok then reportError("readList",found) end
   if not ok or found then attempts[slot]=nil end
  end
  if elapsed>=60 then attempts[slot]=nil end
 end
 if diagnostics and traceDirty and frame>1 then
  local ok,v=pcall(json.dump_file,"RE4RMetaReport.json",trace)
  traceDirty=not ok or v==false
 end
end)

-- A launch may recover current slots only. The desktop answers this launch's
-- challenge with the hashes of missing campaigns. Never apply a loaded game.
local boot,challenge,finished
local titleFrame,entered,lastRead,queue= -10,nil,-100,nil
local polled=-100
local function stopRecovery()
 record({source="title ended",frame=frame})
 finished=true
 request=nil
 queue=nil
end
watch("chainsaw.SaveLoadMenuGuiManager","loadSystemSaveData",function(a)
 if boot or finished then return end
 local obj=sdk.to_managed_object(a[3])
 if not obj or obj:get_type_definition():get_full_name()~="chainsaw.gui.SaveLoadMenuGuiManagerSystemSaveData" then return end
 local list=obj:get_field("SaveSlotInfos")
 if not list or list:get_size()>21 then return end
 local snapshot={}
 for i=0,list:get_size()-1 do
  local x=list[i]
  if x then
   local row=info(x)
   local k="s"..row.SlotIndex
   if snapshot[k] then return end
   snapshot[k]={row=row,restored=plans[row.SlotIndex]~=nil}
  end
 end
 boot=snapshot
 record({source="startup rows",frame=frame})
end)
watch("chainsaw.GameStateTitle","update",function(a)
 if finished or not boot then return end
 local o=sdk.to_managed_object(a[2])
 if o and o:get_field("<CurrPhase>k__BackingField")==1 then
  titleFrame=frame
  if not entered then entered=frame;record({source="title",frame=frame}) end
 elseif entered then stopRecovery() end
end)
watch("chainsaw.CampaignManager","onStartInGame",stopRecovery)
watch("share.SaveDataManager","applyLoadedGameSaveData",stopRecovery)
watch("chainsaw.SaveLoadMenuGuiManager","onGameLoadCompleted",function(a)
 if not request or finished then return end
 local ev=sdk.to_managed_object(a[3])
 if ev:call("get_SlotId")~=request.slot or ev:call("get_Result")~=0 then stopRecovery();return end
 request.completed=true
end)
local function bootDetails(m)
 local list=m:call("getSaveFileDetailList",0,20)
 if not list then return end
 for j=0,math.min(21,list:call("get_Count"))-1 do
  local d=list:call("get_Item",j)
  local f=d and d:get_field("<SaveFileDetail>k__BackingField")
  if f and not f:call("get_EmptyData") and not f:call("get_DataCrashed") then
   local item=boot["s"..f:call("get_Slot")]
   if item then
    item.detail=f:call("get_Detail")
    item.stamp=tostring(f:call("get_LastUpdateTimeStamp"))
   end
  end
 end
end
local function recovery()
 if finished or not entered then return end
 if frame-entered>7200 then stopRecovery();return end
 if frame-titleFrame>1 then return end
 if frame-entered<90 or frame-lastRead<10 then return end
 if challenge and not queue and frame-polled<20 then return end
 local m=sdk.get_managed_singleton("share.SaveDataManager")
 if not m or m:call("get_IsBusy") then return end
 if not challenge then
  record({source="startup request",frame=frame})
  bootDetails(m)
  challenge=tostring(boot).."-"..tostring(frame).."-"..tostring(os.time())
  json.dump_file("RE4RMissing.json",{session="waiting"})
  json.dump_file("RE4RStartup.json",{session=challenge,slots=boot})
  return
 end
 if not queue then
  polled=frame
  local job=json.load_file("RE4RMissing.json")
  if not job or job.session~=challenge then return end
  confirmTimes(job,challenge,json.load_file("RE4RCurrentFiles.json"))
  if not job.slots then stopRecovery();return end
  queue=job
 end
 if request then
  if frame-lastRead>600 then stopRecovery();return end
  if not request.completed or frame-lastRead<60 then return end
  if m:call("get_LastLoadSlot")~=request.slot or m:call("get_LastLoadSuccessedGameSlot")~=request.slot
     or not m:call("get_LoadedGamedataApplyable") then stopRecovery();return end
  local list=m:get_field("_GameSaveData"):get_field("GameSaveDataList")
  assert(list:call("get_Count")<1500)
  for j=0,list:call("get_Count")-1 do
   local obj=list:call("get_Item",j)
   if obj and obj:get_type_definition():get_full_name()=="chainsaw.CampaignManager.GameData" then
    request.campaign=serializedCampaign(obj)
    break
   end
  end
  if request.campaign then json.dump_file("RE4RRecovered"..request.slot..".json",request) end
  request=nil
  return
 end
 for i=0,20 do
  local key="s"..i
  local sha=queue.slots[key]
  if type(sha)=="string" and #sha==64 then
   queue.slots[key]=nil
   local hashes=json.load_file("RE4RCurrentFiles.json")
   if not hashes or hashes[key]~=sha then return end
   local arg=assert(sdk.create_instance("share.GameLoadRequestArgs"))
   arg:add_ref()
   arg:get_type_definition():get_method(".ctor()"):call(arg)
   selected=nil
   request={slot=i,sha=sha,session=challenge,ticket=queue.ticket}
   lastRead=frame
   m:call("requestLoadGameData",i,arg)
   return
  end
 end
 stopRecovery()
end
re.on_frame(function()
 if finished or not entered then return end
 local ok,e=pcall(recovery)
 if not ok then stopRecovery();reportError("title recovery",e) end
end)
health.ready=true
