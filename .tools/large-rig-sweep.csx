var rows=new System.Collections.Generic.List<string>();
foreach(float h in new float[]{5.25f,5.6f,6f})
foreach(float angle in new float[]{-8f,-11f})
foreach(float padWidth in new float[]{.45f,.7f,1f})
{
var scene=UnityEngine.SceneManagement.SceneManager.CreateScene("大爪台架_"+System.Guid.NewGuid(),new UnityEngine.SceneManagement.CreateSceneParameters(UnityEngine.SceneManagement.LocalPhysicsMode.Physics3D));
var ps=UnityEngine.PhysicsSceneExtensions.GetPhysicsScene(scene);
var root=new UnityEngine.GameObject("试验");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
var mat=new UnityEngine.Material(UnityEngine.Shader.Find("Universal Render Pipeline/Lit"));
try{
var floor=UnityEngine.GameObject.CreatePrimitive(UnityEngine.PrimitiveType.Cube);floor.transform.SetParent(root.transform,false);floor.transform.position=new UnityEngine.Vector3(0,-0.25f,0);floor.transform.localScale=new UnityEngine.Vector3(18,.5f,18);
var rigGo=new UnityEngine.GameObject("爪");rigGo.transform.SetParent(root.transform,false);var rig=rigGo.AddComponent<CatchDoll.World.PhysicalClawRig>();rig.Build(new UnityEngine.Vector3(0,8,0.2f),1.84f,mat,mat,mat,mat);
foreach(var finger in rig.fingers){var pad=UnityEngine.GameObject.CreatePrimitive(UnityEngine.PrimitiveType.Cube);pad.name="可见防滑承托垫";pad.layer=8;pad.transform.SetParent(finger.transform,false);pad.transform.localPosition=new UnityEngine.Vector3(.16f,-2.38f,0)*rig.RigScale;pad.transform.localRotation=UnityEngine.Quaternion.Euler(0,0,20);pad.transform.localScale=new UnityEngine.Vector3(.65f,.14f,padWidth)*rig.RigScale;pad.GetComponent<UnityEngine.Collider>().sharedMaterial=finger.GetComponentInChildren<UnityEngine.Collider>().sharedMaterial;}
var roomGo=new UnityEngine.GameObject("娃");roomGo.transform.SetParent(root.transform,false);var room=roomGo.AddComponent<CatchDoll.World.GiantDollRoom>();
int id=0;for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)room.SpawnDoll(new UnityEngine.Vector3(x*1.55f,.75f,z*2.12f),UnityEngine.Quaternion.Euler(90,0,0),.62f,id++%8,0);
for(int i=0;i<120;i++)ps.Simulate(1f/60);
for(int i=0;i<150;i++){rig.MoveAnchor(new UnityEngine.Vector3(0,UnityEngine.Mathf.SmoothStep(8,h,(i+1f)/150),.2f));ps.Simulate(1f/60);}
rig.SetClosed(true,2.44f);foreach(var hinge in rig.fingers){var s=hinge.spring;s.targetPosition=angle;hinge.spring=s;}
for(int i=0;i<150;i++)ps.Simulate(1f/60);float closedAngle=rig.AverageFingerAngle;
for(int i=0;i<180;i++){rig.MoveAnchor(new UnityEngine.Vector3(0,UnityEngine.Mathf.SmoothStep(h,8,(i+1f)/180),.2f));ps.Simulate(1f/60);}
int lifted=0;foreach(var d in room.ActiveDolls)if(d.rb.position.y>3)lifted++;
for(int i=0;i<240;i++){rig.MoveAnchor(new UnityEngine.Vector3(UnityEngine.Mathf.SmoothStep(0,5,(i+1f)/240),8,.2f));ps.Simulate(1f/60);}
int carried=0;foreach(var d in room.ActiveDolls)if(d.rb.position.y>3&&d.rb.position.x>3)carried++;
rig.SetClosed(false,2.44f);for(int i=0;i<180;i++)ps.Simulate(1f/60);
int released=0;foreach(var d in room.ActiveDolls)if(d.rb.position.x>3&&d.rb.position.y<1.3f)released++;
rows.Add("h="+h+",target="+angle+",padWidth="+padWidth+",closedAngle="+closedAngle.ToString("F1")+",lifted="+lifted+",carried="+carried+",released="+released);
}finally{UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(mat);UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);}
}
string text=string.Join("\n",rows);System.IO.File.WriteAllText(System.IO.Path.GetFullPath(UnityEngine.Application.dataPath+"/../docs/reports/large-rig-sweep.txt"),text);return text;
