var b=CatchDoll.GameBootstrap.Instance;
if(b!=null&&b.Flow!=null)b.Flow.ForceStartClawForTests();else if(b!=null&&b.HUD!=null&&b.HUD.IsStartScreenVisible)b.HUD.BeginGame();var c=b.craneController;
if(b.dollRoom.IsSettling||c.CurrentState!=CatchDoll.World.CraneState.Idle)return "等待房间就绪。";
string sk="BigCatchDoll_UnitySave_v1",wk="BigCatchDoll_PhysicalWorld_v2";
string sr=UnityEngine.PlayerPrefs.GetString(sk,""),wr=UnityEngine.PlayerPrefs.GetString(wk,"");
System.IO.File.WriteAllText(".tools/final-normal-save-backup.json",sr);System.IO.File.WriteAllText(".tools/final-normal-world-backup.txt",wr);
int before=c.CompletedCycles;float began=UnityEngine.Time.time;
UnityEditor.EditorApplication.CallbackFunction tick=null;
tick=()=>{if(!UnityEngine.Application.isPlaying||c==null||c.CompletedCycles>before||UnityEngine.Time.time-began>90){
string text="最终普通Play：timeScale="+UnityEngine.Time.timeScale+",模式="+UnityEngine.Physics.simulationMode+",自动步进="+(c!=null&&c.enabled)+",周期完成="+(c!=null&&c.CompletedCycles>before)+",秒="+(UnityEngine.Time.time-began).ToString("F2")+",入仓="+(c!=null?c.LastCycleCollected:-1)+",平滑帧间隔="+UnityEngine.Time.smoothDeltaTime.ToString("F4");
if(sr.Length>0)UnityEngine.PlayerPrefs.SetString(sk,sr);else UnityEngine.PlayerPrefs.DeleteKey(sk);if(wr.Length>0)UnityEngine.PlayerPrefs.SetString(wk,wr);else UnityEngine.PlayerPrefs.DeleteKey(wk);UnityEngine.PlayerPrefs.Save();if(b!=null)b.Store.Load();
System.IO.File.WriteAllText("docs/reports/final-normal-cycle.txt",text+"\nDONE 已恢复正式存档；重进Play恢复原存量。");UnityEditor.EditorApplication.update-=tick;
}};
if(!c.TryStartDrop())return "下爪请求未通过，未开始测试。";
UnityEditor.EditorApplication.update+=tick;
return "已在正常1倍Play发出一次下爪；没有手动PhysX步进，完成后自动恢复存档。";
