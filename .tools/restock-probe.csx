// 隔离补货验收：小房间(6只)→生成→清空→补货6只；不改正式房间，结束恢复世界/生成键。
const string wk="BigCatchDoll_PhysicalWorld_v2"; const string gk="BigCatchDoll_PhysicalWorld_v3_generated";
bool hadW=UnityEngine.PlayerPrefs.HasKey(wk), hadG=UnityEngine.PlayerPrefs.HasKey(gk);
string oldW=UnityEngine.PlayerPrefs.GetString(wk,""), oldG=UnityEngine.PlayerPrefs.GetString(gk,"");
var go=new UnityEngine.GameObject("补货隔离验收"); go.SetActive(false);
CatchDoll.World.GiantDollRoom room=null;
try{
 room=go.AddComponent<CatchDoll.World.GiantDollRoom>(); room.enabled=false; room.targetDollCount=6;
 room.PrepareWorld(0,new string[0]);
 room.SpawnInitialSandpile();
 int init=room.ActiveDolls.Count; int gen0=room.TotalGenerated;
 UnityEngine.PlayerPrefs.DeleteKey(gk);
 foreach(var d in new System.Collections.Generic.List<CatchDoll.World.PlushDoll>(room.ActiveDolls)) UnityEngine.Object.DestroyImmediate(d.gameObject);
 room.ActiveDolls.Clear();
 room.RestockWave(6);
 int active=room.ActiveDolls.Count; int gen=room.TotalGenerated; string key=UnityEngine.PlayerPrefs.GetString(gk,"");
 var ids=new System.Collections.Generic.HashSet<int>(); foreach(var d in room.ActiveDolls) ids.Add(d.worldId);
 bool idRange=ids.Count==6; foreach(var id in ids) if(id<6||id>=12) idRange=false;
 return "隔离补货：初始="+init+"只/TotalGenerated="+gen0+"；清空后补货="+active+"只/TotalGenerated="+gen+"；生成键="+key+"；ID="+string.Join(",",ids)+"；ID范围[6..11]="+idRange+"；沉降="+room.IsSettling;
} finally {
 if(room!=null) UnityEngine.Object.DestroyImmediate(go);
 if(hadW)UnityEngine.PlayerPrefs.SetString(wk,oldW);else UnityEngine.PlayerPrefs.DeleteKey(wk);
 if(hadG)UnityEngine.PlayerPrefs.SetString(gk,oldG);else UnityEngine.PlayerPrefs.DeleteKey(gk);
 UnityEngine.PlayerPrefs.Save();
}
