var b=CatchDoll.GameBootstrap.Instance;
if(b!=null&&b.Flow!=null)b.Flow.ForceStartClawForTests();else if(b!=null&&b.HUD!=null&&b.HUD.IsStartScreenVisible)b.HUD.BeginGame();
if(b==null)return "等待Bootstrap";
var c=b.craneController;var cam=b.cameraController;var room=b.dollRoom;
if(room==null||c==null||cam==null)return "缺少相机或天车";
if(room.IsSettling||c.CurrentState!=CatchDoll.World.CraneState.Idle)return "等待房间沉降完成";
string sk="BigCatchDoll_UnitySave_v1",wk="BigCatchDoll_PhysicalWorld_v2";
string sr=UnityEngine.PlayerPrefs.GetString(sk,""),wr=UnityEngine.PlayerPrefs.GetString(wk,"");
System.IO.File.WriteAllText(".tools/feel-save-backup.json",sr);System.IO.File.WriteAllText(".tools/feel-world-backup.txt",wr);
var camComponent=cam.GetComponent<UnityEngine.Camera>();
Vector3 basePos=cam.transform.position;Quaternion baseRot=cam.transform.rotation;float baseFov=cam.CurrentFov;
var sb=new System.Text.StringBuilder();
float phaseStart=UnityEngine.Time.realtimeSinceStartup;int phase=0;float maxOff=0;float minFov=999;float maxTrauma=0;float craneStartDist=0;Vector3 craneStart=Vector3.zero;
var moveField=typeof(CatchDoll.World.CraneController).GetField("_moveVelocity",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
UnityEditor.EditorApplication.CallbackFunction tick=null;
tick=()=>{
 if(!UnityEngine.Application.isPlaying){UnityEditor.EditorApplication.update-=tick;return;}
 float now=UnityEngine.Time.realtimeSinceStartup;
 if(phase==0){cam.AddCameraImpulse(0.40f,-2.2f);phase=1;phaseStart=now;return;}
 if(phase==1){
  maxOff=UnityEngine.Mathf.Max(maxOff,UnityEngine.Vector3.Distance(cam.transform.position,basePos));minFov=UnityEngine.Mathf.Min(minFov,camComponent.fieldOfView);maxTrauma=UnityEngine.Mathf.Max(maxTrauma,cam.Trauma);
  if(now-phaseStart>0.18f){sb.AppendLine("镜头冲量: trauma="+maxTrauma.ToString("F3")+", 最大位移="+maxOff.ToString("F3")+", FOV变化="+(minFov-baseFov).ToString("F2"));c.SetExternalMoveInput(UnityEngine.Vector2.right);craneStart=c.ClawWorldPosition;phase=2;phaseStart=now;}
  return;
 }
 if(phase==2){
  if(now-phaseStart>0.50f){
   UnityEngine.Vector2 mv=(UnityEngine.Vector2)moveField.GetValue(c);float moved=UnityEngine.Vector3.Distance(c.ClawWorldPosition,craneStart);
   sb.AppendLine("水平输入0.50s: 位移="+moved.ToString("F2")+", 速度="+mv.magnitude.ToString("F2")+" (上限6.2×升级速度)");
   c.SetExternalMoveInput(UnityEngine.Vector2.zero);phase=3;phaseStart=now;
  }
  return;
 }
 if(phase==3 && now-phaseStart>0.45f){
  UnityEngine.Vector2 mv=(UnityEngine.Vector2)moveField.GetValue(c);
  sb.AppendLine("松开输入0.45s: 速度="+mv.magnitude.ToString("F3"));
  sb.AppendLine("镜头回位: 位置差="+UnityEngine.Vector3.Distance(cam.transform.position,basePos).ToString("F3")+", 角度差="+UnityEngine.Quaternion.Angle(cam.transform.rotation,baseRot).ToString("F3")+", FOV差="+UnityEngine.Mathf.Abs(camComponent.fieldOfView-baseFov).ToString("F3")+", trauma="+cam.Trauma.ToString("F4"));
  sb.AppendLine("姿态与回位判定="+((UnityEngine.Vector3.Distance(cam.transform.position,basePos)<0.02f && UnityEngine.Quaternion.Angle(cam.transform.rotation,baseRot)<0.5f && UnityEngine.Mathf.Abs(camComponent.fieldOfView-baseFov)<0.03f)?"PASS":"FAIL"));
  c.SetExternalMoveInput(UnityEngine.Vector2.zero);
  if(sr.Length>0)UnityEngine.PlayerPrefs.SetString(sk,sr);else UnityEngine.PlayerPrefs.DeleteKey(sk);
  if(wr.Length>0)UnityEngine.PlayerPrefs.SetString(wk,wr);else UnityEngine.PlayerPrefs.DeleteKey(wk);
  UnityEngine.PlayerPrefs.Save();if(b!=null)b.Store.Load();
  System.IO.File.WriteAllText("docs/reports/feel-probe.txt",sb.ToString()+"DONE 已恢复正式存档；镜头/移动手感测试结束。\n");
  UnityEngine.Time.timeScale=1f;UnityEditor.EditorApplication.update-=tick;
 }
};
UnityEditor.EditorApplication.update+=tick;
return "已开始镜头与移动手感探针，报告写入 docs/reports/feel-probe.txt";
