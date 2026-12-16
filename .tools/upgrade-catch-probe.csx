// 升级抓取对比：基础 / 中阶(Lv4爪径+夹持+速度) / 高阶(Lv8) / 满级(Lv12)；只做真实移动+下爪，不改物理参数，不绑定娃娃。
var b=CatchDoll.GameBootstrap.Instance;
if(b==null)return "等待Bootstrap";
if(b.Flow!=null)b.Flow.ForceStartClawForTests();
var crane=b.craneController;var room=b.dollRoom;
string reportPath=System.IO.Path.GetFullPath("docs/reports/upgrade-catch-check.txt");
string saveKey="BigCatchDoll_UnitySave_v1",worldKey="BigCatchDoll_PhysicalWorld_v2",genKey="BigCatchDoll_PhysicalWorld_v3_generated";
string saveRaw=UnityEngine.PlayerPrefs.GetString(saveKey,""),worldRaw=UnityEngine.PlayerPrefs.GetString(worldKey,""),genRaw=UnityEngine.PlayerPrefs.GetString(genKey,"");
bool genExisted=UnityEngine.PlayerPrefs.HasKey(genKey);
var lines=new System.Collections.Generic.List<string>();
lines.Add("升级抓取对比（4倍时间；真实移动/下爪；不绑定/不配额；结束恢复正式存档）");
int[] sizes={0,4,8,12};int[] grips={0,4,8,12};string[] labels={"基础 3瓣","中阶 6瓣(Lv4)","高阶 6瓣(Lv8)","满级 6瓣(Lv12)"};
int level=0,trial=0;bool setup=false;bool running=false;float began=0,nextAim=0;var aim=UnityEngine.Vector3.zero;var startY=new System.Collections.Generic.Dictionary<CatchDoll.World.PlushDoll,float>();int levelCatches=0,maxCatch=0;var perTrial=new System.Collections.Generic.List<string>();int totalCatches=0;
// 用自定义统计驱动真实物理爪，不改真实商店/升级/资金；结束后恢复默认统计与正式存档。
var currentStats=new CatchDoll.Data.ComputedPlayerStats{clawScale=1f,gripStrength=1f,speedMult=1f,fingerCount=3,maxCatchCount=2,valueMult=1f,luckBonus=0f,critChance=0f};
UnityEngine.Time.timeScale=4f;
UnityEditor.EditorApplication.CallbackFunction tick=null;
UnityEditor.EditorApplication.CallbackFunction finish=()=>{
 UnityEditor.EditorApplication.update-=tick;UnityEngine.Time.timeScale=1f;crane.SetExternalMoveInput(UnityEngine.Vector2.zero);
 if(b!=null&&b.Store!=null)crane.Initialize(room,()=>b.Store.GetComputedStats());
 if(saveRaw.Length>0)UnityEngine.PlayerPrefs.SetString(saveKey,saveRaw);else UnityEngine.PlayerPrefs.DeleteKey(saveKey);
 if(worldRaw.Length>0)UnityEngine.PlayerPrefs.SetString(worldKey,worldRaw);else UnityEngine.PlayerPrefs.DeleteKey(worldKey);
 if(genExisted)UnityEngine.PlayerPrefs.SetString(genKey,genRaw);else UnityEngine.PlayerPrefs.DeleteKey(genKey);
 UnityEngine.PlayerPrefs.Save();if(b!=null&&b.Store!=null)b.Store.Load();
 lines.Add("DONE 已恢复正式存档。");System.IO.File.WriteAllLines(reportPath,lines);
};
UnityEditor.EditorApplication.CallbackFunction setupLevel=()=>{
 currentStats=new CatchDoll.Data.ComputedPlayerStats{
  clawScale=1f+sizes[level]*0.05f,
  gripStrength=1f+grips[level]*0.08f,
  speedMult=1f+8f*0.09f,
  fingerCount=CatchDoll.Data.GameStore.GetFingerCount(sizes[level]),
  maxCatchCount=2,valueMult=1f,luckBonus=0f,critChance=0f
 };
 var st=currentStats;
 crane.Initialize(room,()=>currentStats);
 lines.Add("== "+labels[level]+" scale="+st.clawScale.ToString("F2")+" fingers="+st.fingerCount+" grip="+st.gripStrength.ToString("F2")+" ==");
 trial=0;levelCatches=0;maxCatch=0;perTrial.Clear();nextAim=UnityEngine.Time.time+0.5f;aim=UnityEngine.Vector3.zero;setup=true;
};
tick=()=>{
 try{
  if(!UnityEngine.Application.isPlaying||b==null){finish();return;}
  if(room.IsSettling)return;
  if(crane.CurrentState!=CatchDoll.World.CraneState.Idle)return;
  if(!setup){setupLevel();return;}
  if(running){
   if(UnityEngine.Time.time-began>70f){lines.Add("FAIL 超时 level="+level);finish();return;}
   return;
  }
  if(UnityEngine.Time.time<nextAim)return;
  if(trial>=6){
   lines.Add("RESULT "+labels[level]+" total="+levelCatches+"/"+trial+" maxSingle="+maxCatch+" perTrial=["+string.Join(",",perTrial)+"]");
   totalCatches+=levelCatches;level++;
   if(level>=sizes.Length){lines.Add("ALL DONE total="+totalCatches);finish();return;}
   setup=false;return;
  }
  if(aim==UnityEngine.Vector3.zero){
   int gx=trial%3-1,gz=(trial/3)%2-1;var point=new UnityEngine.Vector3(gx*4.5f,0,gz*2.5f);
   var local=new System.Collections.Generic.List<CatchDoll.World.PlushDoll>();
   foreach(var d in room.ActiveDolls){if(d==null||d.isCollected)continue;var p=d.rb.worldCenterOfMass;if(new UnityEngine.Vector2(p.x-point.x,p.z-point.z).sqrMagnitude<14)local.Add(d);}
   float bestScore=-1000f;
   for(int i=0;i<local.Count;i++)for(int j=i+1;j<local.Count;j++){var p=local[i].rb.worldCenterOfMass;var q=local[j].rb.worldCenterOfMass;float gap=new UnityEngine.Vector2(p.x-q.x,p.z-q.z).sqrMagnitude;if(gap<0.8f||gap>5f||UnityEngine.Mathf.Abs(p.y-q.y)>.35f)continue;var mid=(p+q)*.5f;float sc=UnityEngine.Mathf.Min(p.y,q.y)-new UnityEngine.Vector2(mid.x-point.x,mid.z-point.z).sqrMagnitude*.10f;if(sc>bestScore){bestScore=sc;aim=mid;}}
   if(aim==UnityEngine.Vector3.zero){float bestY=-999f;foreach(var d in local){float y=d.rb.worldCenterOfMass.y;if(y>bestY){bestY=y;aim=d.rb.worldCenterOfMass;}}}
   if(aim==UnityEngine.Vector3.zero){trial++;nextAim=UnityEngine.Time.time+0.1f;return;}
  }
  var delta=aim-crane.ClawWorldPosition;delta.y=0;
  if(delta.magnitude>0.12f){var cam=UnityEngine.Camera.main;var forward=cam.transform.forward;forward.y=0;forward.Normalize();var right=cam.transform.right;right.y=0;right.Normalize();var dir=delta.normalized*UnityEngine.Mathf.Min(1f,delta.magnitude*0.85f);crane.SetExternalMoveInput(new UnityEngine.Vector2(UnityEngine.Vector3.Dot(dir,right),UnityEngine.Vector3.Dot(dir,forward)));return;}
  crane.SetExternalMoveInput(UnityEngine.Vector2.zero);
  if(crane.TryStartDrop()){began=UnityEngine.Time.time;running=true;aim=UnityEngine.Vector3.zero;nextAim=UnityEngine.Time.time+0.3f;}
 }catch(System.Exception e){lines.Add("ERROR "+e);finish();}
};
// 用 running 标记与状态转换捕获结果
UnityEditor.EditorApplication.CallbackFunction watch=()=>{
 try{
  if(!setup||!running)return;
  if(crane.CurrentState==CatchDoll.World.CraneState.Idle&&UnityEngine.Time.time>=nextAim){
   int c=crane.LastCycleCollected;perTrial.Add(c.ToString());levelCatches+=c;maxCatch=UnityEngine.Mathf.Max(maxCatch,c);running=false;trial++;nextAim=UnityEngine.Time.time+0.3f;aim=UnityEngine.Vector3.zero;
  }
 }catch(System.Exception e){lines.Add("ERROR3 "+e);finish();}
};
UnityEditor.EditorApplication.update+=tick;UnityEditor.EditorApplication.update+=watch;
return "已启动升级抓取对比，报告："+reportPath;
