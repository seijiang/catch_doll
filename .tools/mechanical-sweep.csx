var rows = new System.Collections.Generic.List<string>();
foreach(float h in new float[]{3.05f,3.2f,3.35f})
foreach(float angle in new float[]{-8f,-2f,0f})
{
    var scene=UnityEngine.SceneManagement.SceneManager.CreateScene("台架_"+System.Guid.NewGuid(),new UnityEngine.SceneManagement.CreateSceneParameters(UnityEngine.SceneManagement.LocalPhysicsMode.Physics3D));
    var ps=UnityEngine.PhysicsSceneExtensions.GetPhysicsScene(scene);
    var root=new UnityEngine.GameObject("试验");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
    var floor=UnityEngine.GameObject.CreatePrimitive(UnityEngine.PrimitiveType.Cube);floor.transform.SetParent(root.transform,false);floor.transform.position=new UnityEngine.Vector3(0,-0.25f,0);floor.transform.localScale=new UnityEngine.Vector3(12,0.5f,12);
    var mat=new UnityEngine.Material(UnityEngine.Shader.Find("Universal Render Pipeline/Lit"));
    var rigGo=new UnityEngine.GameObject("爪");rigGo.transform.SetParent(root.transform,false);var rig=rigGo.AddComponent<CatchDoll.World.PhysicalClawRig>();
    rig.Build(new UnityEngine.Vector3(0,4.5f,0.2f),1,mat,mat,mat,mat);
    var roomGo=new UnityEngine.GameObject("娃");roomGo.transform.SetParent(root.transform,false);var room=roomGo.AddComponent<CatchDoll.World.GiantDollRoom>();
    var doll=room.SpawnDoll(new UnityEngine.Vector3(0,0.75f,0),UnityEngine.Quaternion.Euler(90,0,0),0.62f,0,0);
    for(int i=0;i<90;i++)ps.Simulate(1f/60);
    for(int i=0;i<90;i++){rig.MoveAnchor(new UnityEngine.Vector3(0,UnityEngine.Mathf.Lerp(4.5f,h,(i+1f)/90),0.2f));ps.Simulate(1f/60);}
    rig.SetClosed(true,1);
    foreach(var hinge in rig.fingers){var s=hinge.spring;s.targetPosition=angle;hinge.spring=s;}
    for(int i=0;i<120;i++)ps.Simulate(1f/60);
    var closed=doll.rb.position;
    for(int i=0;i<150;i++){rig.MoveAnchor(new UnityEngine.Vector3(0,UnityEngine.Mathf.Lerp(h,5,(i+1f)/150),0.2f));ps.Simulate(1f/60);}
    float y=doll.rb.position.y;
    for(int i=0;i<180;i++){rig.MoveAnchor(new UnityEngine.Vector3(UnityEngine.Mathf.SmoothStep(0,3,(i+1f)/180),5,0.2f));ps.Simulate(1f/60);}
    var carried=doll.rb.position;
    rig.SetClosed(false,1);for(int i=0;i<180;i++)ps.Simulate(1f/60);
    rows.Add("h="+h+",angle="+angle+",lift="+y.ToString("F2")+",closed="+closed+",carried="+carried+",release="+doll.rb.position+",jAngle="+rig.AverageFingerAngle.ToString("F1"));
    UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(mat);UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
}
return string.Join("\n",rows);
