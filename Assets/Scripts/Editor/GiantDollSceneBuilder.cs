using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;
using CatchDoll.World;

namespace CatchDoll.Editor
{
    /// <summary>收藏展厅式娃娃屋场景；机械爪由运行时受力装配生成，场景中不保留旧假爪。</summary>
    public static class GiantDollSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string MatDir = "Assets/Materials/Generated";

        [MenuItem("CatchDoll/重建真实抓取主场景")]
        public static void BuildMainScene()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Settings");
            Directory.CreateDirectory("Assets/Resources");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var floor = Material("Rebuild_Floor", "#263644", 0.08f, 0.34f);
            var wall = Material("Rebuild_Wall", "#142836", 0.05f, 0.25f);
            var panel = Material("Rebuild_Panel", "#1E3949", 0.15f, 0.42f);
            var ivory = Material("Rebuild_Ivory", "#D8DBD3", 0.1f, 0.45f);
            var gold = Material("Rebuild_Champagne", "#B99B67", 0.72f, 0.56f);
            var metal = Material("Rebuild_SatinSteel", "#B5C2C6", 0.78f, 0.6f);
            var rubber = Material("Rebuild_Rubber", "#213F47", 0.05f, 0.24f);
            var warmStrip = Material("Rebuild_WarmStrip", "#EAD7AC", 0f, 0.5f, 1.6f);
            var blueStrip = Material("Rebuild_BlueStrip", "#7CBBBD", 0f, 0.4f, 1.0f);
            EnsureShaderMaterial("CatchDoll/PlushFabric", "Assets/Resources/PlushFabric.mat");
            EnsureShaderMaterial("CatchDoll/UIHoloFoil", "Assets/Resources/CardFoil.mat");

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#A0B6C6");
            RenderSettings.ambientEquatorColor = Hex("#687F8A");
            RenderSettings.ambientGroundColor = Hex("#444A51");
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
            QualitySettings.shadowDistance = 48f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var urp = UniversalRenderPipeline.asset;
            if (urp != null)
            {
                urp.supportsHDR = true;
                urp.shadowDistance = 48f;
                urp.msaaSampleCount = 2;
                EditorUtility.SetDirty(urp);
            }
            var sun = new GameObject("柔光天窗").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.35f; sun.color = Hex("#FFF6E9");
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.55f; sun.shadowBias = 0.04f;
            sun.transform.rotation = Quaternion.Euler(53f, -25f, 0f);
            var fill = new GameObject("冷色轮廓补光").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.32f; fill.color = Hex("#BDDFE4");
            fill.transform.rotation = Quaternion.Euler(28f, 150f, 0f);
            BuildPostProcessing();

            var root = new GameObject("巨型收藏娃娃屋").transform;
            var room = root.gameObject.AddComponent<GiantDollRoom>();
            room.targetDollCount = 1800; room.dollBaseRadius = 0.62f;
            Box(root, "承重地板", new Vector3(0,-0.5f,0), new Vector3(44,1,36), floor, true);
            Box(root, "展厅后墙", new Vector3(0,11,17.5f), new Vector3(44,22,1), wall, true);
            Box(root, "左侧围墙", new Vector3(-21.5f,6,0), new Vector3(1,12,36), wall, true);
            Box(root, "右侧围墙", new Vector3(21.5f,6,0), new Vector3(1,12,36), wall, true);
            // 前侧是观察窗：保留物理边界，不用整块透明盒子覆盖画面。
            var front = Box(root, "前侧玻璃物理边界", new Vector3(0,10,-17.5f), new Vector3(44,20,1), panel, true);
            front.GetComponent<Renderer>().enabled = false;
            Box(root, "前侧观察窗基座", new Vector3(0,0.4f,-17.15f), new Vector3(43,0.8f,0.32f), panel, false);
            Box(root, "前侧细铜边", new Vector3(0,0.84f,-17.15f), new Vector3(43,0.07f,0.35f), gold, false);

            for (int x = -18; x <= 18; x += 6)
            {
                Box(root, "地板嵌缝_X"+x, new Vector3(x,0.005f,0), new Vector3(0.025f,0.012f,34), panel, false);
                Box(root, "后墙竖向饰条"+x, new Vector3(x,11,16.9f), new Vector3(0.10f,21,0.12f), panel, false);
            }
            for (int z = -12; z <= 12; z += 6)
                Box(root, "地板嵌缝_Z"+z, new Vector3(0,0.005f,z), new Vector3(42,0.012f,0.025f), panel, false);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(root, "侧面上沿光带"+sign, new Vector3(sign*20.9f,11.6f,0), new Vector3(0.07f,0.12f,33.5f), warmStrip, false);
                for (int z = -16; z <= 16; z += 32)
                {
                    Box(root, "结构柱"+sign+z, new Vector3(sign*20.6f,9.8f,z), new Vector3(0.65f,19.6f,0.65f), panel, false);
                    Box(root, "柱脚镶边"+sign+z, new Vector3(sign*20.6f,1.2f,z-0.35f), new Vector3(0.7f,0.06f,0.05f), gold, false);
                }
                Box(root, "龙门侧轨"+sign, new Vector3(sign*20.3f,19.6f,0), new Vector3(0.6f,0.55f,34), metal, false);
            }
            Box(root, "后墙高位线灯", new Vector3(0,20.7f,16.85f), new Vector3(41,0.08f,0.08f), warmStrip, false);
            BuildVault(root, room, panel, gold, warmStrip);
            BuildChute(root, panel, gold, blueStrip);
            WorldText(root, "展厅字标", "THE PLUSH RESERVE", new Vector3(0,18.3f,16.7f), 1.25f, Hex("#DCD2B9"), new Vector2(38,2));
            WorldText(root, "收藏副标", "COLLECT THE EXTRAORDINARY  /  100,000,000", new Vector3(0,16.7f,16.7f), 0.36f, Hex("#A3B6BB"), new Vector2(36,1));

            var craneGo = new GameObject("龙门天车");
            var crane = craneGo.AddComponent<CraneController>();
            crane.room = room; crane.metalMaterial = metal; crane.darkMaterial = panel; crane.accentMaterial = gold; crane.tipMaterial = rubber;
            var bridge = new GameObject("移动横梁").transform; bridge.SetParent(craneGo.transform, false); crane.bridgeTransform = bridge;
            Box(bridge, "横梁主结构", Vector3.zero, new Vector3(40.5f,0.48f,0.85f), panel, false);
            Box(bridge, "横梁饰带", new Vector3(0,0.27f,0), new Vector3(40.4f,0.06f,0.88f), metal, false);
            var trolley = new GameObject("轨道电动小车").transform; trolley.SetParent(craneGo.transform, false); crane.trolleyTransform = trolley;
            Box(trolley, "小车机身", Vector3.zero, new Vector3(2.2f,0.65f,1.5f), ivory, false);
            Box(trolley, "小车散热格栅", new Vector3(0,-0.1f,-0.76f), new Vector3(1.5f,0.28f,0.04f), panel, false);
            WorldText(trolley, "小车编号", "PR / 01", new Vector3(0,0.1f,-0.79f), 0.18f, Hex("#223C48"), new Vector2(1.5f,0.4f));
            var cable = Primitive(craneGo.transform, "卷扬钢索", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.06f,1,0.06f), metal, false);
            crane.cableTransform = cable.transform;

            var cameraGo = new GameObject("Main Camera"); cameraGo.tag = "MainCamera";
            var cam = cameraGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("#102431");
            cam.fieldOfView = 46f; cam.nearClipPlane = 0.15f; cam.farClipPlane = 160f; cam.allowHDR = true;
            cameraGo.AddComponent<AudioListener>();
            var data = cameraGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var orbit = cameraGo.AddComponent<OrbitCameraController>(); orbit.crane = crane;
            cameraGo.transform.position = new Vector3(10,27,-35); cameraGo.transform.LookAt(new Vector3(1,5,0));
            var bootstrap = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            bootstrap.dollRoom = room; bootstrap.craneController = crane; bootstrap.cameraController = orbit;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.companyName = "Plush Reserve"; PlayerSettings.productName = "亿万娃娃屋";
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true; PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            AssetDatabase.SaveAssets();
            Debug.Log("场景已重建，尚需物理与画面验收：" + ScenePath);
        }

        private static void BuildVault(Transform parent, GiantDollRoom room, Material panel, Material gold, Material light)
        {
            var root = new GameObject("目标金库").transform; root.SetParent(parent, false); root.localPosition = new Vector3(0,0,16.6f);
            Box(root,"金库顶框",new Vector3(0,13,0),new Vector3(14.6f,0.7f,0.5f),gold,false);
            Box(root,"金库左框",new Vector3(-6.65f,6.5f,0),new Vector3(0.7f,13,0.5f),gold,false);
            Box(root,"金库右框",new Vector3(6.65f,6.5f,0),new Vector3(0.7f,13,0.5f),gold,false);
            room.vaultDoorLeft = Box(root,"左侧门扇",new Vector3(-3.1f,6.2f,-0.08f),new Vector3(6.1f,12.2f,0.35f),panel,false).transform;
            room.vaultDoorRight = Box(root,"右侧门扇",new Vector3(3.1f,6.2f,-0.08f),new Vector3(6.1f,12.2f,0.35f),panel,false).transform;
            Box(root,"门缝铜线",new Vector3(0,6.2f,-0.3f),new Vector3(0.05f,12,0.06f),gold,false);
            WorldText(root,"目标金额","100,000,000",new Vector3(0,10.8f,-0.33f),0.76f,Hex("#D8C292"),new Vector2(12,1.4f));
            WorldText(root,"目标说明","YOUR COLLECTION. YOUR FREEDOM.",new Vector3(0,9.65f,-0.33f),0.22f,Hex("#9DB2BA"),new Vector2(12,0.6f));
            var disc = Primitive(root,"金库锁轮",PrimitiveType.Cylinder,new Vector3(0,7.6f,-0.45f),new Vector3(2.1f,0.08f,2.1f),gold,false);
            disc.transform.localRotation = Quaternion.Euler(90,0,0);
            var glow = new GameObject("金库暖光").AddComponent<Light>(); glow.transform.SetParent(root,false); glow.transform.localPosition=new Vector3(0,10,-1.5f);
            glow.type=LightType.Point; glow.range=18; glow.intensity=1.5f; glow.color=Hex("#ECD5A8"); room.vaultGlowLight=glow;
        }

        private static void BuildChute(Transform parent, Material panel, Material gold, Material glow)
        {
            var root=new GameObject("实际收货口").transform; root.SetParent(parent,false); root.position=GiantDollRoom.ChuteCenter;
            float w=GiantDollRoom.ChuteWidth,d=GiantDollRoom.ChuteDepth,h=GiantDollRoom.ChuteRimHeight;
            Box(root,"收货底板",new Vector3(0,0.06f,0),new Vector3(w-0.4f,0.12f,d-0.4f),panel,false);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Box(root,"挡板Z"+sign,new Vector3(0,h/2,sign*d/2),new Vector3(w+0.4f,h,0.4f),panel,true);
                Box(root,"挡板X"+sign,new Vector3(sign*w/2,h/2,0),new Vector3(0.4f,h,d+0.4f),panel,true);
                Box(root,"铜框Z"+sign,new Vector3(0,h+0.05f,sign*d/2),new Vector3(w+0.5f,0.1f,0.5f),gold,false);
                Box(root,"铜框X"+sign,new Vector3(sign*w/2,h+0.05f,0),new Vector3(0.5f,0.1f,d+0.5f),gold,false);
                Box(root,"内沿光带"+sign,new Vector3(0,h-0.15f,sign*(d/2-0.22f)),new Vector3(w-0.4f,0.04f,0.04f),glow,false);
            }
            WorldText(root,"出口标识","CLAIM",new Vector3(0,h*0.6f,-d/2-0.22f),0.55f,Hex("#D7C298"),new Vector2(6,1));
        }

        private static void BuildPostProcessing()
        {
            string path="Assets/Settings/CatchDollPostProfile.asset";
            var p=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if(p==null){p=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(p,path);}
            foreach(var old in p.components.ToArray()) { p.components.Remove(old); Object.DestroyImmediate(old,true); }
            var bloom=p.Add<Bloom>(true);bloom.threshold.value=1.2f;bloom.intensity.value=0.16f;bloom.scatter.value=0.55f;
            var tone=p.Add<Tonemapping>(true);tone.mode.value=TonemappingMode.Neutral;
            var color=p.Add<ColorAdjustments>(true);color.postExposure.value=0.12f;color.contrast.value=5;color.saturation.value=-2;
            var vig=p.Add<Vignette>(true);vig.intensity.value=0.12f;vig.smoothness.value=0.45f;
            foreach(var component in p.components) if(!AssetDatabase.Contains(component)) AssetDatabase.AddObjectToAsset(component,p);
            EditorUtility.SetDirty(p);
            var volume=new GameObject("展厅后处理").AddComponent<Volume>();volume.isGlobal=true;volume.sharedProfile=p;
        }
        private static void WorldText(Transform parent,string name,string text,Vector3 pos,float fontSize,Color color,Vector2 size)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=pos;
            var tmp=go.AddComponent<TextMeshPro>();tmp.text=text;tmp.fontSize=fontSize*10f;tmp.color=color;tmp.alignment=TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta=size;tmp.enableWordWrapping=false;tmp.font=TMP_Settings.defaultFontAsset;
        }
        private static GameObject Box(Transform parent,string name,Vector3 p,Vector3 s,Material m,bool collider) {return Primitive(parent,name,PrimitiveType.Cube,p,s,m,collider);}
        private static GameObject Primitive(Transform parent,string name,PrimitiveType type,Vector3 p,Vector3 s,Material m,bool collider)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=s;go.GetComponent<Renderer>().sharedMaterial=m;
            if(!collider)Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
        private static Material Material(string name,string hex,float metallic,float smooth,float emission=0)
        {
            string path=MatDir+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",Hex(hex));mat.SetFloat("_Metallic",metallic);mat.SetFloat("_Smoothness",smooth);mat.enableInstancing=true;
            if(emission>0){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",Hex(hex)*emission);}else{mat.DisableKeyword("_EMISSION");mat.SetColor("_EmissionColor",Color.black);}
            EditorUtility.SetDirty(mat);return mat;
        }
        private static void EnsureShaderMaterial(string shaderName,string path)
        {
            var shader=Shader.Find(shaderName);if(shader==null)throw new System.InvalidOperationException("缺失着色器："+shaderName);
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat==null){mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}else mat.shader=shader;
            mat.enableInstancing=true;EditorUtility.SetDirty(mat);
        }
        private static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex,out var c);return c; }
    }
}
