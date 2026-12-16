// 只读验收：出口上方不能下夹；离开出口后正常下爪。不改正式存档。
var b=CatchDoll.GameBootstrap.Instance;
if(b==null)return "等待Bootstrap";
if(b.Flow!=null)b.Flow.ForceStartClawForTests();
var crane=b.craneController;var room=b.dollRoom;
string reportPath=System.IO.Path.GetFullPath("docs/reports/chute-block-check.txt");
string saveKey="BigCatchDoll_UnitySave_v1",worldKey="BigCatchDoll_PhysicalWorld_v2",genKey="BigCatchDoll_PhysicalWorld_v3_generated";
string saveRaw=UnityEngine.PlayerPrefs.GetString(saveKey,""),worldRaw=UnityEngine.PlayerPrefs.GetString(worldKey,""),genRaw=UnityEngine.PlayerPrefs.GetString(genKey,"");
bool genExisted=UnityEngine.PlayerPrefs.HasKey(genKey);
var lines=new System.Collections.Generic.List<string>();
lines.Add("出口禁夹检查（真实移动天车到出口上方；不改正式存档）");
UnityEngine.Time.timeScale=1.5f;
var chute=CatchDoll.World.GiantDollRoom.ChuteCenter;
int phase=0;bool triedOver=false;float phaseAt=0;int stateAtBlock=-1;bool blockResult=true;bool awayTried=false;bool awayStarted=false;float awayAt=0;
System.Func<UnityEngine.Vector3,UnityEngine.Vector2> MoveToward = target => {
 var cam=UnityEngine.Camera.main;var p=crane.ClawWorldPosition;var d=target-p;d.y=0;
 if(cam==null||d.magnitude<0.05f)return UnityEngine.Vector2.zero;
 var forward=cam.transform.forward;forward.y=0;forward.Normalize();var right=cam.transform.right;right.y=0;right.Normalize();
 var dir=d.normalized*UnityEngine.Mathf.Min(1f,d.magnitude*0.9f);
 return new UnityEngine.Vector2(UnityEngine.Vector3.Dot(dir,right),UnityEngine.Vector3.Dot(dir,forward));
};
UnityEditor.EditorApplication.CallbackFunction tick=null;
UnityEditor.EditorApplication.CallbackFunction finish=()=>{
 UnityEditor.EditorApplication.update-=tick;UnityEngine.Time.timeScale=1f;crane.SetExternalMoveInput(UnityEngine.Vector2.zero);
 if(saveRaw.Length>0)UnityEngine.PlayerPrefs.SetString(saveKey,saveRaw);else UnityEngine.PlayerPrefs.DeleteKey(saveKey);
 if(worldRaw.Length>0)UnityEngine.PlayerPrefs.SetString(worldKey,worldRaw);else UnityEngine.PlayerPrefs.DeleteKey(worldKey);
 if(genExisted)UnityEngine.PlayerPrefs.SetString(genKey,genRaw);else UnityEngine.PlayerPrefs.DeleteKey(genKey);
 UnityEngine.PlayerPrefs.Save();if(b!=null&&b.Store!=null)b.Store.Load();
 lines.Add("DONE 已恢复正式存档。");System.IO.File.WriteAllLines(reportPath,lines);
};
tick=()=>{
 try{
  if(!UnityEngine.Application.isPlaying||b==null){finish();return;}
  if(room.IsSettling||crane.CurrentState!=CatchDoll.World.CraneState.Idle)return;
  var p=crane.ClawWorldPosition;
  if(phase==0){
   var target=new UnityEngine.Vector3(chute.x,0,chute.z);
   if(!crane.IsOverChute){crane.SetExternalMoveInput(MoveToward(target));if(UnityEngine.Time.time-phaseAt>20f){lines.Add("FAIL 移动到出口超时");finish();}return;}
   crane.SetExternalMoveInput(UnityEngine.Vector2.zero);
   bool accepted=crane.TryStartDrop();
   stateAtBlock=(int)crane.CurrentState;blockResult=accepted;
   lines.Add("到出口上方：IsOverChute="+crane.IsOverChute+", TryStartDrop="+accepted+", state="+crane.CurrentState+", pos=("+p.x.ToString("F2")+","+p.z.ToString("F2")+")");
   phase=1;phaseAt=UnityEngine.Time.time;return;
  }
  if(phase==1){
   if(UnityEngine.Time.time-phaseAt<0.4f)return;
   if(crane.CurrentState!=CatchDoll.World.CraneState.Idle){lines.Add("FAIL 禁夹后状态不是Idle: "+crane.CurrentState);finish();return;}
   lines.Add("PASS 出口上方禁夹（拒绝下爪且保持Idle）");
   phase=2;phaseAt=UnityEngine.Time.time;return;
  }
  if(phase==2){
   var away=new UnityEngine.Vector3(chute.x+6.5f,0,chute.z+6.5f);
   if(crane.IsOverChute){crane.SetExternalMoveInput(MoveToward(away));if(UnityEngine.Time.time-phaseAt>20f){lines.Add("FAIL 移出出口超时");finish();}return;}
   crane.SetExternalMoveInput(UnityEngine.Vector2.zero);
   if(UnityEngine.Vector2.Distance(new UnityEngine.Vector2(away.x,away.z),new UnityEngine.Vector2(p.x,p.z))>1.2f)return;
   awayTried=true;awayStarted=crane.TryStartDrop();
   lines.Add("移到出口外：IsOverChute="+crane.IsOverChute+", TryStartDrop="+awayStarted+", state="+crane.CurrentState+", pos=("+p.x.ToString("F2")+","+p.z.ToString("F2")+")");
   phase=3;phaseAt=UnityEngine.Time.time;return;
  }
  if(phase==3){
   if(awayStarted&&crane.CurrentState==CatchDoll.World.CraneState.Descending&&UnityEngine.Time.time-phaseAt>0.2f){crane.TryStartDrop();}
   if(UnityEngine.Time.time-phaseAt>1.2f&&crane.CurrentState==CatchDoll.World.CraneState.Idle){
    bool ok=blockResult==false&&stateAtBlock==(int)CatchDoll.World.CraneState.Idle&&awayStarted;
    lines.Add((ok?"PASS":"FAIL")+" 出口禁夹不影响出口外正常下爪；state="+crane.CurrentState);
    finish();return;
   }
   if(UnityEngine.Time.time-phaseAt>15f){lines.Add("FAIL 收尾超时 state="+crane.CurrentState);finish();}
  }
 }catch(System.Exception e){lines.Add("ERROR "+e);finish();}
};
UnityEditor.EditorApplication.update+=tick;
return "已启动出口禁夹检查，报告："+reportPath;
