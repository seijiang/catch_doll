using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CatchDoll.World;

namespace CatchDoll.Editor
{
    /// <summary>不修改玩家存档的物理红线回归；结果既写日志也返回给自动化调用。</summary>
    public static class PhysicsAcceptance
    {
        [MenuItem("CatchDoll/验证/物理红线")]
        public static void RunMenu() { Debug.Log(Run()); }

        public static string Run()
        {
            var checks = new List<string>();
            var go = new GameObject("PhysicsAcceptance_TemporaryRoom");
            // 禁用对象，避免编辑模式的生命周期或自动生成娃娃。
            go.SetActive(false);
            var room = go.AddComponent<GiantDollRoom>();
            int failures = 0;
            Check(typeof(PlushDoll).GetMethod("AttachToClaw") == null,
                "娃娃无吸附/跟随抓槽接口", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(new Vector3(0f, 0.1f, 0f)),
                "房内地板不计入出口", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(GiantDollRoom.ChuteCenter + Vector3.down * 100f),
                "出口有下边界，掉出世界不能计分", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(GiantDollRoom.ChuteCenter + Vector3.up * 8f),
                "出口上方悬空不计分", checks, ref failures);
            Check(room.IsInsideChuteCollectZone(GiantDollRoom.ChuteCenter + Vector3.up * 0.6f),
                "实际落入出口内部有效", checks, ref failures);
            Check(room.IsInsideChuteCollectZone(GiantDollRoom.ChuteCenter + new Vector3(GiantDollRoom.ChuteWidth * 0.5f - 0.06f, 0.6f, 0f)),
                "落在出口方形边框内侧也计入", checks, ref failures);
            Check(room.IsInsideChuteCollectZone(GiantDollRoom.ChuteCenter + new Vector3(GiantDollRoom.ChuteWidth * 0.5f - 0.12f, GiantDollRoom.ChuteRimHeight + 0.2f, 0f)),
                "停在出口边框/墙顶的娃娃也计入", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(GiantDollRoom.ChuteCenter + new Vector3(GiantDollRoom.ChuteWidth * 0.5f + 0.5f, 0.6f, 0f)),
                "收货口半宽外 0.5m（x=-12.85，铜框外沿外 0.25m）的地板不计分", checks, ref failures);
            // 收货口不穿模贴住左下角后的新语义（ChuteCenter=(-17.05,-13.05)；可见最外沿=铜框半宽 3.7+0.25=3.95：
            // 左沿 -21.0=左墙内表面、前沿 -17.0=前侧玻璃内表面，恰好贴住不嵌入；挡板最外 3.9 留 0.05m 间隙；右沿/后沿=铜框最外沿 -13.1/-9.1）：
            // 1) 不穿模/贴边无缝隙：铜框最外沿恰好等于墙/玻璃内表面（不嵌入、不外溢）；
            Check(Mathf.Abs((GiantDollRoom.ChuteCenter.x - (GiantDollRoom.ChuteWidth * 0.5f + GiantDollRoom.ChuteOuterPad)) - GiantDollRoom.RoomLeftInnerX) < 0.001f,
                "收货口铜框最外沿（x=-21.0）恰好贴住左墙内表面，不嵌入不外溢", checks, ref failures);
            Check(Mathf.Abs((GiantDollRoom.ChuteCenter.z - (GiantDollRoom.ChuteDepth * 0.5f + GiantDollRoom.ChuteOuterPad)) - GiantDollRoom.RoomFrontInnerZ) < 0.001f,
                "收货口铜框最外沿（z=-17.0）恰好贴住前侧玻璃内表面，不嵌入不外溢", checks, ref failures);
            // 2) 右沿/后沿 = 铜框最外沿（-13.1 / -9.1），外沿点计入、再往外 0.01m 即不计（收集区不越出外沿）；
            Check(Mathf.Abs(GiantDollRoom.ChuteRightX - (GiantDollRoom.ChuteCenter.x + GiantDollRoom.ChuteWidth * 0.5f + GiantDollRoom.ChuteOuterPad)) < 0.001f
                  && Mathf.Abs(GiantDollRoom.ChuteBackZ - (GiantDollRoom.ChuteCenter.z + GiantDollRoom.ChuteDepth * 0.5f + GiantDollRoom.ChuteOuterPad)) < 0.001f,
                "收货口右沿/后沿等于铜框最外沿（-13.1 / -9.1）", checks, ref failures);
            Check(room.IsInsideChuteFootprint(GiantDollRoom.ChuteRightX, GiantDollRoom.ChuteCenter.z)
                  && room.IsInsideChuteFootprint(GiantDollRoom.ChuteCenter.x, GiantDollRoom.ChuteBackZ)
                  && !room.IsInsideChuteFootprint(GiantDollRoom.ChuteRightX + 0.01f, GiantDollRoom.ChuteCenter.z)
                  && !room.IsInsideChuteFootprint(GiantDollRoom.ChuteCenter.x, GiantDollRoom.ChuteBackZ + 0.01f),
                "收货口外沿方形（footprint）在右/后沿处精确收边，不外溢", checks, ref failures);
            Check(room.IsInsideChuteCollectZone(new Vector3(GiantDollRoom.RoomLeftInnerX, 0.6f, GiantDollRoom.ChuteCenter.z)),
                "贴左墙端点（x=-21.0）计入", checks, ref failures);
            Check(room.IsInsideChuteCollectZone(new Vector3(GiantDollRoom.ChuteCenter.x, 0.6f, GiantDollRoom.RoomFrontInnerZ)),
                "贴前侧玻璃端点（z=-17.0）计入", checks, ref failures);
            Check(room.IsInsideChuteCollectZone(new Vector3(-20.2f, 0.6f, -16.2f)),
                "左下角落点计入", checks, ref failures);
            Check(room.IsInsideChuteCollectZone(new Vector3(GiantDollRoom.RoomLeftInnerX + 0.05f, 0.6f, GiantDollRoom.ChuteCenter.z)),
                "紧贴左墙内表面内侧（x=-20.95）计入", checks, ref failures);
            Check(room.IsInsideChuteCollectZone(new Vector3(GiantDollRoom.ChuteCenter.x, 0.6f, GiantDollRoom.RoomFrontInnerZ + 0.05f)),
                "紧贴前侧玻璃内侧（z=-16.95）计入", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(new Vector3(GiantDollRoom.RoomLeftInnerX - 0.5f, 0.6f, GiantDollRoom.ChuteCenter.z)),
                "左墙外（x=-21.5）不计分", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(new Vector3(GiantDollRoom.ChuteCenter.x, 0.6f, GiantDollRoom.RoomFrontInnerZ - 0.5f)),
                "前侧玻璃外（z=-17.5）不计分", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(new Vector3(GiantDollRoom.ChuteRightX + 0.8f, 0.6f, -16.0f)),
                "收货口右沿外（x=-12.3，靠前侧）不计分", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(new Vector3(GiantDollRoom.ChuteCenter.x, 0.6f, GiantDollRoom.ChuteBackZ + 0.8f)),
                "收货口后沿外（z=-8.3）不计分", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(new Vector3(-12.5f, 0.6f, GiantDollRoom.ChuteCenter.z)),
                "原方形右部（x=-12.5）不再有隐形条带，不计分", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(new Vector3(-20.0f, 0.6f, -9.0f)),
                "贴左墙位置但后沿外（z=-9.0，新后沿 -9.1）不计分", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(new Vector3(-13.0f, 0.6f, GiantDollRoom.ChuteCenter.z)),
                "右沿外 0.1m（x=-13.0，新右沿 -13.1）不计分", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(new Vector3(-20.0f, 8f, GiantDollRoom.ChuteCenter.z)),
                "左下角上方悬空（y=8）不计分", checks, ref failures);
            Check(!room.IsInsideChuteCollectZone(new Vector3(-20.0f, -100f, GiantDollRoom.ChuteCenter.z)),
                "左下角掉出世界（y=-100）不计分", checks, ref failures);
            Object.DestroyImmediate(go);
            return "物理红线：" + (checks.Count - failures) + "/" + checks.Count + "通过\n" + string.Join("\n", checks);
        }

        /// <summary>独立 PhysX 场景，真实关节夹持单只娃娃；不触碰主场景或正式存档。</summary>
        public static string RunMechanicalBench(float targetY = 3.05f, float dollPitch = 90f, float strength = 1f)
        {
            if (!Application.isPlaying) return "SKIP 请在Play模式运行独立物理台架";
            var originalGravity = Physics.gravity;
            Physics.gravity = new Vector3(0, -9.81f, 0);
            var scene = UnityEngine.SceneManagement.SceneManager.CreateScene("夹持隔离验收", new UnityEngine.SceneManagement.CreateSceneParameters(UnityEngine.SceneManagement.LocalPhysicsMode.Physics3D));
            var physics = scene.GetPhysicsScene();
            var root = new GameObject("夹持台架");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(root.transform, false); floor.transform.position = new Vector3(0,-0.25f,0); floor.transform.localScale = new Vector3(12,0.5f,12);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var rigRoot = new GameObject("机械装配"); rigRoot.transform.SetParent(root.transform, false);
            var rig = rigRoot.AddComponent<PhysicalClawRig>();
            rig.Build(new Vector3(0,4.5f,0),1f,material,material,material,material);
            var roomGo = new GameObject("被动娃娃"); roomGo.transform.SetParent(root.transform, false);
            var room = roomGo.AddComponent<GiantDollRoom>();
            var doll = room.SpawnDoll(new Vector3(0,0.75f,0),Quaternion.Euler(dollPitch,0,0),0.62f,0,0);
            var farDoll = room.SpawnDoll(new Vector3(3,0.75f,0),Quaternion.Euler(90,0,0),0.62f,1,0);
            const float dt = 1f / 60f;
            for(int i=0;i<90;i++) physics.Simulate(dt);
            float initialFarX = farDoll.rb.position.x;
            for(int i=0;i<90;i++) { rig.MoveAnchor(new Vector3(0,Mathf.Lerp(4.5f,targetY,(i+1f)/90f),0)); physics.Simulate(dt); }
            rig.SetClosed(true,strength);
            for(int i=0;i<150;i++) physics.Simulate(dt);
            string closedAngles = rig.AverageFingerAngle.ToString("F1");
            string atClose = "闭合娃位置="+doll.rb.position+",闭合爪头="+rig.hubBody.position;
            for(int i=0;i<150;i++) { rig.MoveAnchor(new Vector3(0,Mathf.Lerp(targetY,5.0f,(i+1f)/150f),0)); physics.Simulate(dt); }
            string atLift = "提起娃位置="+doll.rb.position+",提起爪头="+rig.hubBody.position;
            float liftY=doll.rb.position.y;
            bool passive = doll.rb.useGravity && doll.GetComponents<Joint>().Length==0;
            bool untouched = Mathf.Abs(farDoll.rb.position.x-initialFarX)<0.1f;
            rig.SetClosed(false,1f);
            for(int i=0;i<210;i++) physics.Simulate(dt);
            float releaseY=doll.rb.position.y;
            string result="夹持台架：升起高度="+liftY.ToString("F2")+",释放后高度="+releaseY.ToString("F2")+",闭合角="+closedAngles+",娃娃无额外约束="+passive+",远处娃娃不吸附="+untouched+",真实托起="+(liftY>1.6f)+",松开落下="+(releaseY<1.1f);
            Object.DestroyImmediate(root); Object.DestroyImmediate(material);
            if (Application.isPlaying) SceneManager.UnloadSceneAsync(scene); else EditorSceneManager.CloseScene(scene,true);
            Physics.gravity=originalGravity;
            return result + " | " + atClose + " | " + atLift;
        }

        public static string RunWorldAccounting()
        {
            const string key = "BigCatchDoll_PhysicalWorld_v2";
            const string genKey = GiantDollRoom.GeneratedCountSaveKey;
            bool existed = PlayerPrefs.HasKey(key); string original = PlayerPrefs.GetString(key, "");
            bool genExisted = PlayerPrefs.HasKey(genKey); string genOriginal = PlayerPrefs.GetString(genKey, "");
            var root = new GameObject("世界存量隔离验收"); root.SetActive(false);
            var second = new GameObject("点金重读隔离验收"); second.SetActive(false);
            var lines = new List<string>(); int failures = 0;
            try
            {
                var room = root.AddComponent<GiantDollRoom>(); room.targetDollCount = 100;
                var ids = (HashSet<int>)typeof(GiantDollRoom).GetField("_removedIds", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(room);
                PlayerPrefs.SetString(key,"7,99");
                room.PrepareWorld(1,new[]{GiantDollRoom.DollReceiptPrefix+7});
                Check(ids.SetEquals(new[]{7}),"未结算的额外移除记录在重启后恢复",lines,ref failures);
                room.PrepareWorld(0,new string[0]);
                Check(ids.Count==0,"确认新档不继承旧移除记录",lines,ref failures);
                PlayerPrefs.SetString(key,"6,7");room.PrepareWorld(4);
                Check(ids.Count==4 && ids.Contains(6) && ids.Contains(7),"旧档保留等量有限存量",lines,ref failures);
                var store = new CatchDoll.Data.GameStore("WorldAcceptance_NoSave",false);
                room.PrepareWorld(0,store.State.settledDollIds,store.State.worldBlessings);
                for(int i=0;i<3;i++)room.SpawnDoll(new Vector3(i*2,1+i*0.1f,0),Quaternion.identity,0.62f,i,0,i);
                store.State.money=100000;store.TryBuyConsumable("gold_bless");
                int applied=room.ApplyPendingBlessings(store);
                Check(applied==3 && store.State.worldBlessings.Count==3 && store.State.pendingBlessings==0,"点金效果与待执行凭据一次提交",lines,ref failures);
                var saved = store.State.worldBlessings[0];
                var reloaded = second.AddComponent<GiantDollRoom>();
                reloaded.PrepareWorld(0,store.State.settledDollIds,store.State.worldBlessings);
                var restored=reloaded.SpawnDoll(Vector3.one,Quaternion.identity,0.62f,0,0,saved.worldId);
                Check(restored.tier==saved.tier,"点金后的娃娃重读保持品质",lines,ref failures);
                var left=new GameObject("验收左门");left.transform.SetParent(root.transform,false);room.vaultDoorLeft=left.transform;
                var right=new GameObject("验收右门");right.transform.SetParent(root.transform,false);room.vaultDoorRight=right.transform;
                room.OpenVaultDoor();left.transform.localPosition=new Vector3(-8.8f,0,0);right.transform.localPosition=new Vector3(8.8f,0,0);
                room.SpawnInitialSandpile();
                bool open=(bool)typeof(GiantDollRoom).GetField("_vaultOpened",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(room);
                Check(!open && Mathf.Abs(left.transform.localPosition.x+3.1f)<0.01f && Mathf.Abs(right.transform.localPosition.x-3.1f)<0.01f,"重开复位金库门与开门状态",lines,ref failures);
                var restore=typeof(GiantDollRoom).GetMethod("RestoreVaultState");
                if(restore!=null)restore.Invoke(room,new object[]{true});
                Check(restore!=null && Mathf.Abs(left.transform.localPosition.x+8.8f)<0.01f,"通关存档可恢复已开启金库",lines,ref failures);
            }
            finally
            {
                Object.DestroyImmediate(root); Object.DestroyImmediate(second);
                if(existed)PlayerPrefs.SetString(key,original);else PlayerPrefs.DeleteKey(key);
                if(genExisted)PlayerPrefs.SetString(genKey,genOriginal);else PlayerPrefs.DeleteKey(genKey);
            }
            return "世界账本："+(7-failures)+"/7通过\n"+string.Join("\n",lines);
        }

        private static void Check(bool ok, string label, List<string> checks, ref int failures)
        {
            if (!ok) failures++;
            checks.Add((ok ? "PASS " : "FAIL ") + label);
        }
    }
}
