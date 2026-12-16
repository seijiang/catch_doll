// 固定60Hz生产控制器+真实PhysX加速验收；直接使用当前生产配表，不覆写目录价格。
var b=CatchDoll.GameBootstrap.Instance;
if(b!=null&&b.Flow!=null)b.Flow.ForceStartClawForTests();else if(b!=null&&b.HUD!=null&&b.HUD.IsStartScreenVisible)b.HUD.BeginGame();var room=b.dollRoom;var crane=b.craneController;
if(room.IsSettling||crane.CurrentState!=CatchDoll.World.CraneState.Idle)return "拒绝：等待房间沉降且天车空闲。";
var originalStore=b.Store;var store=new CatchDoll.Data.GameStore("PhysicalEconomy_NoSave",false);
var storeProperty=typeof(CatchDoll.GameBootstrap).GetProperty("Store");
var fixedMethod=typeof(CatchDoll.World.CraneController).GetMethod("FixedUpdate",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
var oldPrices=new System.Collections.Generic.List<long>();foreach(var item in CatchDoll.Data.CollectibleDatabase.AllItems)oldPrices.Add(item.basePrice);
var oldRandom=UnityEngine.Random.state;float oldScale=UnityEngine.Time.timeScale,oldVolume=UnityEngine.AudioListener.volume;bool oldEnabled=crane.enabled;
var oldMode=UnityEngine.Physics.simulationMode;
string saveKey="BigCatchDoll_UnitySave_v1",worldKey="BigCatchDoll_PhysicalWorld_v2";
string saveRaw=UnityEngine.PlayerPrefs.GetString(saveKey,""),worldRaw=UnityEngine.PlayerPrefs.GetString(worldKey,"");
System.IO.File.WriteAllText(".tools/e2e-save-backup.json",saveRaw);System.IO.File.WriteAllText(".tools/e2e-world-backup.txt",worldRaw);
string path=System.IO.Path.GetFullPath("docs/reports/physical-economy-live.txt");
var lines=new System.Collections.Generic.List<string>();
lines.Add("固定60Hz生产FixedUpdate与PhysX；独立不落盘GameStore；种子103；当前生产藏品配表，不覆盖价格；实际移动/抓取/返回/落口计时，另每周期8秒开卡购买操作等待；非人工两小时试玩。");
double seconds=0,waitUntil=8;int cycles=0,empty=0,multi=0,aimIndex=0;var aim=UnityEngine.Vector3.zero;bool done=false;
UnityEditor.EditorApplication.CallbackFunction tick=null;
System.Action<string> finish=(reason)=>{
if(done)return;done=true;UnityEditor.EditorApplication.update-=tick;
lines.Add(reason+" minutes="+(seconds/60).ToString("F2")+",money="+store.State.money+",caught="+store.State.totalCaught+",opened="+store.State.totalOpened+",remaining="+room.ActiveDolls.Count+",cycles="+cycles+",empty="+empty+",multi="+multi);
var upgrades=new System.Collections.Generic.List<string>();foreach(var def in CatchDoll.Data.GameStore.UpgradeDefs)upgrades.Add(def.id+"="+store.GetUpgradeLevel(def.id));lines.Add(string.Join(",",upgrades));
for(int i=0;i<oldPrices.Count;i++)CatchDoll.Data.CollectibleDatabase.AllItems[i].basePrice=oldPrices[i];
UnityEngine.Random.state=oldRandom;UnityEngine.Time.timeScale=oldScale;UnityEngine.Physics.simulationMode=oldMode;UnityEngine.AudioListener.volume=oldVolume;
if(saveRaw.Length>0)UnityEngine.PlayerPrefs.SetString(saveKey,saveRaw);else UnityEngine.PlayerPrefs.DeleteKey(saveKey);
if(worldRaw.Length>0)UnityEngine.PlayerPrefs.SetString(worldKey,worldRaw);else UnityEngine.PlayerPrefs.DeleteKey(worldKey);UnityEngine.PlayerPrefs.Save();
if(b!=null){storeProperty.SetValue(b,originalStore,null);b.HUD.Initialize(originalStore,room,crane,b.cameraController);crane.SetExternalMoveInput(UnityEngine.Vector2.zero);crane.enabled=oldEnabled;}
lines.Add("DONE 正式存档、定价、时间、音量、随机源和模拟模式已恢复；退出Play清除测试世界。");System.IO.File.WriteAllLines(path,lines);UnityEditor.EditorApplication.isPlaying=false;
};
System.Action buy=()=>{
long budget=(long)(store.State.money*.45);int[] caps={6,11,6,6,5,5};int[] order={0,2,1,4,3,5};
foreach(int index in order){var def=CatchDoll.Data.GameStore.UpgradeDefs[index];int lv=store.GetUpgradeLevel(def.id);long cost=def.GetCost(lv);if(lv<caps[index]&&cost<=budget&&store.TryBuyUpgrade(def.id))budget-=cost;}
};
try{
storeProperty.SetValue(b,store,null);b.HUD.Initialize(store,room,crane,b.cameraController);b.HUD.gameObject.SetActive(false);
room.PrepareWorld(0,store.State.settledDollIds,store.State.worldBlessings);

UnityEngine.Random.InitState(103);UnityEngine.Time.timeScale=1;UnityEngine.AudioListener.volume=0;UnityEngine.Physics.simulationMode=UnityEngine.SimulationMode.Script;crane.enabled=false;buy();
System.IO.File.WriteAllLines(path,lines);
tick=()=>{try{
if(!UnityEngine.Application.isPlaying||b==null){finish("STOP");return;}
var watch=System.Diagnostics.Stopwatch.StartNew();
for(int step=0;step<240&&watch.ElapsedMilliseconds<100;step++){
if(crane.CurrentState==CatchDoll.World.CraneState.Idle){
if(crane.CompletedCycles>cycles){cycles=crane.CompletedCycles;if(crane.LastCycleCollected==0)empty++;if(crane.LastCycleCollected>1)multi++;
if(store.State.dollStash.Count>0)store.ExecuteGachaPull(store.State.dollStash.Count);
lines.Add("cycle="+cycles+",minutes="+(seconds/60).ToString("F2")+",caught="+crane.LastCycleCollected+",stock="+room.ActiveDolls.Count+",opened="+store.State.totalOpened+",money="+store.State.money);
System.IO.File.WriteAllLines(path,lines);
if(store.State.money>=CatchDoll.Data.CollectibleDatabase.GoalMoney){store.MarkEscaped();finish("GOAL");return;}
buy();waitUntil=seconds+8;aim=UnityEngine.Vector3.zero;}
if(seconds>=waitUntil){
if(aim==UnityEngine.Vector3.zero){
int gx=aimIndex%7-3,gz=(aimIndex/7)%5-2;aimIndex++;var point=new UnityEngine.Vector3(gx*3.5f,0,gz*4f);float score=-1000;CatchDoll.World.PlushDoll best=null;
float margin=2.6f*crane.PhysicalRig.RigScale+.3f;
foreach(var d in room.ActiveDolls){if(d==null||d.isCollected)continue;var p=d.rb.worldCenterOfMass;if(UnityEngine.Mathf.Abs(p.x)>CatchDoll.World.GiantDollRoom.RoomWidth*.5f-margin||UnityEngine.Mathf.Abs(p.z)>CatchDoll.World.GiantDollRoom.RoomDepth*.5f-margin)continue;float distance=new UnityEngine.Vector2(p.x-point.x,p.z-point.z).sqrMagnitude;if(distance>20)continue;float s=p.y-distance*.10f;if(s>score){score=s;best=d;}}
if(best!=null)aim=best.rb.worldCenterOfMass;
}
if(aim!=UnityEngine.Vector3.zero){var delta=aim-crane.ClawWorldPosition;delta.y=0;
if(delta.magnitude>.12f){var forward=UnityEngine.Camera.main.transform.forward;forward.y=0;forward.Normalize();var right=UnityEngine.Camera.main.transform.right;right.y=0;right.Normalize();var move=delta.normalized*UnityEngine.Mathf.Min(1,delta.magnitude*.8f);crane.SetExternalMoveInput(new UnityEngine.Vector2(UnityEngine.Vector3.Dot(move,right),UnityEngine.Vector3.Dot(move,forward)));}
else{crane.SetExternalMoveInput(UnityEngine.Vector2.zero);crane.TryStartDrop();aim=UnityEngine.Vector3.zero;}}
}else crane.SetExternalMoveInput(UnityEngine.Vector2.zero);
}
fixedMethod.Invoke(crane,null);UnityEngine.Physics.Simulate(1f/60);seconds+=1.0/60;
if(seconds>=180*60){finish("LIMIT 未在180模拟分钟达到目标");return;}
if(room.ActiveDolls.Count==0&&crane.CurrentState==CatchDoll.World.CraneState.Idle){finish("EMPTY 有限存量耗尽");return;}
}
store.State.playTimeSeconds=(float)seconds;
}catch(System.Exception e){finish("ERROR "+e);}};
UnityEditor.EditorApplication.update+=tick;
return "已启动真实固定步长端到端校准，独立存档，无补货/吸附/强制命中；完成自动恢复并退出Play。";
}catch(System.Exception e){finish("SETUP ERROR "+e);return e.ToString();}
