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
    /// <summary>
    /// 午夜玻璃珍品店「亿万娃娃屋」主场景构建器。
    /// 布局（沿 z 轴）：入口门/门厅自由区（z -29.8..-18.0）→ 黄铜框玻璃幕墙（z=-18.04）→ 玻璃罩抓取区（娃娃堆/轨道/金库/原后墙）。
    /// 原左前收货口位置改为传送门装置（物理收集区/挡板/娃娃堆/轨道高度完全不变）。
    /// 物理边界（承重地板/三面墙/前侧玻璃物理边界/收货口挡板）的尺寸、位置、碰撞体与旧版一致；这里只改视觉并新增自由区/玩家/操控台/传送门。
    /// 文字只用现有 SDF 字体已覆盖的字形（站酷小薇 ZCOOLXiaoWei_SDF / Noto Sans SC 默认字体）。
    /// </summary>
    public static class GiantDollSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string MatDir = "Assets/Materials/Generated";

        // 供 Lead/测试引用的关键坐标（世界坐标；+Z 朝金库/玻璃）。
        public const float FoyerHalfWidth = 16f;
        public const float FoyerCeiling = 7.4f;
        public const float EntranceWallZ = -29.8f;   // 入口墙内表面
        public const float GlassPlaneZ = -18.04f;    // 玻璃幕墙所在平面（原前侧物理边界外表面 z=-18）
        public static readonly Vector3 PlayerSpawnPosition = new Vector3(0f, 0.05f, -27.5f);
        public static readonly Vector3 ConsolePosition = new Vector3(0f, 0f, -19.2f);
        public static readonly Vector3 ConsoleInteractPoint = new Vector3(0f, 0f, -20f);
        public const float ConsoleInteractRadius = 2.4f;
        public static readonly Vector3 OperatorStandPosition = new Vector3(0f, 0f, -18.52f);
        public static readonly Vector3 PortalPosition = GiantDollRoom.ChuteCenter;

        [MenuItem("CatchDoll/重建真实抓取主场景")]
        public static void BuildMainScene()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Settings");
            Directory.CreateDirectory("Assets/Resources");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Palette p = BuildMaterials();

            // 夜间珍品店环境光：墨绿/暖灰打底，暗面保有颜色但不发粉发青。
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#3A4A44");
            RenderSettings.ambientEquatorColor = Hex("#263530");
            RenderSettings.ambientGroundColor = Hex("#141A17");
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
            QualitySettings.shadowDistance = 48f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var urp = UniversalRenderPipeline.asset;
            if (urp != null)
            {
                // 只设置已确认存在的公开属性；High Fidelity 资产本身已开启 HDR、逐像素附加灯(上限 8)与附加灯阴影。
                urp.supportsHDR = true;
                urp.shadowDistance = 48f;
                urp.msaaSampleCount = 2;
                EditorUtility.SetDirty(urp);
            }
            BuildPostProcessing();

            var root = new GameObject("亿万娃娃屋").transform;
            var room = root.gameObject.AddComponent<GiantDollRoom>();
            room.targetDollCount = 1800; room.dollBaseRadius = 0.62f;

            BuildRoomShell(root, p);
            BuildVault(root, room, p);
            BuildChute(root, p);
            BuildBackWallShow(root, p);
            BuildHangingStars(root, p);
            BuildHallLights(root, p);

            var crane = BuildCrane(p);
            crane.room = room;
            var portal = BuildPortal(root, p, crane);

            var freeArea = BuildFreeArea(root, p);
            BuildGlassPavilion(root, p);
            var player = BuildPlayer(root, p);
            var consoleOperator = BuildConsole(root, p, player, crane);

            // 观察窗/俯瞰相机：机位取 OrbitCameraController 的当前全景预设（略下俯+后拉，让玻璃前操控台/操作员进入画面底部）；
            // AudioListener 移到独立对象，避免与第一人称相机冲突。
            var listenerGo = new GameObject("AudioListener");
            listenerGo.AddComponent<AudioListener>();
            var cameraGo = new GameObject("Main Camera"); cameraGo.tag = "MainCamera";
            var cam = cameraGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("#070C0B");
            cam.fieldOfView = 46f; cam.nearClipPlane = 0.15f; cam.farClipPlane = 160f; cam.allowHDR = true;
            var data = cameraGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var orbit = cameraGo.AddComponent<OrbitCameraController>(); orbit.crane = crane;
            // 初始机位与 OrbitCameraController 全景预设一致（运行时由它接管并平滑保持）。
            Vector3 overviewFocus = OrbitCameraController.OverviewFocus;
            Quaternion overviewRot = Quaternion.Euler(OrbitCameraController.OverviewPitch, OrbitCameraController.OverviewYaw, 0f);
            cameraGo.transform.position = overviewFocus - overviewRot * Vector3.forward * OrbitCameraController.OverviewDistance;
            cameraGo.transform.rotation = Quaternion.LookRotation(overviewFocus - cameraGo.transform.position, Vector3.up);

            var bootstrap = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            bootstrap.dollRoom = room; bootstrap.craneController = crane; bootstrap.cameraController = orbit;
            bootstrap.firstPersonPlayer = player; bootstrap.consoleOperator = consoleOperator; bootstrap.portalVisual = portal;
            if (freeArea == null) Debug.LogWarning("门厅 FreeArea 构建异常");

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            // 公司名/产品名关系到 PlayerPrefs 存档路径，保持原值不改。
            PlayerSettings.companyName = "Plush Reserve"; PlayerSettings.productName = "亿万娃娃屋";
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true; PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            AssetDatabase.SaveAssets();
            Debug.Log("场景已重建（午夜玻璃珍品店·亿万娃娃屋），需物理与画面验收：" + ScenePath);
        }

        // ============================================================================================
        //  材质
        // ============================================================================================

        private sealed class Palette
        {
            public Material hallFloor, wallGreen, panelGreen, deepGreen, foyerWood, walnut, wineVelvet, wineDark, wineGloss;
            public Material brass, brassBright, brassDark, brassGlow, steel, ivory, cream, creamFabric, rubber, skin, hair;
            public Material patina, patinaDark, patinaGlow, warmGlass, warmGlow, vaultGold, buttonRed, buttonRedPressed;
            public Material glassFacade, glassCase, beamOuter, beamMid, beamInner;
        }

        private static Palette BuildMaterials()
        {
            var p = new Palette();
            // 墨绿/深木/酒红丝绒
            p.hallFloor = Lit("Prism_HallFloor", "#14221E", 0.06f, 0.52f);
            p.wallGreen = Lit("Prism_WallGreen", "#1A2B25", 0f, 0.22f);
            p.panelGreen = Lit("Prism_PanelGreen", "#22382F", 0.08f, 0.42f);
            p.deepGreen = Lit("Prism_DeepGreen", "#101D19", 0.05f, 0.40f);
            p.foyerWood = Lit("Prism_FoyerWood", "#3A281D", 0f, 0.38f);
            p.walnut = Lit("Prism_Walnut", "#3F291C", 0f, 0.30f);
            p.wineVelvet = Lit("Prism_WineVelvet", "#4C2028", 0f, 0.06f);
            p.wineDark = Lit("Prism_WineDark", "#34161D", 0f, 0.10f);
            p.wineGloss = Lit("Prism_WineGloss", "#7A2E38", 0.18f, 0.74f);
            // 黄铜/金属
            p.brass = Lit("Prism_Brass", "#C9A35B", 0.85f, 0.62f);
            p.brassBright = Lit("Prism_BrassBright", "#E4C47E", 0.90f, 0.68f);
            p.brassDark = Lit("Prism_BrassDark", "#7A6136", 0.78f, 0.50f);
            p.brassGlow = Lit("Prism_BrassGlow", "#E4C47E", 0.30f, 0.50f, 0.55f);
            p.steel = Lit("Prism_Steel", "#A9A38F", 0.80f, 0.56f);
            p.ivory = Lit("Prism_Ivory", "#EFE3CC", 0.10f, 0.50f);
            p.cream = Lit("Prism_Cream", "#F2E7D3", 0f, 0.32f);
            p.creamFabric = Lit("Prism_CreamFabric", "#E7D8BC", 0f, 0.08f);
            p.rubber = Lit("Prism_Rubber", "#1B1715", 0.05f, 0.26f);
            p.skin = Lit("Prism_Skin", "#D8B08E", 0f, 0.36f);
            p.hair = Lit("Prism_Hair", "#2A1D17", 0f, 0.30f);
            // 铜绿/自发光
            p.patina = Lit("Prism_Patina", "#4F9C88", 0.55f, 0.56f);
            p.patinaDark = Lit("Prism_PatinaDark", "#1E3A34", 0.35f, 0.50f);
            p.patinaGlow = Lit("Prism_PatinaGlow", "#7FD8C4", 0f, 0.40f, 1.50f);
            p.warmGlass = Lit("Prism_WarmGlass", "#FFE1B0", 0f, 0.55f, 1.75f);
            p.warmGlow = Lit("Prism_WarmGlow", "#FFD49A", 0f, 0.40f, 2.50f);
            p.vaultGold = Lit("Prism_VaultGold", "#F2D190", 0.20f, 0.45f, 2.10f);
            p.buttonRed = Lit("Prism_ButtonRed", "#8E3A44", 0.10f, 0.55f, 0.22f);
            p.buttonRedPressed = Lit("Prism_ButtonRedPressed", "#C24C58", 0.10f, 0.60f, 1.40f);
            // 玻璃 / 光柱（自定义 URP Unlit 着色器）
            p.glassFacade = Glass("Prism_GlassFacade", "#10302B", 0.07f, 0.60f, 0.26f, 0.35f, 0.16f);
            p.glassCase = Glass("Prism_GlassCase", "#0E2622", 0.09f, 0.70f, 0.34f, 0.40f, 0.20f);
            p.beamOuter = Beam("Prism_BeamOuter", "#6FC9B6", 0.22f, 1.35f, 0.25f);
            p.beamMid = Beam("Prism_BeamMid", "#A6E8D8", 0.30f, 1.80f, 0.30f);
            p.beamInner = Beam("Prism_BeamInner", "#F2EAD0", 0.48f, 2.20f, 0.35f);

            // 运行时资源：娃娃高形态光环（PlushDoll 通过 Resources.Load("DollAura") 获取）；旧资源 PlushFabric/CardFoil 保留。
            EnsureShaderMaterial("CatchDoll/PlushFabric", "Assets/Resources/PlushFabric.mat");
            EnsureShaderMaterial("CatchDoll/UIHoloFoil", "Assets/Resources/CardFoil.mat");
            var aura = EnsureShaderMaterial("CatchDoll/BoutiqueGlow", "Assets/Resources/DollAura.mat");
            aura.SetColor("_Tint", Color.white);
            aura.SetFloat("_Intensity", 1.05f);
            aura.SetFloat("_UseVertexColor", 1f);
            aura.SetFloat("_UvFade", 0f);
            aura.SetFloat("_UvFadePower", 1f);
            aura.SetFloat("_BottomFade", 0f);
            aura.SetFloat("_Flicker", 0.12f);
            EditorUtility.SetDirty(aura);
            return p;
        }

        private static Material Lit(string name, string hex, float metallic, float smooth, float emission = 0f)
        {
            string path = MatDir + "/" + name + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new System.InvalidOperationException("缺失着色器：Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != shader) mat.shader = shader;
            mat.SetColor("_BaseColor", Hex(hex)); mat.SetFloat("_Metallic", metallic); mat.SetFloat("_Smoothness", smooth); mat.enableInstancing = true;
            if (emission > 0) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Hex(hex) * emission); }
            else { mat.DisableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Color.black); }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material Glass(string name, string hex, float alpha, float fresnel, float fresnelAlpha, float streak, float glow)
        {
            var mat = EnsureShaderMaterial("CatchDoll/BoutiqueGlass", MatDir + "/" + name + ".mat");
            mat.SetColor("_Tint", Hex(hex)); mat.SetFloat("_Alpha", alpha); mat.SetFloat("_Fresnel", fresnel); mat.SetFloat("_FresnelAlpha", fresnelAlpha);
            mat.SetColor("_Sheen", Hex("#F0E2C4")); mat.SetFloat("_Streak", streak); mat.SetFloat("_Glow", glow);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material Beam(string name, string hex, float intensity, float fadePower, float flicker)
        {
            var mat = EnsureShaderMaterial("CatchDoll/BoutiqueGlow", MatDir + "/" + name + ".mat");
            mat.SetColor("_Tint", Hex(hex)); mat.SetFloat("_Intensity", intensity);
            mat.SetFloat("_UseVertexColor", 0f); mat.SetFloat("_UvFade", 1f); mat.SetFloat("_UvFadePower", fadePower);
            mat.SetFloat("_BottomFade", 0.06f); mat.SetFloat("_Flicker", flicker);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureShaderMaterial(string shaderName, string path)
        {
            var shader = Shader.Find(shaderName); if (shader == null) throw new System.InvalidOperationException("缺失着色器：" + shaderName);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path); if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); } else mat.shader = shader;
            mat.enableInstancing = true; EditorUtility.SetDirty(mat);
            return mat;
        }

        // ============================================================================================
        //  抓取区壳体（原物理边界/尺寸/位置不变）
        // ============================================================================================

        private static void BuildRoomShell(Transform root, Palette p)
        {
            // 物理边界：地板/后墙/左右围墙/前侧玻璃物理边界保持原位置与尺寸，碰撞体不变。
            Box(root, "承重地板", new Vector3(0, -0.5f, 0), new Vector3(44, 1, 36), p.hallFloor, true);
            Box(root, "展厅后墙", new Vector3(0, 11, 17.5f), new Vector3(44, 22, 1), p.wallGreen, true);
            Box(root, "左侧围墙", new Vector3(-21.5f, 6, 0), new Vector3(1, 12, 36), p.wallGreen, true);
            Box(root, "右侧围墙", new Vector3(21.5f, 6, 0), new Vector3(1, 12, 36), p.wallGreen, true);
            // 前侧观察窗：保留物理边界，不用整块透明盒子覆盖画面。
            var front = Box(root, "前侧玻璃物理边界", new Vector3(0, 10, -17.5f), new Vector3(44, 20, 1), p.panelGreen, true);
            front.GetComponent<Renderer>().enabled = false;
            // 内侧窗台（装饰，位于玻璃内侧，旧名沿用）
            Box(root, "前侧观察窗基座", new Vector3(0, 0.4f, -17.15f), new Vector3(43, 0.8f, 0.32f), p.deepGreen, false);
            Box(root, "前侧细铜边", new Vector3(0, 0.84f, -17.15f), new Vector3(43, 0.07f, 0.35f), p.brass, false);

            // 地板嵌缝：暗黄铜细线代替旧霓虹。
            for (int x = -18; x <= 18; x += 6)
                Box(root, "地板嵌缝_X" + x, new Vector3(x, 0.005f, 0), new Vector3(0.045f, 0.012f, 34), p.brassDark, false);
            for (int z = -12; z <= 12; z += 6)
                Box(root, "地板嵌缝_Z" + z, new Vector3(0, 0.005f, z), new Vector3(42, 0.012f, 0.045f), p.brassDark, false);

            // 两侧：黄铜线条、酒红丝绒幕布、壁灯、结构柱/龙门侧轨（位置尺寸沿用旧版）。
            float[] curtainStarts = { -12.6f, -4.1f, 4.4f };
            float[] sconceZ = { -6.1f, 2.4f };
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(root, "侧墙上沿铜线" + sign, new Vector3(sign * 20.9f, 11.2f, 0f), new Vector3(0.07f, 0.14f, 33.5f), p.brass, false);
                Box(root, "侧墙底部铜线" + sign, new Vector3(sign * 20.93f, 0.55f, 0f), new Vector3(0.06f, 0.10f, 33f), p.brassDark, false);
                Box(root, "侧墙腰线" + sign, new Vector3(sign * 20.90f, 4.5f, 0f), new Vector3(0.06f, 0.07f, 33f), p.brass, false);
                // 丝绒幕布：每幅 6 条折叠
                for (int c = 0; c < curtainStarts.Length; c++)
                    for (int f = 0; f < 6; f++)
                    {
                        float foldZ = curtainStarts[c] + 0.37f + f * 0.74f;
                        float xOff = sign * (20.86f + (f % 2 == 0 ? 0.035f : -0.035f));
                        Box(root, "侧墙丝绒幕布" + sign + "_" + c + "_" + f, new Vector3(xOff, 6.35f, foldZ), new Vector3(0.16f, 8.3f, 0.74f), p.wineVelvet, false);
                    }
                var rod = Primitive(root, "幕布铜杆" + sign, PrimitiveType.Cylinder, new Vector3(sign * 20.80f, 10.56f, -1.9f), new Vector3(0.09f, 11.3f, 0.09f), p.brassBright, false);
                rod.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                // 壁灯（发光球只作视觉，灯光预算留给柜顶射灯/吊灯）
                for (int s = 0; s < sconceZ.Length; s++)
                {
                    float z = sconceZ[s];
                    Box(root, "侧墙壁灯底座" + sign + "_" + s, new Vector3(sign * 20.93f, 5.0f, z), new Vector3(0.12f, 0.5f, 0.24f), p.brass, false);
                    var arm = Primitive(root, "侧墙壁灯臂" + sign + "_" + s, PrimitiveType.Cylinder, new Vector3(sign * 20.76f, 5.05f, z), new Vector3(0.06f, 0.17f, 0.06f), p.brass, false);
                    arm.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    Primitive(root, "侧墙壁灯铜托" + sign + "_" + s, PrimitiveType.Cylinder, new Vector3(sign * 20.60f, 5.08f, z), new Vector3(0.26f, 0.03f, 0.26f), p.brassBright, false);
                    var globe = Primitive(root, "侧墙壁灯乳白罩" + sign + "_" + s, PrimitiveType.Sphere, new Vector3(sign * 20.58f, 5.26f, z), new Vector3(0.28f, 0.34f, 0.28f), p.warmGlass, false);
                    NoShadow(globe);
                }
                for (int z = -16; z <= 16; z += 32)
                {
                    Box(root, "结构柱" + sign + z, new Vector3(sign * 20.6f, 9.8f, z), new Vector3(0.65f, 19.6f, 0.65f), p.panelGreen, false);
                    Box(root, "柱脚镶边" + sign + z, new Vector3(sign * 20.6f, 1.2f, z), new Vector3(0.72f, 0.06f, 0.72f), p.brass, false);
                    Box(root, "柱头镶边" + sign + z, new Vector3(sign * 20.6f, 18.4f, z), new Vector3(0.74f, 0.10f, 0.74f), p.brass, false);
                    if (z > 0)
                    {
                        Box(root, "立柱铜饰条" + sign, new Vector3(sign * 20.27f, 10.4f, 15.64f), new Vector3(0.06f, 16.0f, 0.07f), p.brass, false);
                        NeonSphere(root, "立柱顶暖灯" + sign, new Vector3(sign * 20.27f, 11.6f, 15.72f), 0.16f, p.warmGlow);
                    }
                }
                Box(root, "龙门侧轨" + sign, new Vector3(sign * 20.3f, 19.6f, 0f), new Vector3(0.6f, 0.55f, 34f), p.steel, false);
            }
        }

        private static void BuildVault(Transform parent, GiantDollRoom room, Palette p)
        {
            var root = new GameObject("目标金库").transform; root.SetParent(parent, false); root.localPosition = new Vector3(0, 0, 16.6f);
            // 金库内衬：滑门打开后露出整面暖金（关闭时被门扇挡住）。
            NeonBox(root, "金库内衬金光", new Vector3(0f, 6.2f, 0.34f), new Vector3(12.3f, 12.05f, 0.06f), p.vaultGold);

            // 金库框保持原有尺寸和位置，材质改为黄铜。
            Box(root, "金库顶框", new Vector3(0, 13, 0), new Vector3(14.6f, 0.7f, 0.5f), p.brass, false);
            Box(root, "金库左框", new Vector3(-6.65f, 6.5f, 0), new Vector3(0.7f, 13f, 0.5f), p.brass, false);
            Box(root, "金库右框", new Vector3(6.65f, 6.5f, 0), new Vector3(0.7f, 13f, 0.5f), p.brass, false);
            // 暖金描边（原霓虹位置，改成低自发光黄铜线，不再发光刺眼）。
            NeonBox(root, "金库暖边左", new Vector3(-6.65f, 6.3f, -0.29f), new Vector3(0.06f, 12.3f, 0.06f), p.brassGlow);
            NeonBox(root, "金库暖边右", new Vector3(6.65f, 6.3f, -0.29f), new Vector3(0.06f, 12.3f, 0.06f), p.brassGlow);
            NeonBox(root, "金库暖边上", new Vector3(0f, 12.58f, -0.29f), new Vector3(13.2f, 0.07f, 0.06f), p.brassGlow);

            // 门扇：位置/尺寸必须保持 GiantDollRoom.ApplyVaultPose 的滑门行程（±3.1 → ±8.8）。
            room.vaultDoorLeft = Box(root, "左侧门扇", new Vector3(-3.1f, 6.2f, -0.08f), new Vector3(6.1f, 12.2f, 0.35f), p.deepGreen, false).transform;
            room.vaultDoorRight = Box(root, "右侧门扇", new Vector3(3.1f, 6.2f, -0.08f), new Vector3(6.1f, 12.2f, 0.35f), p.deepGreen, false).transform;
            Box(root, "门缝铜线", new Vector3(0, 6.2f, -0.3f), new Vector3(0.05f, 12f, 0.06f), p.brass, false);

            // 品牌灯牌：挂在金库门上部（y≈9.9–12.3）。深绿底板 + 黄铜上下沿 + 两排暖光灯珠 + 站酷快乐体中文大字。
            Box(root, "招牌底板", new Vector3(0f, 11.06f, -0.42f), new Vector3(12.4f, 2.30f, 0.16f), p.deepGreen, false);
            Box(root, "招牌金边_上", new Vector3(0f, 12.24f, -0.50f), new Vector3(12.6f, 0.08f, 0.10f), p.brassBright, false);
            Box(root, "招牌金边_下", new Vector3(0f, 9.88f, -0.50f), new Vector3(12.6f, 0.08f, 0.10f), p.brassBright, false);
            Box(root, "招牌铜边_左", new Vector3(-6.24f, 11.06f, -0.50f), new Vector3(0.08f, 2.44f, 0.10f), p.brass, false);
            Box(root, "招牌铜边_右", new Vector3(6.24f, 11.06f, -0.50f), new Vector3(0.08f, 2.44f, 0.10f), p.brass, false);
            for (int row = 0; row < 2; row++)
            {
                float y = row == 0 ? 12.06f : 10.06f;
                for (int i = 0; i < 11; i++)
                    NeonSphere(root, "招牌灯珠" + (row == 0 ? "上" : "下") + i, new Vector3(-5.0f + i * 1.0f, y, -0.56f), 0.13f, p.warmGlow);
            }
            // 品牌名/副标题均在站酷快乐体字集中；目标文字用 Noto 保证不缺字。
            WorldText(root, "招牌主标题", "亿万娃娃屋", new Vector3(0f, 11.17f, -0.54f), 1.40f, Hex("#F6E6C8"), new Vector2(11.6f, 1.8f), true);
            WorldText(root, "招牌副标题", "玻璃珍品店", new Vector3(0f, 10.26f, -0.54f), 0.34f, Hex("#E4C47E"), new Vector2(8f, 0.5f), true);

            // 目标文字紧贴锁轮上方，且整体高于娃娃堆背沿的屏幕投影，避免被堆顶挡住。
            WorldText(root, "目标前缀", "逃离目标", new Vector3(0, 9.46f, -0.36f), 0.36f, Hex("#E8DAC1"), new Vector2(8, 0.7f));
            WorldText(root, "目标金额", "¥100,000,000", new Vector3(0, 8.82f, -0.36f), 0.90f, Hex("#E9CB8A"), new Vector2(12.2f, 1.3f), true);

            // 锁轮：黄铜圆盘 + 暗铜轮辐/墨绿轮毂 + 暖金轮灯。
            var disc = Primitive(root, "金库锁轮", PrimitiveType.Cylinder, new Vector3(0, 7.35f, -0.45f), new Vector3(2.1f, 0.08f, 2.1f), p.brass, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 3; i++)
                RotatedPrimitive(root, "锁轮辐条" + i, PrimitiveType.Cube, new Vector3(0, 7.35f, -0.565f), new Vector3(1.9f, 0.12f, 0.07f), p.brassDark, 0f, 0f, i * 60f);
            var hub = Primitive(root, "锁轮轮毂", PrimitiveType.Cylinder, new Vector3(0, 7.35f, -0.6f), new Vector3(0.82f, 0.08f, 0.82f), p.deepGreen, false);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                NeonSphere(root, "锁轮灯" + i, new Vector3(Mathf.Cos(a) * 0.78f, 7.35f + Mathf.Sin(a) * 0.78f, -0.56f), 0.15f, p.warmGlow);
            }

            // 金库暖光：GiantDollRoom 会在开门时把 intensity 从 1.5 提到 5；这里只定初始 1.5、颜色、范围与位置。
            var glow = new GameObject("金库暖光").AddComponent<Light>();
            glow.transform.SetParent(root, false);
            glow.transform.localPosition = new Vector3(0, 9.0f, -2.0f);
            glow.type = LightType.Point; glow.range = 16f; glow.intensity = 1.5f; glow.color = Hex("#FFD08A");
            glow.shadows = LightShadows.None; glow.renderMode = LightRenderMode.ForcePixel;
            room.vaultGlowLight = glow;
        }

        private static void BuildChute(Transform parent, Palette p)
        {
            var root = new GameObject("实际收货口").transform; root.SetParent(parent, false); root.position = GiantDollRoom.ChuteCenter;
            float w = GiantDollRoom.ChuteWidth, d = GiantDollRoom.ChuteDepth, h = GiantDollRoom.ChuteRimHeight;
            Box(root, "收货底板", new Vector3(0, 0.06f, 0), new Vector3(w - 0.4f, 0.12f, d - 0.4f), p.deepGreen, false);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                // 四面挡板保持原尺寸/位置与碰撞体：收货口尺寸、位置与物理边界不变。
                Box(root, "挡板Z" + sign, new Vector3(0, h / 2f, sign * d / 2f), new Vector3(w + 0.4f, h, 0.4f), p.panelGreen, true);
                Box(root, "挡板X" + sign, new Vector3(sign * w / 2f, h / 2f, 0), new Vector3(0.4f, h, d + 0.4f), p.panelGreen, true);
                Box(root, "铜框Z" + sign, new Vector3(0, h + 0.05f, sign * d / 2f), new Vector3(w + 0.5f, 0.1f, 0.5f), p.brass, false);
                Box(root, "铜框X" + sign, new Vector3(sign * w / 2f, h + 0.05f, 0), new Vector3(0.5f, 0.1f, d + 0.5f), p.brass, false);
                // 口沿暖金细线（原绿色霓虹改成低自发光黄铜线，配合传送门铜绿光）。
                NeonBox(root, "内沿光带" + sign, new Vector3(0, h - 0.15f, sign * (d / 2f - 0.22f)), new Vector3(w - 0.4f, 0.045f, 0.045f), p.brassGlow);
                NeonBox(root, "内沿侧灯" + sign, new Vector3(sign * (w / 2f - 0.22f), h - 0.15f, 0), new Vector3(0.045f, 0.045f, d - 0.4f), p.brassGlow);
            }
            // 入仓灯牌：两立柱落在后挡板上，牌面悬在挡板后上方，不占收货口内部空间，全部无碰撞体。
            var signRoot = new GameObject("入仓灯牌").transform; signRoot.SetParent(root, false);
            signRoot.localPosition = new Vector3(0f, 4.25f, d / 2f + 0.32f);
            Box(signRoot, "入仓牌底板", Vector3.zero, new Vector3(4.5f, 1.55f, 0.16f), p.deepGreen, false);
            NeonBox(signRoot, "入仓牌铜边左", new Vector3(-2.2f, 0f, -0.11f), new Vector3(0.07f, 1.5f, 0.05f), p.brass);
            NeonBox(signRoot, "入仓牌铜边右", new Vector3(2.2f, 0f, -0.11f), new Vector3(0.07f, 1.5f, 0.05f), p.brass);
            NeonBox(signRoot, "入仓牌铜边上", new Vector3(0f, 0.775f, -0.11f), new Vector3(4.47f, 0.07f, 0.05f), p.brassBright);
            NeonBox(signRoot, "入仓牌铜边下", new Vector3(0f, -0.775f, -0.11f), new Vector3(4.47f, 0.07f, 0.05f), p.brassBright);
            WorldText(signRoot, "入仓标识", "珍品入仓", new Vector3(0f, 0.20f, -0.13f), 0.70f, Hex("#F3E7CF"), new Vector2(4.2f, 0.9f), true);
            WorldText(signRoot, "入仓小字", "珍品入仓口", new Vector3(0f, -0.42f, -0.13f), 0.30f, Hex("#C9B994"), new Vector2(4.2f, 0.45f));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(root, "出口牌立柱" + sign, new Vector3(sign * 1.75f, 3.03f, d / 2f + 0.16f), new Vector3(0.11f, 0.88f, 0.11f), p.steel, false);
                NeonSphere(signRoot, "入仓牌暖灯" + sign, new Vector3(sign * 2.36f, 0.35f, -0.02f), 0.14f, p.warmGlow);
            }
        }

        /// <summary>后墙：圆点灯牌 + 黄铜竖向/踢脚饰线（去粉/青霓虹）。位置沿用旧版，避免默认视角遮挡。</summary>
        private static void BuildBackWallShow(Transform root, Palette p)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(root, "后墙立柱饰条" + sign, new Vector3(sign * 19.4f, 11f, 16.9f), new Vector3(0.22f, 21f, 0.14f), p.brassDark, false);
                Box(root, "后墙铜线" + sign, new Vector3(sign * 9.4f, 10.4f, 16.86f), new Vector3(0.07f, 19.4f, 0.07f), p.brass, false);
                Box(root, "后墙铜线外" + sign, new Vector3(sign * 15.9f, 10.4f, 16.86f), new Vector3(0.07f, 19.4f, 0.07f), p.brass, false);
                NeonBox(root, "后墙底部暖线" + sign, new Vector3(sign * 14.6f, 0.55f, 16.88f), new Vector3(13.6f, 0.06f, 0.06f), p.brassGlow);
            }
            Box(root, "后墙高位铜线", new Vector3(0f, 20.6f, 16.80f), new Vector3(41f, 0.08f, 0.08f), p.brass, false);

            // 圆点灯牌：黄铜圈 + 深绿盘 + 一圈暖光灯珠 + 中文短词「抓空 / 一亿」，框住金库两翼。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float cx = sign * 12.35f, cy = 8.8f;
                RotatedPrimitive(root, "圆点灯牌外圈" + sign, PrimitiveType.Cylinder, new Vector3(cx, cy, 16.90f), new Vector3(3.36f, 0.04f, 3.36f), p.brass, 90f, 0f, 0f);
                RotatedPrimitive(root, "圆点灯牌盘面" + sign, PrimitiveType.Cylinder, new Vector3(cx, cy, 16.85f), new Vector3(3.0f, 0.03f, 3.0f), p.deepGreen, 90f, 0f, 0f);
                for (int i = 0; i < 10; i++)
                {
                    float a = (i * 36f + 18f) * Mathf.Deg2Rad;
                    NeonSphere(root, "圆点灯牌灯珠" + sign + "_" + i, new Vector3(cx + Mathf.Cos(a) * 1.34f, cy + Mathf.Sin(a) * 1.34f, 16.77f), 0.15f, p.warmGlow);
                }
                WorldText(root, "圆点灯牌字" + sign, sign < 0 ? "抓空" : "一亿", new Vector3(cx, cy, 16.75f), 0.76f, sign < 0 ? Hex("#F2E7D3") : Hex("#E9CB8A"), new Vector2(2.6f, 1.2f), true);
            }
        }

        /// <summary>悬挂星点：细吊线 + 交叉黄铜灯条 + 暖白星芯，落在画面上缘两侧，不挡娃娃堆。</summary>
        private static void BuildHangingStars(Transform root, Palette p)
        {
            Vector3[] positions =
            {
                new Vector3(-17.6f, 12.2f, 11.0f), new Vector3(-14.2f, 13.2f, 8.8f), new Vector3(-18.6f, 13.8f, 5.4f),
                new Vector3(17.4f, 15.6f, 10.4f), new Vector3(14.4f, 16.2f, 8.4f), new Vector3(18.4f, 14.3f, 5.0f)
            };
            float[] sizes = { 0.64f, 0.5f, 0.42f, 0.64f, 0.5f, 0.42f };
            for (int i = 0; i < positions.Length; i++)
            {
                var pos = positions[i]; float len = sizes[i];
                var wire = Box(root, "星点吊线" + i, new Vector3(pos.x, (22f + pos.y) * 0.5f, pos.z), new Vector3(0.035f, 22f - pos.y, 0.035f), p.brassDark, false);
                NoShadow(wire);
                var star = new GameObject("悬挂星点" + i); star.transform.SetParent(root, false); star.transform.localPosition = pos;
                NoShadow(RotatedPrimitive(star.transform, "星芒A", PrimitiveType.Cube, Vector3.zero, new Vector3(len, 0.085f, 0.055f), p.brassGlow, 0f, 0f, 45f));
                NoShadow(RotatedPrimitive(star.transform, "星芒B", PrimitiveType.Cube, Vector3.zero, new Vector3(0.085f, len, 0.055f), p.brassGlow, 0f, 0f, 45f));
                NeonSphere(star.transform, "星芯", Vector3.zero, len * 0.3f, p.warmGlow);
            }
        }

        // ============================================================================================
        //  灯光
        // ============================================================================================

        private static void BuildHallLights(Transform root, Palette p)
        {
            // 暖色主光：方向光，照暖娃娃堆与金库；青灰补光只抬暗部轮廓。
            var sun = new GameObject("暖色主光").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.15f; sun.color = Hex("#FFE9C8");
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.62f; sun.shadowBias = 0.05f;
            sun.transform.rotation = Quaternion.Euler(48f, -30f, 0f);
            var fill = new GameObject("青灰补光").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.34f; fill.color = Hex("#7FA8A8");
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(24f, 150f, 0f);

            // 抓取区暖光：两盏暖柜灯 + 一盏前厅补光 + 两盏柜顶射灯（全部无阴影，控制附加灯数量）。
            PointLight(root, "暖柜灯_左", new Vector3(-12.0f, 12.5f, 3.0f), Hex("#FFD2A0"), 34f, 28f);
            PointLight(root, "暖柜灯_右", new Vector3(12.0f, 12.5f, 5.0f), Hex("#FFD9B0"), 32f, 28f);
            PointLight(root, "抓取区补光", new Vector3(0f, 9.5f, -5.5f), Hex("#FFE0BC"), 24f, 22f);
            SpotLight(root, "暖色射灯_左", new Vector3(-10.5f, 20.8f, 5.5f), new Vector3(-2.5f, 1.5f, 2.0f), Hex("#FFDFB4"), 210f, 32f, 56f, 32f);
            SpotLight(root, "暖色射灯_右", new Vector3(10.5f, 20.8f, 5.5f), new Vector3(2.5f, 1.5f, 2.0f), Hex("#FFDFB4"), 210f, 32f, 56f, 32f);
        }

        private static Light PointLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point; light.color = color; light.intensity = intensity; light.range = range;
            light.shadows = LightShadows.None; light.renderMode = LightRenderMode.ForcePixel;
            return light;
        }

        private static Light SpotLight(Transform parent, string name, Vector3 position, Vector3 target, Color color, float intensity, float range, float angle, float innerAngle)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(target - position, Vector3.up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot; light.color = color; light.intensity = intensity; light.range = range;
            light.spotAngle = angle; light.innerSpotAngle = innerAngle;
            light.shadows = LightShadows.None; light.renderMode = LightRenderMode.ForcePixel;
            return light;
        }

        private static CraneController BuildCrane(Palette p)
        {
            var craneGo = new GameObject("龙门天车");
            var crane = craneGo.AddComponent<CraneController>();
            // room / bridgeTransform / trolleyTransform / cableTransform 由 BuildMainScene 补齐，字段名与旧版一致。
            crane.metalMaterial = p.steel; crane.darkMaterial = p.deepGreen; crane.accentMaterial = p.brass; crane.tipMaterial = p.rubber;
            var bridge = new GameObject("移动横梁").transform; bridge.SetParent(craneGo.transform, false); crane.bridgeTransform = bridge;
            Box(bridge, "横梁主结构", Vector3.zero, new Vector3(40.5f, 0.48f, 0.85f), p.panelGreen, false);
            Box(bridge, "横梁饰带", new Vector3(0, 0.27f, 0), new Vector3(40.4f, 0.06f, 0.88f), p.brass, false);
            NeonBox(bridge, "横梁暖金灯带", new Vector3(0f, -0.02f, -0.44f), new Vector3(40.2f, 0.045f, 0.04f), p.brassGlow);
            var trolley = new GameObject("轨道电动小车").transform; trolley.SetParent(craneGo.transform, false); crane.trolleyTransform = trolley;
            Box(trolley, "小车机身", Vector3.zero, new Vector3(2.2f, 0.65f, 1.5f), p.ivory, false);
            Box(trolley, "小车金边", new Vector3(0, 0.27f, 0), new Vector3(2.24f, 0.07f, 1.54f), p.brass, false);
            Box(trolley, "小车散热格栅", new Vector3(0, -0.1f, -0.76f), new Vector3(1.5f, 0.28f, 0.04f), p.rubber, false);
            WorldText(trolley, "小车编号", "01", new Vector3(0, 0.12f, -0.80f), 0.22f, Hex("#12211D"), new Vector2(1.2f, 0.4f), true);
            NeonSphere(trolley, "小车车灯L", new Vector3(-0.82f, 0.05f, -0.80f), 0.15f, p.warmGlow);
            NeonSphere(trolley, "小车车灯R", new Vector3(0.82f, 0.05f, -0.80f), 0.15f, p.warmGlow);
            var cable = Primitive(craneGo.transform, "卷扬钢索", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.06f, 1, 0.06f), p.steel, false);
            crane.cableTransform = cable.transform;
            return crane;
        }

        // ============================================================================================
        //  传送门（原左前收货口位置，物理收集区不动）
        // ============================================================================================

        private static PortalVisualController BuildPortal(Transform parent, Palette p, CraneController crane)
        {
            var go = new GameObject("Portal"); go.transform.SetParent(parent, false); go.transform.localPosition = GiantDollRoom.ChuteCenter;
            var portal = go.AddComponent<PortalVisualController>();
            Transform t = go.transform;

            // 外圈黄铜环（24 段，压在收货口铜框上方 y≈2.76）
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f; float deg = i * 15f;
                var seg = RotatedPrimitive(t, "传送环_黄铜" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * 3.22f, 2.76f, Mathf.Sin(a) * 3.22f), new Vector3(0.74f, 0.18f, 0.36f), p.brass, 0f, -(90f + deg), 0f);
                NoShadow(seg);
            }
            // 内圈铜绿凹环（20 段）
            for (int i = 0; i < 20; i++)
            {
                float a = i * Mathf.PI * 2f / 20f; float deg = i * 18f;
                var seg = RotatedPrimitive(t, "传送环_铜绿" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * 2.66f, 2.67f, Mathf.Sin(a) * 2.66f), new Vector3(0.62f, 0.12f, 0.56f), p.patina, 0f, -(90f + deg), 0f);
                NoShadow(seg);
            }
            // 自发光细环（32 段，铜绿）
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI * 2f / 32f; float deg = i * 11.25f;
                var seg = RotatedPrimitive(t, "传送环_光" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * 3.02f, 2.87f, Mathf.Sin(a) * 3.02f), new Vector3(0.48f, 0.045f, 0.10f), p.patinaGlow, 0f, -(90f + deg), 0f);
                NoShadow(seg);
            }

            // 旋转刻度：外圈 24 刻度（每 3 格一根加长发光主刻度）+ 内圈 12 反向刻度
            var tickRoot = new GameObject("旋转刻度").transform; tickRoot.SetParent(t, false); tickRoot.localPosition = new Vector3(0f, 2.90f, 0f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f; float deg = i * 15f;
                bool major = i % 3 == 0;
                var tick = RotatedPrimitive(tickRoot, "外刻度" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * 2.88f, 0f, Mathf.Sin(a) * 2.88f),
                    new Vector3(major ? 0.36f : 0.22f, major ? 0.16f : 0.10f, 0.07f), major ? p.patinaGlow : p.brassBright, 0f, -deg, 0f);
                NoShadow(tick);
            }
            var tickInner = new GameObject("内旋转刻度").transform; tickInner.SetParent(t, false); tickInner.localPosition = new Vector3(0f, 2.95f, 0f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f + 0.26f; float deg = i * 30f + 15f;
                var tick = RotatedPrimitive(tickInner, "内刻度" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * 2.42f, 0f, Mathf.Sin(a) * 2.42f), new Vector3(0.24f, 0.08f, 0.055f), p.brassBright, 0f, -deg, 0f);
                NoShadow(tick);
            }
            portal.tickRing = tickRoot;
            portal.tickRingInner = tickInner;

            // 光柱：三层叠加圆柱（外柔内亮），由 BoutiqueGlow 加法混合、顶部渐隐；无碰撞、不投影。
            var beamRoot = new GameObject("光柱").transform; beamRoot.SetParent(t, false); beamRoot.localPosition = Vector3.zero;
            AddBeamCylinder(beamRoot, "光柱_外", 8.0f, 3.20f, 5.60f, p.beamOuter);
            AddBeamCylinder(beamRoot, "光柱_中", 7.8f, 1.80f, 5.20f, p.beamMid);
            AddBeamCylinder(beamRoot, "光柱_芯", 7.6f, 0.80f, 4.90f, p.beamInner);
            portal.beamRoot = beamRoot;

            // 传送门点光源（铜绿，脉冲时转暖金）
            var lightGo = new GameObject("传送门光源"); lightGo.transform.SetParent(t, false); lightGo.transform.localPosition = new Vector3(0f, 4.8f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point; light.color = Hex("#8FE0CC"); light.intensity = 10f; light.range = 13f;
            light.shadows = LightShadows.None; light.renderMode = LightRenderMode.ForcePixel;
            portal.portalLight = light;
            portal.baseLightIntensity = 10f;

            // 上升光尘（运行时由 PortalVisualController 驱动上升/绕行/循环）
            var moteRoot = new GameObject("光尘").transform; moteRoot.SetParent(t, false);
            var motes = new Transform[16];
            for (int i = 0; i < motes.Length; i++)
            {
                float a = i * 2.399f;
                float r = 2.1f + (i % 5) * 0.17f;
                float y = 3.0f + (i % 4) * 0.85f;
                float dia = 0.10f + (i % 3) * 0.03f;
                var mote = NeonSphere(moteRoot, "光尘" + i, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), dia, i % 2 == 0 ? p.patinaGlow : p.warmGlow);
                motes[i] = mote.transform;
            }
            portal.motes = motes;
            portal.crane = crane;
            portal.waveLocalY = 2.96f;
            return portal;
        }

        private static void AddBeamCylinder(Transform parent, string name, float centerY, float diameter, float halfHeight, Material material)
        {
            var go = Primitive(parent, name, PrimitiveType.Cylinder, new Vector3(0f, centerY, 0f), new Vector3(diameter, halfHeight, diameter), material, false);
            NoShadow(go);
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.receiveShadows = false;
        }

        // ============================================================================================
        //  门厅自由区（入口门 + 木地板 + 墨绿墙 + 黄铜框玻璃顶棚 + 吊灯 + 陈列柜 + 接收装置）
        // ============================================================================================

        private static Transform BuildFreeArea(Transform parent, Palette p)
        {
            var free = new GameObject("FreeArea").transform; free.SetParent(parent, false);
            Transform t = free;

            // 走行面与围合（全部带碰撞）：顶面 y=0；内空 x[-16,16]，z[-29.8,-18.0]；出口由原前侧玻璃物理边界挡住。
            Box(t, "门厅木地板", new Vector3(0f, -0.25f, -24.2f), new Vector3(33f, 0.5f, 12.4f), p.foyerWood, true);
            Box(t, "门厅左墙", new Vector3(-16.3f, 3.7f, -24.2f), new Vector3(0.6f, 7.4f, 12.4f), p.wallGreen, true);
            Box(t, "门厅右墙", new Vector3(16.3f, 3.7f, -24.2f), new Vector3(0.6f, 7.4f, 12.4f), p.wallGreen, true);
            Box(t, "入口墙", new Vector3(0f, 3.7f, -30.1f), new Vector3(33.6f, 7.4f, 0.6f), p.wallGreen, true);

            // 木地板拼缝 + 中央丝绒地毯（无碰撞，纯视觉）。
            for (int i = -4; i <= 4; i++)
                Box(t, "木地板拼缝" + i, new Vector3(i * 3.4f, 0.008f, -24.2f), new Vector3(0.035f, 0.012f, 12.2f), p.brassDark, false);
            Box(t, "门厅地毯", new Vector3(0f, 0.012f, -24.6f), new Vector3(5.4f, 0.02f, 9.8f), p.wineVelvet, false);
            Box(t, "地毯铜边_左", new Vector3(-2.76f, 0.024f, -24.6f), new Vector3(0.08f, 0.012f, 9.9f), p.brass, false);
            Box(t, "地毯铜边_右", new Vector3(2.76f, 0.024f, -24.6f), new Vector3(0.08f, 0.012f, 9.9f), p.brass, false);
            Box(t, "地毯铜边_前", new Vector3(0f, 0.024f, -29.49f), new Vector3(5.4f, 0.012f, 0.08f), p.brass, false);
            Box(t, "地毯铜边_后", new Vector3(0f, 0.024f, -19.71f), new Vector3(5.4f, 0.012f, 0.08f), p.brass, false);

            // 侧墙护墙板/丝绒壁板/黄铜壁柱
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(t, "门厅护墙板" + sign, new Vector3(sign * 15.97f, 0.60f, -24.2f), new Vector3(0.06f, 1.2f, 12.2f), p.walnut, false);
                Box(t, "门厅护墙铜线" + sign, new Vector3(sign * 15.93f, 1.24f, -24.2f), new Vector3(0.08f, 0.06f, 12.3f), p.brass, false);
                for (int i = 0; i < 3; i++)
                {
                    float z = -27.5f + i * 3.6f;
                    Box(t, "门厅丝绒壁板" + sign + "_" + i, new Vector3(sign * 15.96f, 3.25f, z), new Vector3(0.06f, 3.5f, 2.6f), p.wineDark, false);
                    Box(t, "门厅壁板铜框上" + sign + "_" + i, new Vector3(sign * 15.90f, 5.02f, z), new Vector3(0.05f, 0.05f, 2.72f), p.brass, false);
                    Box(t, "门厅壁板铜框下" + sign + "_" + i, new Vector3(sign * 15.90f, 1.48f, z), new Vector3(0.05f, 0.05f, 2.72f), p.brass, false);
                }
                for (int i = 0; i < 4; i++)
                {
                    float z = -29.4f + i * 3.75f;
                    Box(t, "门厅黄铜壁柱" + sign + "_" + i, new Vector3(sign * 15.93f, 3.7f, z), new Vector3(0.14f, 7.3f, 0.14f), p.brassDark, false);
                }
            }

            // 入口墙内表面装饰（门两侧）
            Box(t, "入口墙护墙板", new Vector3(0f, 0.60f, -29.78f), new Vector3(32f, 1.2f, 0.06f), p.walnut, false);
            Box(t, "入口墙护墙铜线", new Vector3(0f, 1.24f, -29.74f), new Vector3(32f, 0.06f, 0.08f), p.brass, false);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                for (int i = 0; i < 2; i++)
                {
                    float x = sign * (6.2f + i * 5.6f);
                    Box(t, "入口墙丝绒壁板" + sign + "_" + i, new Vector3(x, 3.45f, -29.77f), new Vector3(4.4f, 3.6f, 0.06f), p.wineDark, false);
                    Box(t, "入口墙壁板铜框上" + sign + "_" + i, new Vector3(x, 5.26f, -29.72f), new Vector3(4.5f, 0.05f, 0.05f), p.brass, false);
                    Box(t, "入口墙壁板铜框下" + sign + "_" + i, new Vector3(x, 1.64f, -29.72f), new Vector3(4.5f, 0.05f, 0.05f), p.brass, false);
                }
                Box(t, "入口墙黄铜饰条" + sign, new Vector3(sign * 3.4f, 4.2f, -29.74f), new Vector3(0.10f, 5.9f, 0.08f), p.brassDark, false);
                Box(t, "入口墙黄铜饰条外" + sign, new Vector3(sign * 15.1f, 4.2f, -29.74f), new Vector3(0.10f, 5.9f, 0.08f), p.brassDark, false);
            }

            // 门厅上方保持开敞（不做整片玻璃顶棚/铜梁）：俯瞰抓取时这些梁会横在镜头与娃娃堆之间。
            // 只在两侧墙顶与入口墙顶加黄铜压顶，并在入口门内侧做一小片黄铜框玻璃雨棚，保留玻璃珍品店气质。
            for (int sign = -1; sign <= 1; sign += 2)
                Box(t, "门厅墙顶铜檐" + sign, new Vector3(sign * 16.02f, 7.42f, -24.2f), new Vector3(0.42f, 0.12f, 12.5f), p.brass, false);
            Box(t, "入口墙顶铜檐", new Vector3(0f, 7.42f, -29.87f), new Vector3(32.4f, 0.12f, 0.42f), p.brass, false);
            var awning = Box(t, "入口玻璃雨棚", new Vector3(0f, 6.52f, -29.15f), new Vector3(5.2f, 0.04f, 1.35f), p.glassFacade, false);
            NoShadow(awning);
            Box(t, "雨棚铜梁_前", new Vector3(0f, 6.47f, -28.50f), new Vector3(5.36f, 0.12f, 0.12f), p.brass, false);
            Box(t, "雨棚铜梁_左", new Vector3(-2.62f, 6.47f, -29.15f), new Vector3(0.12f, 0.12f, 1.38f), p.brass, false);
            Box(t, "雨棚铜梁_右", new Vector3(2.62f, 6.47f, -29.15f), new Vector3(0.12f, 0.12f, 1.38f), p.brass, false);
            Box(t, "雨棚铜梁_后", new Vector3(0f, 6.47f, -29.78f), new Vector3(5.36f, 0.12f, 0.12f), p.brassDark, false);

            // 四盏乳白暖光吊灯（含点光源）
            BuildPendantLamp(t, "吊灯_左前", -8.2f, -25.0f, p);
            BuildPendantLamp(t, "吊灯_右前", 8.2f, -25.0f, p);
            BuildPendantLamp(t, "吊灯_左后", -8.2f, -20.4f, p);
            BuildPendantLamp(t, "吊灯_右后", 8.2f, -20.4f, p);

            // 两侧壁灯（乳白罩 + 小点光源）
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(t, "门厅壁灯底座" + sign, new Vector3(sign * 15.93f, 3.95f, -26.3f), new Vector3(0.12f, 0.46f, 0.24f), p.brass, false);
                var arm = Primitive(t, "门厅壁灯臂" + sign, PrimitiveType.Cylinder, new Vector3(sign * 15.80f, 4.0f, -26.3f), new Vector3(0.06f, 0.10f, 0.06f), p.brass, false);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Primitive(t, "门厅壁灯铜托" + sign, PrimitiveType.Cylinder, new Vector3(sign * 15.66f, 4.02f, -26.3f), new Vector3(0.26f, 0.03f, 0.26f), p.brassBright, false);
                var globe = Primitive(t, "门厅壁灯乳白罩" + sign, PrimitiveType.Sphere, new Vector3(sign * 15.64f, 4.2f, -26.3f), new Vector3(0.30f, 0.36f, 0.30f), p.warmGlass, false);
                NoShadow(globe);
                PointLight(t, "门厅壁灯光" + sign, new Vector3(sign * 15.15f, 4.15f, -26.3f), Hex("#FFD0A0"), 8f, 8.5f);
            }

            // 两侧珍品陈列柜（黄铜框玻璃罩 + 站立的优质/稀有展示娃 + 铭牌）；底座带碰撞。
            BuildVitrine(t, -1, 4, 1, "优质珍品", p);
            BuildVitrine(t, 1, 7, 2, "稀有珍品", p);

            // 门厅右侧「接收装置」：黄铜底座 + 铜绿发光球，与左侧传送门呼应（带碰撞底座）。
            Box(t, "接收装置底座", new Vector3(11.6f, 0.55f, -19.1f), new Vector3(0.86f, 1.1f, 0.86f), p.deepGreen, true);
            Box(t, "接收装置铜台", new Vector3(11.6f, 1.13f, -19.1f), new Vector3(0.94f, 0.07f, 0.94f), p.brass, false);
            Primitive(t, "接收装置铜环", PrimitiveType.Cylinder, new Vector3(11.6f, 1.24f, -19.1f), new Vector3(0.66f, 0.035f, 0.66f), p.brassBright, false);
            NeonSphere(t, "接收装置铜绿球", new Vector3(11.6f, 1.52f, -19.1f), 0.42f, p.patinaGlow);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.5f;
                var claw = RotatedPrimitive(t, "接收装置铜爪" + i, PrimitiveType.Cube, new Vector3(11.6f + Mathf.Cos(a) * 0.24f, 1.42f, -19.1f + Mathf.Sin(a) * 0.24f), new Vector3(0.05f, 0.26f, 0.05f), p.brass, 18f, 0f, 0f);
                claw.transform.localRotation = Quaternion.Euler(18f, -a * Mathf.Rad2Deg, 0f);
            }
            WorldText(t, "接收装置文字", "接收装置", new Vector3(11.6f, 0.62f, -19.55f), 0.18f, Hex("#EADFC8"), new Vector2(1.0f, 0.3f));

            BuildEntranceDoor(t, p);
            return free;
        }

        private static void BuildPendantLamp(Transform parent, string name, float x, float z, Palette p)
        {
            var root = new GameObject(name).transform; root.SetParent(parent, false);
            // 开敞门厅：细吊线一路向上伸出画面（隐藏在夜色里），不依赖顶棚。
            Primitive(root, "吊线", PrimitiveType.Cylinder, new Vector3(x, 8.95f, z), new Vector3(0.022f, 3.05f, 0.022f), p.brassDark, false);
            Primitive(root, "灯头铜座", PrimitiveType.Cylinder, new Vector3(x, 5.95f, z), new Vector3(0.32f, 0.09f, 0.32f), p.brassBright, false);
            var globe = Primitive(root, "乳白灯罩", PrimitiveType.Sphere, new Vector3(x, 5.56f, z), new Vector3(0.60f, 0.66f, 0.60f), p.warmGlass, false);
            NoShadow(globe);
            Primitive(root, "灯罩铜箍", PrimitiveType.Cylinder, new Vector3(x, 5.87f, z), new Vector3(0.34f, 0.04f, 0.34f), p.brass, false);
            NeonSphere(root, "灯底铜珠", new Vector3(x, 5.22f, z), 0.10f, p.brassBright);
            PointLight(root, "吊灯光源", new Vector3(x, 5.42f, z), Hex("#FFD3A0"), 14f, 11f);
        }

        private static void BuildVitrine(Transform parent, int sign, int theme, int tier, string label, Palette p)
        {
            float vx = sign * 15.25f, vz = -23.0f;
            string tag = sign < 0 ? "L" : "R";
            Box(parent, "陈列柜底座" + tag, new Vector3(vx, 0.50f, vz), new Vector3(1.1f, 1.0f, 3.2f), p.deepGreen, true);
            Box(parent, "陈列柜铜台" + tag, new Vector3(vx, 1.03f, vz), new Vector3(1.16f, 0.07f, 3.26f), p.brass, false);
            Box(parent, "陈列柜丝绒背板" + tag, new Vector3(vx + sign * 0.48f, 2.42f, vz), new Vector3(0.04f, 2.6f, 2.86f), p.wineVelvet, false);
            var caseGlass = Box(parent, "陈列柜玻璃罩" + tag, new Vector3(vx, 2.43f, vz), new Vector3(1.02f, 2.72f, 3.02f), p.glassCase, false);
            NoShadow(caseGlass);
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                    Box(parent, "陈列柜铜柱" + tag + ix + iz, new Vector3(vx + ix * 0.52f, 2.43f, vz + iz * 1.52f), new Vector3(0.075f, 2.74f, 0.075f), p.brass, false);
            Box(parent, "陈列柜顶框外" + tag, new Vector3(vx - sign * 0.52f, 3.80f, vz), new Vector3(0.08f, 0.08f, 3.12f), p.brass, false);
            Box(parent, "陈列柜顶框内" + tag, new Vector3(vx + sign * 0.52f, 3.80f, vz), new Vector3(0.08f, 0.08f, 3.12f), p.brass, false);
            Box(parent, "陈列柜顶框前" + tag, new Vector3(vx, 3.80f, vz - 1.52f), new Vector3(1.10f, 0.08f, 0.08f), p.brass, false);
            Box(parent, "陈列柜顶框后" + tag, new Vector3(vx, 3.80f, vz + 1.52f), new Vector3(1.10f, 0.08f, 0.08f), p.brass, false);
            NeonSphere(parent, "陈列柜顶饰" + tag, new Vector3(vx, 3.92f, vz), 0.16f, p.brassBright);
            Primitive(parent, "陈列柜展台" + tag, PrimitiveType.Cylinder, new Vector3(vx, 1.16f, vz), new Vector3(0.95f, 0.09f, 0.95f), p.brassDark, false);

            // 展示娃：直接用场景娃娃网格 + 顶点绒面材质，站姿面向门厅中央。
            var fabric = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/PlushFabric.mat");
            if (fabric != null)
            {
                var doll = new GameObject("展示珍品_" + tag);
                doll.transform.SetParent(parent, false);
                doll.transform.localPosition = new Vector3(vx - sign * 0.02f, 2.08f, vz);
                doll.transform.localRotation = Quaternion.Euler(0f, sign * 90f, 0f);
                doll.transform.localScale = Vector3.one * 1.15f;
                doll.AddComponent<MeshFilter>().sharedMesh = PlushMeshFactory.Get(theme, tier);
                var r = doll.AddComponent<MeshRenderer>();
                r.sharedMaterial = fabric;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            Box(parent, "陈列柜铭牌" + tag, new Vector3(sign * 14.69f, 0.72f, vz), new Vector3(0.03f, 0.26f, 1.35f), p.brassBright, false);
            WorldText(parent, "陈列柜铭牌字" + tag, label, new Vector3(sign * 14.665f, 0.72f, vz), 0.20f, Hex("#12211D"), new Vector2(1.3f, 0.31f), true, sign * 90f);
        }

        private static void BuildEntranceDoor(Transform free, Palette p)
        {
            var door = new GameObject("EntranceDoor").transform; door.SetParent(free, false); door.localPosition = new Vector3(0f, 0f, -29.95f);
            Transform t = door;

            // 门框（黄铜）+ 门坎
            Box(t, "门框左", new Vector3(-1.34f, 1.68f, 0.17f), new Vector3(0.24f, 3.36f, 0.30f), p.brass, false);
            Box(t, "门框右", new Vector3(1.34f, 1.68f, 0.17f), new Vector3(0.24f, 3.36f, 0.30f), p.brass, false);
            Box(t, "门框上", new Vector3(0f, 3.42f, 0.17f), new Vector3(2.98f, 0.28f, 0.34f), p.brass, false);
            Box(t, "门坎", new Vector3(0f, 0.05f, 0.24f), new Vector3(2.72f, 0.10f, 0.38f), p.brassDark, false);
            Box(t, "门框顶饰", new Vector3(0f, 3.64f, 0.17f), new Vector3(3.30f, 0.14f, 0.38f), p.brassBright, false);

            // 双开门扇：墨绿门板 + 酒红嵌板 + 黄铜踢脚/把手
            for (int sign = -1; sign <= 1; sign += 2)
            {
                string tag = sign < 0 ? "L" : "R";
                Box(t, "门扇" + tag, new Vector3(sign * 0.60f, 1.56f, 0.20f), new Vector3(1.14f, 3.0f, 0.10f), p.deepGreen, false);
                Box(t, "门扇嵌板_下" + tag, new Vector3(sign * 0.60f, 0.98f, 0.26f), new Vector3(0.76f, 0.98f, 0.04f), p.wineDark, false);
                Box(t, "门扇嵌板_上" + tag, new Vector3(sign * 0.60f, 2.20f, 0.26f), new Vector3(0.76f, 1.00f, 0.04f), p.wineDark, false);
                Box(t, "门扇嵌板铜框上" + tag, new Vector3(sign * 0.60f, 2.72f, 0.27f), new Vector3(0.80f, 0.05f, 0.04f), p.brass, false);
                Box(t, "门扇嵌板铜框中" + tag, new Vector3(sign * 0.60f, 1.58f, 0.27f), new Vector3(0.80f, 0.05f, 0.04f), p.brass, false);
                Box(t, "门扇踢脚铜板" + tag, new Vector3(sign * 0.60f, 0.24f, 0.27f), new Vector3(0.98f, 0.26f, 0.035f), p.brassDark, false);
                var handle = Primitive(t, "门把手" + tag, PrimitiveType.Cylinder, new Vector3(sign * 0.13f, 1.34f, 0.30f), new Vector3(0.055f, 0.24f, 0.055f), p.brassBright, false);
                handle.transform.localRotation = Quaternion.identity;
                NeonSphere(t, "门把手珠" + tag, new Vector3(sign * 0.13f, 1.56f, 0.30f), 0.11f, p.brassBright);
                NeonSphere(t, "门把手珠下" + tag, new Vector3(sign * 0.13f, 1.12f, 0.30f), 0.09f, p.brass);
            }
            Box(t, "门缝铜线", new Vector3(0f, 1.56f, 0.26f), new Vector3(0.05f, 3.0f, 0.05f), p.brass, false);

            // 门头品牌灯牌（面向门厅内部：旋转 180°）
            Box(t, "门头底板", new Vector3(0f, 5.06f, 0.14f), new Vector3(6.2f, 1.30f, 0.12f), p.deepGreen, false);
            Box(t, "门头铜边上", new Vector3(0f, 5.74f, 0.19f), new Vector3(6.36f, 0.08f, 0.08f), p.brassBright, false);
            Box(t, "门头铜边下", new Vector3(0f, 4.38f, 0.19f), new Vector3(6.36f, 0.08f, 0.08f), p.brassBright, false);
            Box(t, "门头铜边左", new Vector3(-3.12f, 5.06f, 0.19f), new Vector3(0.08f, 1.38f, 0.08f), p.brass, false);
            Box(t, "门头铜边右", new Vector3(3.12f, 5.06f, 0.19f), new Vector3(0.08f, 1.38f, 0.08f), p.brass, false);
            WorldText(t, "门头品牌字", "亿万娃娃屋", new Vector3(0f, 5.18f, 0.23f), 0.56f, Hex("#F6E6C8"), new Vector2(5.8f, 0.9f), true, 180f);
            WorldText(t, "门头欢迎语", "欢迎光临", new Vector3(0f, 4.62f, 0.23f), 0.26f, Hex("#E4C47E"), new Vector2(5.8f, 0.42f), true, 180f);
            // 门头两侧暖光球灯（纯视觉）
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Primitive(t, "门头壁灯座" + sign, PrimitiveType.Cylinder, new Vector3(sign * 2.42f, 4.05f, 0.18f), new Vector3(0.30f, 0.04f, 0.30f), p.brass, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var g = Primitive(t, "门头暖灯" + sign, PrimitiveType.Sphere, new Vector3(sign * 2.42f, 4.22f, 0.24f), new Vector3(0.24f, 0.28f, 0.24f), p.warmGlass, false);
                NoShadow(g);
            }
        }

        // ============================================================================================
        //  黄铜框玻璃幕墙（黄铜框 + 三排低反光玻璃；玻璃不投影、不写深度）
        // ============================================================================================

        private static void BuildGlassPavilion(Transform parent, Palette p)
        {
            var pav = new GameObject("GlassPavilion").transform; pav.SetParent(parent, false);
            Transform t = pav;
            const float gz = GlassPlaneZ;
            // 整面低反光玻璃（一次成片，无横档/顶梁）：俯瞰抓取时镜头在玻璃外侧俯视，横梁/竖梃越少越不挡娃娃堆。
            var pane = Box(t, "玻璃幕墙", new Vector3(0f, 10.05f, gz), new Vector3(43.4f, 19.0f, 0.04f), p.glassFacade, false);
            NoShadow(pane);
            // 竖梃：只保留 ±9.8 及以外的黄铜立柱，且只做到 7.25m 高（带柱头）：
            // 第一人称出生视角里仍到画面顶部形成黄铜玻璃框；俯瞰抓取时柱顶落到画面底部 HUD 之下，不再横穿娃娃堆。
            float[] mullions = { -21.6f, -19.6f, -14.7f, -9.8f, 9.8f, 14.7f, 19.6f, 21.6f };
            for (int i = 0; i < mullions.Length; i++)
            {
                float x = mullions[i];
                Box(t, "黄铜竖梃" + i, new Vector3(x, 3.90f, gz - 0.07f), new Vector3(0.18f, 6.70f, 0.22f), p.brass, false);
                Box(t, "竖梃柱脚" + i, new Vector3(x, 0.64f, gz - 0.09f), new Vector3(0.28f, 0.18f, 0.32f), p.brassBright, false);
                Box(t, "竖梃柱头" + i, new Vector3(x, 7.24f, gz - 0.09f), new Vector3(0.28f, 0.14f, 0.32f), p.brassBright, false);
            }
            // 底部窗台（门厅侧）通长：墨绿石底 + 黄铜压条。
            Box(t, "幕墙底槛", new Vector3(0f, 0.26f, gz - 0.10f), new Vector3(43.8f, 0.52f, 0.26f), p.deepGreen, false);
            Box(t, "幕墙底槛铜线", new Vector3(0f, 0.55f, gz - 0.10f), new Vector3(43.8f, 0.08f, 0.34f), p.brass, false);
        }

        // ============================================================================================
        //  第一人称玩家（CharacterController + PlayerCamera + 简单手臂）
        // ============================================================================================

        private static FirstPersonPlayerController BuildPlayer(Transform parent, Palette p)
        {
            var go = new GameObject("Player"); go.transform.SetParent(parent, false);
            go.transform.position = PlayerSpawnPosition;
            go.transform.rotation = Quaternion.identity;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.32f; cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 40f; cc.stepOffset = 0.25f; cc.skinWidth = 0.025f; cc.minMoveDistance = 0f;
            var controller = go.AddComponent<FirstPersonPlayerController>();
            controller.consoleInteractPoint = ConsoleInteractPoint;
            controller.consoleInteractRadius = ConsoleInteractRadius;
            controller.startYaw = 0f;
            controller.startPitch = -3f;
            controller.manageCursor = true;
            controller.controlEnabledOnStart = false;

            // 第一人称相机：初始禁用（Lead 的 GameFlow 进入自由区时启用并禁用 Main Camera）。
            var camGo = new GameObject("PlayerCamera");
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0.06f);
            camGo.transform.localRotation = Quaternion.identity;
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("#070C0B");
            cam.fieldOfView = 68f; cam.nearClipPlane = 0.06f; cam.farClipPlane = 140f; cam.allowHDR = true;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            controller.playerCamera = cam;

            var arms = new GameObject("FirstPersonArms").transform;
            arms.SetParent(camGo.transform, false);
            arms.localPosition = Vector3.zero;
            arms.localRotation = Quaternion.identity;
            BuildFirstPersonArms(arms, p);
            controller.armRoot = arms;
            controller.rightArm = arms.Find("RightArm");
            controller.leftArm = arms.Find("LeftArm");
            camGo.SetActive(false);
            return controller;
        }

        private static void BuildFirstPersonArms(Transform arms, Palette p)
        {
            // 每组以手部为锚点：控制器在「休闲」（收小、移向两侧下角）与「近操控台扶摇杆/按钮」两种姿态间插值。
            // 右臂在右下、左臂在左下；只作第一人称可见的简化手臂，无碰撞、不投影。
            AddFirstPersonArm(arms, "RightArm", new Vector3(0.46f, -0.55f, 0.14f), new Vector3(0.23f, -0.265f, 0.60f), 1f, p);
            AddFirstPersonArm(arms, "LeftArm", new Vector3(-0.46f, -0.58f, 0.12f), new Vector3(-0.25f, -0.33f, 0.55f), -1f, p);
        }

        private static void AddFirstPersonArm(Transform arms, string groupName, Vector3 elbow, Vector3 hand, float side, Palette p)
        {
            Vector3 dir = hand - elbow;
            float len = dir.magnitude;
            Vector3 up = dir.normalized;
            var root = new GameObject(groupName).transform; root.SetParent(arms, false);
            root.localPosition = hand; root.localRotation = Quaternion.identity; root.localScale = Vector3.one;
            // 以下坐标相对手部锚点（休闲姿态下整组缩小/外移时，袖子向手部收拢，不把手臂拉得更靠中间）。
            var sleeve = Primitive(root, "衣袖", PrimitiveType.Capsule, (elbow + hand) * 0.5f - hand, new Vector3(0.105f, len * 0.40f, 0.105f), p.creamFabric, false);
            sleeve.transform.localRotation = Quaternion.FromToRotation(Vector3.up, up);
            NoShadow(sleeve);
            var cuff = Primitive(root, "袖口", PrimitiveType.Cylinder, Vector3.Lerp(elbow, hand, 0.84f) - hand, new Vector3(0.10f, 0.028f, 0.10f), p.brass, false);
            cuff.transform.localRotation = Quaternion.FromToRotation(Vector3.up, up);
            NoShadow(cuff);
            var wrist = Primitive(root, "手腕", PrimitiveType.Sphere, Vector3.Lerp(elbow, hand, 0.93f) - hand, new Vector3(0.085f, 0.085f, 0.10f), p.skin, false);
            NoShadow(wrist);
            var palm = Primitive(root, "手掌", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.12f, 0.09f, 0.145f), p.skin, false);
            NoShadow(palm);
            var fingers = Primitive(root, "手指", PrimitiveType.Sphere, new Vector3(-side * 0.005f, 0.012f, 0.078f), new Vector3(0.105f, 0.065f, 0.10f), p.skin, false);
            NoShadow(fingers);
            var thumb = Primitive(root, "拇指", PrimitiveType.Sphere, new Vector3(side * 0.052f, 0.026f, 0.018f), new Vector3(0.045f, 0.05f, 0.075f), p.skin, false);
            NoShadow(thumb);
        }

        // ============================================================================================
        //  玻璃前黄铜操控台（摇杆 + 大按钮 + 简化操作员）
        // ============================================================================================

        private static ConsoleOperatorController BuildConsole(Transform parent, Palette p, FirstPersonPlayerController player, CraneController crane)
        {
            var go = new GameObject("Console"); go.transform.SetParent(parent, false); go.transform.localPosition = ConsolePosition;
            Transform t = go.transform;

            // 台体（带碰撞，挡住玩家；x ±1.8，z ±0.475，高 1.1）
            Box(t, "操控台主体", new Vector3(0f, 0.55f, 0f), new Vector3(3.6f, 1.10f, 0.95f), p.panelGreen, true);
            // 操控台射灯：从门厅上方打向操控台，让俯瞰时操作员/摇杆/按钮在画面底部也清晰可读。
            var lampGo = new GameObject("操控台射灯"); lampGo.transform.SetParent(t, false);
            lampGo.transform.position = new Vector3(0f, 6.9f, -21.2f);
            lampGo.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.7f, -19.0f) - lampGo.transform.position, Vector3.up);
            var consoleLamp = lampGo.AddComponent<Light>();
            consoleLamp.type = LightType.Spot; consoleLamp.color = Hex("#FFD8AE"); consoleLamp.intensity = 42f; consoleLamp.range = 11f;
            consoleLamp.spotAngle = 54f; consoleLamp.innerSpotAngle = 30f; consoleLamp.shadows = LightShadows.None; consoleLamp.renderMode = LightRenderMode.ForcePixel;
            Box(t, "操控台底座", new Vector3(0f, 0.07f, 0f), new Vector3(3.72f, 0.14f, 1.0f), p.deepGreen, false);
            Box(t, "操控台铜沿", new Vector3(0f, 1.135f, 0f), new Vector3(3.74f, 0.07f, 1.04f), p.brass, false);

            // 前侧（朝入口）：酒红丝绒面板 + 黄铜框 + 铭牌「操控台」
            Box(t, "操控台丝绒面板", new Vector3(0f, 0.67f, -0.48f), new Vector3(2.5f, 0.58f, 0.05f), p.wineVelvet, false);
            Box(t, "面板铜框_上", new Vector3(0f, 0.99f, -0.50f), new Vector3(2.66f, 0.05f, 0.07f), p.brass, false);
            Box(t, "面板铜框_下", new Vector3(0f, 0.35f, -0.50f), new Vector3(2.66f, 0.05f, 0.07f), p.brass, false);
            Box(t, "面板铜框_左", new Vector3(-1.31f, 0.67f, -0.50f), new Vector3(0.05f, 0.68f, 0.07f), p.brass, false);
            Box(t, "面板铜框_右", new Vector3(1.31f, 0.67f, -0.50f), new Vector3(0.05f, 0.68f, 0.07f), p.brass, false);
            for (int sign = -1; sign <= 1; sign += 2)
                Box(t, "铜包角" + sign, new Vector3(sign * 1.72f, 0.55f, -0.47f), new Vector3(0.12f, 1.10f, 0.07f), p.brass, false);
            Box(t, "操控台铭牌", new Vector3(0f, 0.79f, -0.525f), new Vector3(1.35f, 0.34f, 0.03f), p.brassBright, false);
            WorldText(t, "铭牌文字", "操控台", new Vector3(0f, 0.80f, -0.55f), 0.30f, Hex("#12211D"), new Vector2(1.3f, 0.42f), true);
            WorldText(t, "面板小字", "摇杆 · 下爪", new Vector3(0f, 0.51f, -0.53f), 0.16f, Hex("#EADFC8"), new Vector2(1.8f, 0.3f));

            // 斜面操作台板
            RotatedPrimitive(t, "斜面操作台", PrimitiveType.Cube, new Vector3(0f, 1.175f, 0.02f), new Vector3(3.3f, 0.06f, 0.84f), p.deepGreen, 10f, 0f, 0f);

            // 摇杆（左）：黄铜底座 + 防尘套 + 球头
            Primitive(t, "摇杆底座", PrimitiveType.Cylinder, new Vector3(-0.58f, 1.215f, -0.02f), new Vector3(0.50f, 0.03f, 0.50f), p.brassBright, false);
            Primitive(t, "摇杆防尘套", PrimitiveType.Cylinder, new Vector3(-0.58f, 1.25f, -0.02f), new Vector3(0.24f, 0.06f, 0.24f), p.rubber, false);
            var joystick = new GameObject("摇杆").transform; joystick.SetParent(t, false); joystick.localPosition = new Vector3(-0.58f, 1.24f, -0.02f);
            Primitive(joystick, "摇杆杆身", PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0f), new Vector3(0.075f, 0.16f, 0.075f), p.rubber, false);
            Primitive(joystick, "摇杆铜箍", PrimitiveType.Cylinder, new Vector3(0f, 0.31f, 0f), new Vector3(0.15f, 0.025f, 0.15f), p.brass, false);
            Primitive(joystick, "摇杆球头", PrimitiveType.Sphere, new Vector3(0f, 0.40f, 0f), new Vector3(0.21f, 0.21f, 0.21f), p.wineGloss, false);

            // 大按钮（右）：黄铜外圈 + 深红按钮帽（按下变亮并下沉）
            Primitive(t, "按钮外圈", PrimitiveType.Cylinder, new Vector3(0.58f, 1.215f, -0.02f), new Vector3(0.56f, 0.035f, 0.56f), p.brassBright, false);
            Primitive(t, "按钮底座", PrimitiveType.Cylinder, new Vector3(0.58f, 1.245f, -0.02f), new Vector3(0.42f, 0.025f, 0.42f), p.brassDark, false);
            var buttonCap = Primitive(t, "大按钮", PrimitiveType.Cylinder, new Vector3(0.58f, 1.29f, -0.02f), new Vector3(0.34f, 0.035f, 0.34f), p.buttonRed, false);
            buttonCap.transform.localPosition = new Vector3(0.58f, 1.29f, -0.02f);

            // 台面中央：黄铜小仪表 + 铜绿指示灯
            Primitive(t, "台面圆表", PrimitiveType.Cylinder, new Vector3(0f, 1.215f, 0.04f), new Vector3(0.34f, 0.03f, 0.34f), p.brass, false);
            Primitive(t, "台面表盘", PrimitiveType.Cylinder, new Vector3(0f, 1.235f, 0.04f), new Vector3(0.26f, 0.02f, 0.26f), p.deepGreen, false);
            NeonSphere(t, "台面指示灯", new Vector3(0f, 1.26f, 0.04f), 0.09f, p.patinaGlow);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                NeonSphere(t, "台面暖灯" + sign, new Vector3(sign * 1.28f, 1.195f, -0.28f), 0.07f, p.warmGlow);
                Primitive(t, "台面铜钉" + sign, PrimitiveType.Cylinder, new Vector3(sign * 1.55f, 1.19f, 0.30f), new Vector3(0.10f, 0.02f, 0.10f), p.brassBright, false);
            }

            // 简化操作员：站在台后靠玻璃一侧（世界 (0,0,-18.52)），面向入口（本地 +Z）；仅抓取模式显示。
            var opRoot = new GameObject("OperatorRoot").transform; opRoot.SetParent(t, false);
            opRoot.localPosition = new Vector3(0f, 0f, OperatorStandPosition.z - ConsolePosition.z); // 0.68
            opRoot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var body = new GameObject("OperatorBody").transform; body.SetParent(opRoot, false);
            BuildOperator(body, p, out Transform joystickArm, out Transform buttonArm);

            var controller = go.AddComponent<ConsoleOperatorController>();
            controller.player = player; controller.crane = crane;
            controller.joystickPivot = joystick;
            controller.buttonCap = buttonCap.transform;
            controller.buttonRenderer = buttonCap.GetComponent<Renderer>();
            controller.buttonIdleMaterial = p.buttonRed;
            controller.buttonPressedMaterial = p.buttonRedPressed;
            controller.operatorRoot = opRoot;
            controller.operatorBody = body;
            controller.joystickArm = joystickArm;
            controller.buttonArm = buttonArm;
            opRoot.gameObject.SetActive(false);
            return controller;
        }

        private static void BuildOperator(Transform body, Palette p, out Transform joystickArm, out Transform buttonArm)
        {
            // 简化人形（面向本地 +Z，即入口方向）：深绿长裤 + 酒红马甲 + 奶油衬衫 + 领结 + 铜扣。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Primitive(body, sign > 0 ? "右腿" : "左腿", PrimitiveType.Cylinder, new Vector3(sign * 0.13f, 0.38f, 0f), new Vector3(0.17f, 0.38f, 0.17f), p.deepGreen, false);
                Primitive(body, sign > 0 ? "右鞋" : "左鞋", PrimitiveType.Cube, new Vector3(sign * 0.13f, 0.05f, 0.06f), new Vector3(0.20f, 0.10f, 0.32f), p.hair, false);
            }
            Primitive(body, "马甲躯干", PrimitiveType.Capsule, new Vector3(0f, 1.02f, 0f), new Vector3(0.54f, 0.40f, 0.44f), p.wineVelvet, false);
            Box(body, "衬衫前襟", new Vector3(0f, 1.08f, 0.205f), new Vector3(0.20f, 0.48f, 0.04f), p.creamFabric, false);
            NeonSphere(body, "马甲铜扣上", new Vector3(0f, 1.20f, 0.235f), 0.04f, p.brassBright);
            NeonSphere(body, "马甲铜扣下", new Vector3(0f, 1.02f, 0.235f), 0.04f, p.brassBright);
            Primitive(body, "衬衫领", PrimitiveType.Cylinder, new Vector3(0f, 1.405f, 0.01f), new Vector3(0.28f, 0.035f, 0.28f), p.creamFabric, false);
            Box(body, "领结左", new Vector3(-0.055f, 1.385f, 0.225f), new Vector3(0.09f, 0.06f, 0.035f), p.wineGloss, false);
            Box(body, "领结右", new Vector3(0.055f, 1.385f, 0.225f), new Vector3(0.09f, 0.06f, 0.035f), p.wineGloss, false);
            Primitive(body, "脖颈", PrimitiveType.Cylinder, new Vector3(0f, 1.455f, 0.02f), new Vector3(0.12f, 0.04f, 0.12f), p.skin, false);
            Primitive(body, "头", PrimitiveType.Sphere, new Vector3(0f, 1.62f, 0.03f), new Vector3(0.34f, 0.36f, 0.34f), p.skin, false);
            Primitive(body, "头发", PrimitiveType.Sphere, new Vector3(0f, 1.72f, -0.005f), new Vector3(0.36f, 0.22f, 0.36f), p.hair, false);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                NeonSphere(body, sign > 0 ? "右眼" : "左眼", new Vector3(sign * 0.065f, 1.64f, 0.185f), 0.04f, p.hair);
                Primitive(body, sign > 0 ? "右耳" : "左耳", PrimitiveType.Sphere, new Vector3(sign * 0.175f, 1.61f, 0.02f), new Vector3(0.08f, 0.10f, 0.08f), p.skin, false);
            }
            NeonSphere(body, "鼻尖", new Vector3(0f, 1.60f, 0.21f), 0.05f, p.skin);

            // 手臂：肩部枢轴 + 沿 -Y 的简化整臂（袖/袖口/前臂/手）；静止姿态由肩指向摇杆球头/按钮帽。
            Vector3 shoulderR = new Vector3(0.31f, 1.33f, 0.08f);
            Vector3 shoulderL = new Vector3(-0.31f, 1.33f, 0.08f);
            Vector3 handOnJoystick = new Vector3(0.58f, 1.56f, 0.70f);
            Vector3 handOnButton = new Vector3(-0.58f, 1.36f, 0.70f);
            joystickArm = BuildOperatorArm(body, "右臂摇杆", shoulderR, handOnJoystick, p);
            buttonArm = BuildOperatorArm(body, "左臂按钮", shoulderL, handOnButton, p);
        }

        private static Transform BuildOperatorArm(Transform body, string name, Vector3 shoulder, Vector3 handTarget, Palette p)
        {
            var pivot = new GameObject(name).transform; pivot.SetParent(body, false);
            pivot.localPosition = shoulder;
            Vector3 dir = handTarget - shoulder;
            pivot.localRotation = Quaternion.FromToRotation(Vector3.down, dir.normalized);
            Primitive(pivot, "上臂袖", PrimitiveType.Capsule, new Vector3(0f, -0.15f, 0f), new Vector3(0.15f, 0.17f, 0.15f), p.creamFabric, false);
            Primitive(pivot, "袖口", PrimitiveType.Cylinder, new Vector3(0f, -0.325f, 0f), new Vector3(0.135f, 0.025f, 0.135f), p.brass, false);
            Primitive(pivot, "前臂", PrimitiveType.Capsule, new Vector3(0f, -0.45f, 0f), new Vector3(0.105f, 0.15f, 0.105f), p.skin, false);
            Primitive(pivot, "手掌", PrimitiveType.Sphere, new Vector3(0f, -0.655f, 0f), new Vector3(0.14f, 0.14f, 0.15f), p.skin, false);
            return pivot;
        }

        // ============================================================================================
        //  后处理
        // ============================================================================================

        private static void BuildPostProcessing()
        {
            string path = "Assets/Settings/CatchDollPostProfile.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            // 重复重建时先清理旧 VolumeComponent，避免组件和子资产累积。
            foreach (var old in p.components.ToArray()) { p.components.Remove(old); Object.DestroyImmediate(old, true); }
            // Bloom：阈值 1.25 只让暖光灯罩/灯珠/金库金光/铜绿传送门起晕，娃娃本体受光低于阈值不被糊。
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.value = 1.25f; bloom.intensity.value = 0.38f; bloom.scatter.value = 0.60f;
            bloom.tint.value = new Color(1f, 0.96f, 0.90f, 1f);
            bloom.highQualityFiltering.value = true;
            // ACES：暖金/奶油更温润；曝光 +0.24、对比 +10、饱和 +2，夜景更沉一点，让开始页/标题卡更干净。
            var tone = p.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
            var color = p.Add<ColorAdjustments>(true); color.postExposure.value = 0.24f; color.contrast.value = 10f; color.saturation.value = 2f;
            var vig = p.Add<Vignette>(true); vig.intensity.value = 0.30f; vig.smoothness.value = 0.50f; vig.color.value = new Color(0.012f, 0.02f, 0.016f, 1f);
            foreach (var component in p.components) if (!AssetDatabase.Contains(component)) AssetDatabase.AddObjectToAsset(component, p);
            EditorUtility.SetDirty(p);
            var volume = new GameObject("亿万娃娃屋后处理").AddComponent<Volume>(); volume.isGlobal = true; volume.sharedProfile = p;
        }

        // ============================================================================================
        //  通用小工具
        // ============================================================================================

        /// <summary>世界空间文字；display=true 时用站酷快乐体（仅限字集中已有的字），否则用默认 Noto 正文；rotY=180 表示面向 +Z。</summary>
        private static void WorldText(Transform parent, string name, string text, Vector3 pos, float fontSize, Color color, Vector2 size, bool display = false, float rotY = 0f)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = display ? DisplayFont() : TMP_Settings.defaultFontAsset;
            tmp.text = text; tmp.fontSize = fontSize * 10f; tmp.color = TmpColor(color); tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = size; tmp.enableWordWrapping = false;
        }

        /// <summary>3D TMP 直接把颜色写进顶点色，线性工程里按 sRGB 原值写入会被当成线性而发白；这里转成线性，让屏幕色接近色板。</summary>
        private static Color TmpColor(Color sRGB) { return QualitySettings.activeColorSpace == ColorSpace.Linear ? sRGB.linear : sRGB; }

        private static TMP_FontAsset DisplayFont()
        {
            var font = Resources.Load<TMP_FontAsset>("Fonts/ZCOOLXiaoWei_SDF");
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        private static void NoShadow(GameObject go)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) { renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; }
        }

        private static GameObject NeonBox(Transform parent, string name, Vector3 p, Vector3 s, Material m)
        {
            var go = Primitive(parent, name, PrimitiveType.Cube, p, s, m, false);
            NoShadow(go);
            return go;
        }

        private static GameObject NeonSphere(Transform parent, string name, Vector3 p, float diameter, Material m)
        {
            var go = Primitive(parent, name, PrimitiveType.Sphere, p, Vector3.one * diameter, m, false);
            NoShadow(go);
            return go;
        }

        private static GameObject RotatedPrimitive(Transform parent, string name, PrimitiveType type, Vector3 p, Vector3 s, Material m, float rx, float ry, float rz)
        {
            var go = Primitive(parent, name, type, p, s, m, false);
            go.transform.localRotation = Quaternion.Euler(rx, ry, rz);
            return go;
        }

        private static GameObject Box(Transform parent, string name, Vector3 p, Vector3 s, Material m, bool collider) { return Primitive(parent, name, PrimitiveType.Cube, p, s, m, collider); }

        private static GameObject Primitive(Transform parent, string name, PrimitiveType type, Vector3 p, Vector3 s, Material m, bool collider)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent, false); go.transform.localPosition = p; go.transform.localScale = s; go.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
    }
}
