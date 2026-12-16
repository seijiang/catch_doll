var b=CatchDoll.GameBootstrap.Instance;
if(b!=null&&b.Flow!=null)b.Flow.ForceStartClawForTests();else if(b!=null&&b.HUD!=null&&b.HUD.IsStartScreenVisible)b.HUD.BeginGame();
var crane=b.craneController;var room=b.dollRoom;
var report=new System.Collections.Generic.List<string>();
string reportPath=System.IO.Path.GetFullPath("docs/reports/physical-playtest-live.txt");
var aim=UnityEngine.Vector3.zero;var lastAim=aim; int trial=0;bool running=false;float began=0;float maxRise=0;int contacts=0;float nextAim=UnityEngine.Time.time+1;
var startY=new System.Collections.Generic.Dictionary<CatchDoll.World.PlushDoll,float>();
string saveKey="BigCatchDoll_UnitySave_v1",worldKey="BigCatchDoll_PhysicalWorld_v2";
string saveRaw=UnityEngine.PlayerPrefs.GetString(saveKey,""),worldRaw=UnityEngine.PlayerPrefs.GetString(worldKey,"");
System.IO.File.WriteAllText(".tools/playtest-save-backup.json",saveRaw);System.IO.File.WriteAllText(".tools/playtest-world-backup.txt",worldRaw);
b.Store.State.money=100000000000L;
for(int i=0;i<12;i++){b.Store.TryBuyUpgrade("clawSize");b.Store.TryBuyUpgrade("clawGrip");}
for(int i=0;i<8;i++)b.Store.TryBuyUpgrade("clawSpeed");
b.Store.State.money=50000;
report.Add("满级爪密集双娃落点；Lv12尺寸/Lv12夹持/Lv8速度；只移动和下爪，隔离备份，结束恢复。");
UnityEngine.Time.timeScale=4;
UnityEditor.EditorApplication.CallbackFunction tick=null;
UnityEditor.EditorApplication.CallbackFunction finish=()=>{
UnityEditor.EditorApplication.update-=tick;UnityEngine.Time.timeScale=1;crane.SetExternalMoveInput(UnityEngine.Vector2.zero);
if(saveRaw.Length>0)UnityEngine.PlayerPrefs.SetString(saveKey,saveRaw);else UnityEngine.PlayerPrefs.DeleteKey(saveKey);
if(worldRaw.Length>0)UnityEngine.PlayerPrefs.SetString(worldKey,worldRaw);else UnityEngine.PlayerPrefs.DeleteKey(worldKey);
UnityEngine.PlayerPrefs.Save();if(b!=null&&b.Store!=null)b.Store.Load();
report.Add("DONE 已恢复正式存档，测试没有免费发放资源。若再次进入Play，房间从原存量恢复。");System.IO.File.WriteAllLines(reportPath,report);
};
tick=()=>{
try{
if(!UnityEngine.Application.isPlaying||b==null){finish();return;}
if(room.IsSettling)return;
if(running){
foreach(var d in room.ActiveDolls){if(d==null||d.isCollected)continue;if(d.ClawContactCount>0&&d.LastClawContactTime>=began)contacts++;float y;if(startY.TryGetValue(d,out y))maxRise=UnityEngine.Mathf.Max(maxRise,d.rb.position.y-y);}
if(crane.CurrentState==CatchDoll.World.CraneState.Idle){report.Add("trial="+trial+",seconds="+(UnityEngine.Time.time-began).ToString("F2")+",caught="+crane.LastCycleCollected+",rise="+maxRise.ToString("F2")+",contactTicks="+contacts+",aim="+lastAim);System.IO.File.WriteAllLines(reportPath,report);running=false;nextAim=UnityEngine.Time.time+0.4f;}
else if(UnityEngine.Time.time-began>70){report.Add("FAIL 循环超时，状态="+crane.CurrentState);finish();}return;}
if(trial>=12){finish();return;}
if(UnityEngine.Time.time<nextAim)return;
if(aim==UnityEngine.Vector3.zero){
int gx=trial%5-2,gz=trial/5-2;var point=new UnityEngine.Vector3(gx*3f,0,gz*3f);CatchDoll.World.PlushDoll best=null;float score=-1000;
foreach(var d in room.ActiveDolls){if(d==null||d.isCollected)continue;var p=d.rb.worldCenterOfMass;float dist=(new UnityEngine.Vector2(p.x-point.x,p.z-point.z)).sqrMagnitude;if(dist>5)continue;float s=p.y-dist*0.12f;if(s>score){score=s;best=d;}}
if(best==null){trial++;return;}aim=best.rb.worldCenterOfMass;
var local=new System.Collections.Generic.List<CatchDoll.World.PlushDoll>();foreach(var d in room.ActiveDolls){if(d==null||d.isCollected)continue;var p=d.rb.worldCenterOfMass;if(new UnityEngine.Vector2(p.x-point.x,p.z-point.z).sqrMagnitude<12)local.Add(d);}
float pairScore=-1000;for(int i=0;i<local.Count;i++)for(int j=i+1;j<local.Count;j++){var p=local[i].rb.worldCenterOfMass;var q=local[j].rb.worldCenterOfMass;float gap=new UnityEngine.Vector2(p.x-q.x,p.z-q.z).sqrMagnitude;if(gap<1f||gap>4.4f||UnityEngine.Mathf.Abs(p.y-q.y)>.3f)continue;var middle=(p+q)*.5f;float ps=UnityEngine.Mathf.Min(p.y,q.y)-new UnityEngine.Vector2(middle.x-point.x,middle.z-point.z).sqrMagnitude*.12f;if(ps>pairScore){pairScore=ps;aim=middle;}}
}
var delta=aim-crane.ClawWorldPosition;delta.y=0;
if(delta.magnitude>0.12f){var cam=UnityEngine.Camera.main;var forward=cam.transform.forward;forward.y=0;forward.Normalize();var right=cam.transform.right;right.y=0;right.Normalize();var direction=delta.normalized*UnityEngine.Mathf.Min(1,delta.magnitude*0.8f);crane.SetExternalMoveInput(new UnityEngine.Vector2(UnityEngine.Vector3.Dot(direction,right),UnityEngine.Vector3.Dot(direction,forward)));return;}
crane.SetExternalMoveInput(UnityEngine.Vector2.zero);startY.Clear();foreach(var d in room.ActiveDolls)if(d!=null)startY[d]=d.rb.position.y;
if(crane.TryStartDrop()){lastAim=aim;began=UnityEngine.Time.time;maxRise=0;contacts=0;trial++;running=true;aim=UnityEngine.Vector3.zero;}
}catch(System.Exception e){report.Add("ERROR "+e);finish();}
};
UnityEditor.EditorApplication.update+=tick;
return "已启动12轮真实控制自动验收，4倍时间；只通过正常移动与下爪，不绑定娃娃。报告："+reportPath;
