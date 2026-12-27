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
    /// 可爱简约·奶油草莓「亿万娃娃屋」主场景构建器。
    /// 布局（沿 z 轴，坐标与旧版完全一致）：入口门/门厅自由区（z -29.8..-18.0）→ 圆润奶油立柱玻璃幕墙（z=-18.04）→ 玻璃罩抓取区（娃娃堆/轨道/金库/后墙）。
    /// 原左前收货口位置改为传送门装置（物理收集区/挡板/娃娃堆/轨道高度完全不变）。
    /// 物理边界（承重地板/三面墙/前侧玻璃物理边界/收货口挡板）的尺寸、位置、碰撞体、对象名与旧版一致；
    /// 本版只换配色/造型/灯光/后处理：奶油白/浅粉墙、浅木地板、草莓粉/薄荷/天蓝/奶黄点缀，去掉暗色午夜与厚重黄铜/酒红/金色豪华感。
    /// 3D 文字统一用站酷快乐体 ZCOOLKuaiLe_SDF（缺字回退默认 Noto）。
    /// </summary>
    public static class GiantDollSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/MainGame.unity";
        private const string MatDir = "Assets/Materials/Generated";
        private const string MeshDir = "Assets/Meshes/Generated";   // 第一人称手部程序化网格资产（重建时原地更新）
        // 第一人称手部/袖口开启投影与接收阴影（评审要求：不要像贴上去的贴纸；自阴影同时承担腕口/袖口接触 AO）。
        // 只增加约 2×2 万三角形的阴影投射，不新增灯光/碰撞；若实测有自阴影瑕疵可改回 false（退回 NoShadow + 折影环）。
        private const bool HandCastShadows = true;

        // 供 Lead/测试引用的关键坐标（世界坐标；+Z 朝金库/玻璃）。
        // 门厅（进门到娃娃机之间）加宽到与娃娃机同宽略宽：内空 x∈[-21.5, 21.5]（43m；娃娃机内空 x∈[-21,21] 为 42m，每侧宽 0.5m）；
        // 门厅侧墙中心 ±21.8（厚 0.6 → 内表面 ±21.5），旧 ±16.3 侧墙已移除；入口门/门洞/门扇/暖光/雨棚/地毯/吊灯/陈列柜/接收装置/玩家出生点/操控台/门交互点保持原位。
        public const float FoyerHalfWidth = 21.5f;
        public const float FoyerSideWallX = 21.8f;   // 门厅侧墙中心（内表面 = FoyerHalfWidth）
        public const float FoyerCeiling = 7.4f;
        public const float EntranceWallZ = -29.8f;   // 入口墙内表面
        public const float GlassPlaneZ = -18.04f;    // 玻璃幕墙所在平面（原前侧物理边界外表面 z=-18）
        public static readonly Vector3 PlayerSpawnPosition = new Vector3(0f, 0.05f, -27.5f);
        public static readonly Vector3 ConsolePosition = new Vector3(0f, 0f, -19.2f);
        public static readonly Vector3 ConsoleInteractPoint = new Vector3(0f, 0f, -20f);
        public const float ConsoleInteractRadius = 2.4f;
        public static readonly Vector3 OperatorStandPosition = new Vector3(0f, 0f, -18.52f);
        public static readonly Vector3 PortalPosition = GiantDollRoom.ChuteCenter;

        // 奶油草莓文字色（均用 KuaiLe 显示）；与 UI 色板对齐：深草莓 #C43A50、可可 #4B3630。
        private const string BerryHex = "#C43A50";
        private const string CocoaTextHex = "#4B3630";
        private const string CameraBgHex = "#FFE9E6";

        // 入口门洞尺寸（世界坐标）：双开门闭合时正好盖住门洞；打开后露出门洞内 z=-30.12 的「门外暖光」。
        // 门洞视觉开口在入口墙（碰撞体仍为整面墙盒、不可穿过）；左右边界 1.15 略窄于门扇外缘 1.17，避免门缝漏光。
        private const float GateHalfWidth = 1.15f;
        private const float GateTop = 3.06f;          // 与门扇顶（1.56+3.0/2）一致

        [MenuItem("CatchDoll/重建真实抓取主场景")]
        public static void BuildMainScene()
        {
            // 清场重建前，先纯读取当前打开场景里 Main Camera 的 OrbitCameraController 机位字段与 Camera 基础项：
            // 重建后用捕获值写回新 Main Camera（初始 transform 由 overview 字段按运行时同一公式计算），避免覆盖用户在 Inspector 手调的机位。
            // 当前场景没有 Main Camera 时（首次建场景/空场景）使用默认常量。
            MainCameraPreset cameraPreset = CaptureExistingCameraPreset();

            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(MeshDir);
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Settings");
            Directory.CreateDirectory("Assets/Resources");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Palette p = BuildMaterials();

            // 明亮柔和的环境光：奶油暖底 + 淡蓝天空。环境光压低到「主光主导明暗」，避免整屋发白、对比发灰。
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#6E7D8C");
            RenderSettings.ambientEquatorColor = Hex("#948680");
            RenderSettings.ambientGroundColor = Hex("#7C6A5A");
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

            // 观察窗/俯瞰相机：机位沿用重建前捕获的 Main Camera 设置（当前场景没有 Main Camera 时为默认常量）；
            // AudioListener 放在独立对象，避免与第一人称相机冲突。
            var listenerGo = new GameObject("AudioListener");
            listenerGo.AddComponent<AudioListener>();
            var cameraGo = new GameObject("Main Camera"); cameraGo.tag = "MainCamera";
            var cam = cameraGo.AddComponent<Camera>();
            var data = cameraGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var orbit = cameraGo.AddComponent<OrbitCameraController>(); orbit.crane = crane;
            // 写入保留的 8 个机位字段 + FOV/near/far/clear/背景/HDR，并按 overview 字段计算初始 transform（见 ApplyCameraPreset）。
            ApplyCameraPreset(cameraPreset, orbit, cam, cameraGo.transform);

            var bootstrap = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            bootstrap.dollRoom = room; bootstrap.craneController = crane; bootstrap.cameraController = orbit;
            bootstrap.firstPersonPlayer = player; bootstrap.consoleOperator = consoleOperator; bootstrap.portalVisual = portal;
            if (freeArea == null) Debug.LogWarning("门厅 FreeArea 构建异常");

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            // 公司名/产品名关系到 PlayerPrefs 存档路径，保持原值不改。
            PlayerSettings.companyName = "Plush Reserve"; PlayerSettings.productName = "亿万娃娃屋";
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true; PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            AssetDatabase.SaveAssets();
            Debug.Log("场景已重建（可爱简约·奶油草莓·亿万娃娃屋），需物理与画面验收：" + ScenePath
                + (cameraPreset.captured
                    ? "；已沿用重建前 Main Camera 设置：overviewFocus=" + cameraPreset.overviewFocus
                        + " yaw=" + cameraPreset.overviewYaw + " pitch=" + cameraPreset.overviewPitch + " distance=" + cameraPreset.overviewDistance
                        + " clawFollow=" + cameraPreset.clawFollowPitch + "/" + cameraPreset.clawFollowDistance
                        + " topDown=" + cameraPreset.topDownPitch + "/" + cameraPreset.topDownDistance
                        + " FOV=" + cameraPreset.fieldOfView + " near/far=" + cameraPreset.nearClipPlane + "/" + cameraPreset.farClipPlane
                    : "；当前场景没有 Main Camera，机位使用默认常量"));
        }

        // ============================================================================================
        //  Main Camera 机位/相机设置保留：重建前捕获当前场景里的自定义值，重建后写回新 Main Camera。
        //  字段是权威（用户改的是 OrbitCameraController 的字段值），不从旧 Camera.transform 反推；
        //  初始 transform 由 overview 字段按运行时同一公式计算。
        // ============================================================================================

        /// <summary>
        /// 重建前捕获的 Main Camera 设置：OrbitCameraController 的 8 个机位字段 + Camera 基础项。
        /// 默认值取自 OrbitCameraController 的 static 常量与构建器原本写死的相机参数（首次建场景/无 Main Camera 时使用）。
        /// </summary>
        private struct MainCameraPreset
        {
            public bool captured;                 // 当前场景里确实找到了 Main Camera（日志/区分默认用）
            public Vector3 overviewFocus;
            public float overviewYaw, overviewPitch, overviewDistance;
            public float clawFollowPitch, clawFollowDistance;
            public float topDownPitch, topDownDistance;
            public float fieldOfView, nearClipPlane, farClipPlane;
            public CameraClearFlags clearFlags;
            public Color backgroundColor;
            public bool allowHdr;

            public static MainCameraPreset Defaults()
            {
                return new MainCameraPreset
                {
                    captured = false,
                    overviewFocus = OrbitCameraController.OverviewFocus,
                    overviewYaw = OrbitCameraController.OverviewYaw,
                    overviewPitch = OrbitCameraController.OverviewPitch,
                    overviewDistance = OrbitCameraController.OverviewDistance,
                    clawFollowPitch = OrbitCameraController.ClawFollowPitch,
                    clawFollowDistance = OrbitCameraController.ClawFollowDistance,
                    topDownPitch = OrbitCameraController.TopDownPitch,
                    topDownDistance = OrbitCameraController.TopDownDistance,
                    fieldOfView = 46f,
                    nearClipPlane = 0.15f,
                    farClipPlane = 160f,
                    clearFlags = CameraClearFlags.SolidColor,
                    backgroundColor = Hex(CameraBgHex),
                    allowHdr = true,
                };
            }
        }

        /// <summary>
        /// 纯读取（不改场景）：查找当前打开场景里的 Main Camera，捕获其 OrbitCameraController 的 8 个机位字段与 Camera 基础项。
        /// 找不到 Main Camera 时返回 MainCameraPreset.Defaults()。先扫激活场景的根物体；没有时再在当前已加载场景里按组件兜底查找。
        /// </summary>
        private static MainCameraPreset CaptureExistingCameraPreset()
        {
            MainCameraPreset preset = MainCameraPreset.Defaults();
            OrbitCameraController orbit = null;
            Camera cam = null;

            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (active.IsValid())
            {
                foreach (var root in active.GetRootGameObjects())
                {
                    if (root == null) continue;
                    var rootOrbit = root.GetComponent<OrbitCameraController>();
                    var rootCamera = root.GetComponent<Camera>();
                    if (root.name != "Main Camera" && rootOrbit == null) continue;
                    if (rootOrbit == null && rootCamera == null) continue;
                    orbit = rootOrbit;
                    cam = rootCamera;
                    break;
                }
            }
            if (orbit == null && cam == null)
            {
                // 激活场景里找不到（例如 Main Camera 被改名/移动，或从别的场景调用）：在当前已加载场景里按组件再找一次。
                orbit = Object.FindObjectOfType<OrbitCameraController>();
                if (orbit != null) cam = orbit.GetComponent<Camera>();
                else
                {
                    foreach (var candidate in Object.FindObjectsOfType<Camera>())
                    {
                        if (candidate != null && candidate.gameObject.name == "Main Camera") { cam = candidate; break; }
                    }
                }
            }
            if (orbit == null && cam == null) return preset;

            preset.captured = true;
            if (orbit != null)
            {
                preset.overviewFocus = orbit.overviewFocus;
                preset.overviewYaw = orbit.overviewYaw;
                preset.overviewPitch = orbit.overviewPitch;
                preset.overviewDistance = orbit.overviewDistance;
                preset.clawFollowPitch = orbit.clawFollowPitch;
                preset.clawFollowDistance = orbit.clawFollowDistance;
                preset.topDownPitch = orbit.topDownPitch;
                preset.topDownDistance = orbit.topDownDistance;
            }
            if (cam != null)
            {
                preset.fieldOfView = cam.fieldOfView;
                preset.nearClipPlane = cam.nearClipPlane;
                preset.farClipPlane = cam.farClipPlane;
                preset.clearFlags = cam.clearFlags;
                preset.backgroundColor = cam.backgroundColor;
                preset.allowHdr = cam.allowHDR;
            }
            return preset;
        }

        /// <summary>
        /// 把捕获（或默认）的机位字段/相机设置写入新建的 Main Camera，并按 overview 字段计算初始 transform
        /// （与 OrbitCameraController 的 Overview 机位公式一致：focus - Euler(pitch,yaw,0)*forward*distance，y 下限 2.8）。
        /// </summary>
        private static void ApplyCameraPreset(MainCameraPreset preset, OrbitCameraController orbit, Camera cam, Transform cameraTransform)
        {
            orbit.overviewFocus = preset.overviewFocus;
            orbit.overviewYaw = preset.overviewYaw;
            orbit.overviewPitch = preset.overviewPitch;
            orbit.overviewDistance = preset.overviewDistance;
            orbit.clawFollowPitch = preset.clawFollowPitch;
            orbit.clawFollowDistance = preset.clawFollowDistance;
            orbit.topDownPitch = preset.topDownPitch;
            orbit.topDownDistance = preset.topDownDistance;

            cam.fieldOfView = preset.fieldOfView;
            cam.nearClipPlane = preset.nearClipPlane;
            cam.farClipPlane = preset.farClipPlane;
            cam.clearFlags = preset.clearFlags;
            cam.backgroundColor = preset.backgroundColor;
            cam.allowHDR = preset.allowHdr;

            Vector3 focus = preset.overviewFocus;
            Quaternion rot = Quaternion.Euler(preset.overviewPitch, preset.overviewYaw, 0f);
            Vector3 pos = focus - rot * Vector3.forward * preset.overviewDistance;
            pos.y = Mathf.Max(2.8f, pos.y);
            cameraTransform.position = pos;
            cameraTransform.rotation = Quaternion.LookRotation(focus - pos, Vector3.up);
        }

        // ============================================================================================
        //  材质（奶油草莓色板：奶油白 #FFF8EE / 浅粉 #FFE1E8 / 草莓粉 #F58FA2 / 薄荷 #A9E3CF / 天蓝 #A9D8F2 / 奶黄 #FFE39B / 蜜桃 #FFC9AE / 淡紫 #CFB9EE / 可可 #A77E63）
        // ============================================================================================

        private sealed class Palette
        {
            // 地面/墙面
            public Material floorHall, floorFoyer, floorSeam, wallCream, wallPink, wallPinkDeep, wainscot, rug, rugBorder;
            // 柔和点缀
            public Material white, cream, cloud, pink, pinkSoft, pinkDeep, mint, mintDeep, sky, butter, peach, lavender, cocoa, cocoaDark, woodLight, strawberry, leaf;
            // 自发光
            public Material glowWarm, glowButter, glowCream, glowPink, glowMint, vaultGlowMat, buttonIdle, buttonPressed, starGlow, outsideGlow;
            // 角色/机械
            public Material skin, hair, sleeve, apron, cheek, clawMetal, clawPink;
            // 第一人称手部（奶油软手套 + 草莓粉罗纹袖口 + 哑光蝴蝶结 + 手背绣章 + 同色布片缝线 + 袖口折影）：
            // 第二版去塑料：手套/袖口/衣袖降高光提粗糙度、袖口改暖奶白；蝴蝶结改哑光草莓粉；去掉粉甲/粉垫。
            public Material glove, gloveShade, stitch, ribShade, bow, bowDeep, handSleeve;
            // 玻璃/光柱
            public Material glassFacade, glassCase, beamOuter, beamMid, beamInner;
        }

        private static Palette BuildMaterials()
        {
            var p = new Palette();
            // 地面/墙面：浅木地板、奶油白墙、浅粉墙（色值与 ui-gacha 奶油草莓 UI 色板对齐；木地板略压深以免高光下发白）
            p.floorHall = Lit("Cream_HallFloor", "#ECD2B2", 0f, 0.30f);
            p.floorFoyer = Lit("Cream_FoyerFloor", "#F0D8B8", 0f, 0.34f);
            p.floorSeam = Lit("Cream_FloorSeam", "#D8BC9C", 0f, 0.22f);
            p.wallCream = Lit("Cream_WallCream", "#FFF7EE", 0f, 0.16f);
            p.wallPink = Lit("Cream_WallPink", "#FFE9E6", 0f, 0.16f);
            p.wallPinkDeep = Lit("Cream_WallPinkDeep", "#FFD7D4", 0f, 0.20f);
            p.wainscot = Lit("Cream_Wainscot", "#EDD2B3", 0f, 0.30f);
            p.rug = Lit("Cream_Rug", "#FFD3D8", 0f, 0.06f);
            p.rugBorder = Lit("Cream_RugBorder", "#FFFCF8", 0f, 0.10f);
            // 柔和点缀
            p.white = Lit("Cream_White", "#FFFCF8", 0f, 0.38f);
            p.cream = Lit("Cream_Cream", "#FFF7EE", 0f, 0.22f);
            p.cloud = Lit("Cream_Cloud", "#DDF2FD", 0f, 0.45f);
            p.pink = Lit("Cream_Pink", "#FF8FA0", 0f, 0.46f);
            p.pinkSoft = Lit("Cream_PinkSoft", "#FFD3D8", 0f, 0.38f);
            p.pinkDeep = Lit("Cream_PinkDeep", "#F25D6E", 0f, 0.72f);
            p.mint = Lit("Cream_Mint", "#86DCC8", 0f, 0.42f);
            p.mintDeep = Lit("Cream_MintDeep", "#6BCBB7", 0f, 0.42f);
            p.sky = Lit("Cream_Sky", "#9AD8F5", 0f, 0.42f);
            p.butter = Lit("Cream_Butter", "#FFE08A", 0f, 0.46f);
            p.peach = Lit("Cream_Peach", "#FFB48A", 0f, 0.42f);
            p.lavender = Lit("Cream_Lavender", "#CDBCEF", 0f, 0.42f);
            p.cocoa = Lit("Cream_Cocoa", "#B59275", 0f, 0.30f);
            p.cocoaDark = Lit("Cream_CocoaDark", "#4B3630", 0f, 0.34f);
            p.woodLight = Lit("Cream_WoodLight", "#EBCBA4", 0f, 0.34f);
            p.strawberry = Lit("Cream_Strawberry", "#F25D6E", 0f, 0.62f);
            p.leaf = Lit("Cream_Leaf", "#7FD3B8", 0f, 0.40f);
            // 自发光：柔和暖白/奶黄/奶油汤圆灯，Bloom 阈值上调后只给灯罩/星点/灯珠起晕
            p.glowWarm = Lit("Cream_GlowWarm", "#FFF3DF", 0f, 0.50f, 1.10f);
            p.glowButter = Lit("Cream_GlowButter", "#FFE08A", 0f, 0.40f, 1.90f);
            p.glowCream = Lit("Cream_GlowCream", "#FFF9EE", 0f, 0.40f, 1.50f);
            p.glowPink = Lit("Cream_GlowPink", "#FFC6CE", 0f, 0.40f, 1.15f);
            p.glowMint = Lit("Cream_GlowMint", "#9AEDD9", 0f, 0.40f, 1.10f);
            p.vaultGlowMat = Lit("Cream_VaultGlow", "#FFF2CC", 0f, 0.30f, 1.35f);
            p.buttonIdle = Lit("Cream_Button", "#F25D6E", 0.05f, 0.55f, 0.12f);
            p.buttonPressed = Lit("Cream_ButtonPressed", "#FF8FA0", 0.05f, 0.60f, 1.00f);
            p.starGlow = Lit("Cream_Star", "#FFE08A", 0f, 0.40f, 1.70f);
            // 门外暖光：门洞里被门扇挡住的奶黄/奶油发光面，开门后露出。
            p.outsideGlow = Lit("Cream_OutsideGlow", "#FFE3A6", 0f, 0.25f, 1.90f);
            // 角色/机械
            p.skin = Lit("Cream_Skin", "#FFD9C4", 0f, 0.38f);
            p.hair = Lit("Cream_Hair", "#8C7169", 0f, 0.34f);
            p.sleeve = Lit("Cream_Sleeve", "#FFF9F0", 0f, 0.14f);
            p.apron = Lit("Cream_Apron", "#F25D6E", 0f, 0.32f);
            p.cheek = Lit("Cream_Cheek", "#FF9AAB", 0f, 0.30f);
            p.clawMetal = Lit("Cream_ClawMetal", "#D9ECF7", 0.25f, 0.50f);
            p.clawPink = Lit("Cream_ClawPink", "#FF8FA0", 0.05f, 0.50f);
            // 第一人称手部（奶油草莓风·第二版）：暖奶白软手套（低高光、柔雾感）+ 掌纹/指尖同色缝线 + 暖粉绣章缝线 + 袖口折影
            p.glove = Lit("Cream_Glove", "#FFEDE1", 0f, 0.30f);
            p.gloveShade = Lit("Cream_GloveShade", "#F3D4C1", 0f, 0.20f);   // 掌纹/指节纹/指尖缝线：更浅更柔（浅凹/AO 感，不像深棕划痕）
            p.stitch = Lit("Cream_Stitch", "#E2A094", 0f, 0.22f);
            p.ribShade = Lit("Cream_RibShade", "#E07586", 0f, 0.26f);   // 袖口折影/接触阴影层次（AO 近似）
            p.bow = Lit("Cream_BowPink", "#FF96A4", 0f, 0.26f);          // 蝴蝶结：哑光草莓粉缎带（不再亮塑料）
            p.bowDeep = Lit("Cream_BowDeep", "#EC7F90", 0f, 0.32f);      // 结心束带/深一度粉
            p.handSleeve = Lit("Cream_HandSleeve", "#F7E6D8", 0f, 0.08f); // 第一人称衣袖：暖奶白布（降亮度，不抢「操控台」牌匾）
            // 玻璃/光柱（自定义 URP Unlit 着色器）
            p.glassFacade = Glass("Cream_GlassFacade", "#E7F5F2", 0.075f, 0.55f, 0.22f, 0.32f, 0.14f);
            p.glassCase = Glass("Cream_GlassCase", "#EAF7F4", 0.09f, 0.65f, 0.26f, 0.36f, 0.14f);
            p.beamOuter = Beam("Cream_BeamOuter", "#FFB6C4", 0.26f, 1.35f, 0.20f);
            p.beamMid = Beam("Cream_BeamMid", "#9AEDD9", 0.32f, 1.80f, 0.25f);
            p.beamInner = Beam("Cream_BeamInner", "#FFF0C0", 0.46f, 2.20f, 0.28f);

            // 运行时资源：娃娃高形态光环（PlushDoll 通过 Resources.Load("DollAura") 获取）；旧资源 PlushFabric/CardFoil 保留。
            EnsureShaderMaterial("CatchDoll/PlushFabric", "Assets/Resources/PlushFabric.mat");
            EnsureShaderMaterial("CatchDoll/UIHoloFoil", "Assets/Resources/CardFoil.mat");
            var aura = EnsureShaderMaterial("CatchDoll/BoutiqueGlow", "Assets/Resources/DollAura.mat");
            aura.SetColor("_Tint", Color.white);
            aura.SetFloat("_Intensity", 1.2f);
            aura.SetFloat("_UseVertexColor", 1f);
            aura.SetFloat("_UvFade", 0f);
            aura.SetFloat("_UvFadePower", 1f);
            aura.SetFloat("_BottomFade", 0f);
            aura.SetFloat("_Flicker", 0.10f);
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
            mat.SetColor("_Sheen", Hex("#FFFDF8")); mat.SetFloat("_Streak", streak); mat.SetFloat("_Glow", glow);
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
        //  抓取区壳体（原物理边界/尺寸/位置/对象名不变；只换奶油草莓配色与圆润饰条）
        // ============================================================================================

        private static void BuildRoomShell(Transform root, Palette p)
        {
            // 物理边界：地板/后墙/左右围墙/前侧玻璃物理边界保持原位置与尺寸，碰撞体不变。
            Box(root, "承重地板", new Vector3(0, -0.5f, 0), new Vector3(44, 1, 36), p.floorHall, true);
            Box(root, "展厅后墙", new Vector3(0, 11, 17.5f), new Vector3(44, 22, 1), p.wallCream, true);
            Box(root, "左侧围墙", new Vector3(-21.5f, 6, 0), new Vector3(1, 12, 36), p.wallCream, true);
            Box(root, "右侧围墙", new Vector3(21.5f, 6, 0), new Vector3(1, 12, 36), p.wallCream, true);
            // 前侧观察窗：保留物理边界，不用整块透明盒子覆盖画面。
            var front = Box(root, "前侧玻璃物理边界", new Vector3(0, 10, -17.5f), new Vector3(44, 20, 1), p.wallCream, true);
            front.GetComponent<Renderer>().enabled = false;
            // 内侧窗台（装饰，位于玻璃内侧，旧名沿用）：奶白台 + 圆润粉边。
            Box(root, "前侧观察窗基座", new Vector3(0, 0.4f, -17.15f), new Vector3(43, 0.8f, 0.32f), p.white, false);
            var innerRail = Primitive(root, "前侧细铜边", PrimitiveType.Cylinder, new Vector3(0, 0.86f, -17.15f), new Vector3(0.18f, 21.5f, 0.32f), p.pink, false);
            innerRail.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            // 地板嵌缝：浅木色细线，代替旧暗铜线。
            for (int x = -18; x <= 18; x += 6)
                Box(root, "地板嵌缝_X" + x, new Vector3(x, 0.005f, 0), new Vector3(0.045f, 0.012f, 34), p.floorSeam, false);
            for (int z = -12; z <= 12; z += 6)
                Box(root, "地板嵌缝_Z" + z, new Vector3(0, 0.005f, z), new Vector3(42, 0.012f, 0.045f), p.floorSeam, false);

            // 两侧：奶白/粉/薄荷细线、草莓牛奶条纹软帘、圆润小壁灯、结构柱与龙门侧轨（位置尺寸沿用旧版）。
            float[] curtainStarts = { -12.6f, -4.1f, 4.4f };
            float[] sconceZ = { -6.1f, 2.4f };
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(root, "侧墙上沿铜线" + sign, new Vector3(sign * 20.9f, 11.2f, 0f), new Vector3(0.07f, 0.14f, 33.5f), p.white, false);
                Box(root, "侧墙底部铜线" + sign, new Vector3(sign * 20.93f, 0.55f, 0f), new Vector3(0.06f, 0.10f, 33f), p.pink, false);
                Box(root, "侧墙腰线" + sign, new Vector3(sign * 20.90f, 4.5f, 0f), new Vector3(0.06f, 0.07f, 33f), p.white, false);
                // 草莓牛奶条纹软帘：每幅 6 条折叠，粉/奶油交替（去掉酒红幕布）。
                for (int c = 0; c < curtainStarts.Length; c++)
                    for (int f = 0; f < 6; f++)
                    {
                        float foldZ = curtainStarts[c] + 0.37f + f * 0.74f;
                        float xOff = sign * (20.86f + (f % 2 == 0 ? 0.035f : -0.035f));
                        Box(root, "侧墙丝绒幕布" + sign + "_" + c + "_" + f, new Vector3(xOff, 6.35f, foldZ), new Vector3(0.16f, 8.3f, 0.74f), f % 2 == 0 ? p.pinkSoft : p.cream, false);
                    }
                var rod = Primitive(root, "幕布铜杆" + sign, PrimitiveType.Cylinder, new Vector3(sign * 20.80f, 10.56f, -1.9f), new Vector3(0.09f, 11.3f, 0.09f), p.white, false);
                rod.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                NeonSphere(root, "幕布杆端珠L" + sign, new Vector3(sign * 20.80f, 10.56f, -13.2f), 0.18f, p.pink);
                NeonSphere(root, "幕布杆端珠R" + sign, new Vector3(sign * 20.80f, 10.56f, 9.4f), 0.18f, p.pink);
                // 侧墙小壁灯：奶白圆罩 + 草莓粉铜托（纯视觉，灯光预算留给柜顶射灯/吊灯）。
                for (int s = 0; s < sconceZ.Length; s++)
                {
                    float z = sconceZ[s];
                    Box(root, "侧墙壁灯底座" + sign + "_" + s, new Vector3(sign * 20.93f, 5.0f, z), new Vector3(0.12f, 0.5f, 0.24f), p.pinkSoft, false);
                    var arm = Primitive(root, "侧墙壁灯臂" + sign + "_" + s, PrimitiveType.Cylinder, new Vector3(sign * 20.76f, 5.05f, z), new Vector3(0.06f, 0.17f, 0.06f), p.white, false);
                    arm.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    Primitive(root, "侧墙壁灯铜托" + sign + "_" + s, PrimitiveType.Cylinder, new Vector3(sign * 20.60f, 5.08f, z), new Vector3(0.26f, 0.03f, 0.26f), p.pink, false);
                    var globe = Primitive(root, "侧墙壁灯乳白罩" + sign + "_" + s, PrimitiveType.Sphere, new Vector3(sign * 20.58f, 5.26f, z), new Vector3(0.28f, 0.34f, 0.28f), p.glowWarm, false);
                    NoShadow(globe);
                }
                // 小云朵挂饰（简约蓝白云朵，贴在条纹帘/侧墙上方）。
                Cloud(root, "侧墙云朵" + sign, new Vector3(sign * 20.72f, 8.3f, -1.0f), 1.7f, p.cloud, sign > 0 ? 90f : -90f);
                for (int z = -16; z <= 16; z += 32)
                {
                    // 左前柱原在 z=-16：收货口贴住左墙/前玻璃后，该柱会穿过收货口左挡板/铜框并凸入内部；
                    // 仅把左前柱（结构柱/柱脚/柱头）沿左墙后移到 z=-6.6（在收货口后沿 -9.1 之后 2.1m），对象名仍沿用 -1-16 保持兼容。
                    float columnZ = (sign < 0 && z == -16) ? -6.6f : z;
                    Box(root, "结构柱" + sign + z, new Vector3(sign * 20.6f, 9.8f, columnZ), new Vector3(0.65f, 19.6f, 0.65f), p.white, false);
                    Box(root, "柱脚镶边" + sign + z, new Vector3(sign * 20.6f, 1.2f, columnZ), new Vector3(0.72f, 0.06f, 0.72f), p.pink, false);
                    Box(root, "柱头镶边" + sign + z, new Vector3(sign * 20.6f, 18.4f, columnZ), new Vector3(0.74f, 0.10f, 0.74f), p.pink, false);
                    if (z > 0)
                    {
                        Box(root, "立柱铜饰条" + sign, new Vector3(sign * 20.27f, 10.4f, 15.64f), new Vector3(0.06f, 16.0f, 0.07f), p.pinkSoft, false);
                        NeonSphere(root, "立柱顶暖灯" + sign, new Vector3(sign * 20.27f, 11.6f, 15.72f), 0.16f, p.glowButter);
                    }
                }
                Box(root, "龙门侧轨" + sign, new Vector3(sign * 20.3f, 19.6f, 0f), new Vector3(0.6f, 0.55f, 34f), p.sky, false);
            }
        }

        private static void BuildVault(Transform parent, GiantDollRoom room, Palette p)
        {
            var root = new GameObject("目标金库").transform; root.SetParent(parent, false); root.localPosition = new Vector3(0, 0, 16.6f);
            // 金库内衬：滑门打开后露出整面柔奶黄（关闭时被门扇挡住）。
            NeonBox(root, "金库内衬金光", new Vector3(0f, 6.2f, 0.34f), new Vector3(12.3f, 12.05f, 0.06f), p.vaultGlowMat);

            // 金库框保持原有尺寸和位置，材质改为奶油白 + 浅粉暖边。
            Box(root, "金库顶框", new Vector3(0, 13, 0), new Vector3(14.6f, 0.7f, 0.5f), p.white, false);
            Box(root, "金库左框", new Vector3(-6.65f, 6.5f, 0), new Vector3(0.7f, 13f, 0.5f), p.white, false);
            Box(root, "金库右框", new Vector3(6.65f, 6.5f, 0), new Vector3(0.7f, 13f, 0.5f), p.white, false);
            NeonBox(root, "金库暖边左", new Vector3(-6.65f, 6.3f, -0.29f), new Vector3(0.06f, 12.3f, 0.06f), p.glowPink);
            NeonBox(root, "金库暖边右", new Vector3(6.65f, 6.3f, -0.29f), new Vector3(0.06f, 12.3f, 0.06f), p.glowPink);
            NeonBox(root, "金库暖边上", new Vector3(0f, 12.58f, -0.29f), new Vector3(13.2f, 0.07f, 0.06f), p.glowPink);

            // 门扇：位置/尺寸必须保持 GiantDollRoom.ApplyVaultPose 的滑门行程（±3.1 → ±8.8）；换成奶油草莓粉。
            room.vaultDoorLeft = Box(root, "左侧门扇", new Vector3(-3.1f, 6.2f, -0.08f), new Vector3(6.1f, 12.2f, 0.35f), p.pinkSoft, false).transform;
            room.vaultDoorRight = Box(root, "右侧门扇", new Vector3(3.1f, 6.2f, -0.08f), new Vector3(6.1f, 12.2f, 0.35f), p.pinkSoft, false).transform;
            Box(root, "门缝铜线", new Vector3(0, 6.2f, -0.3f), new Vector3(0.05f, 12f, 0.06f), p.white, false);

            // 品牌灯牌：奶白底板 + 草莓粉圆润边框 + 两排奶黄灯珠 + 站酷快乐体「亿万娃娃屋」。
            Box(root, "招牌底板", new Vector3(0f, 11.06f, -0.42f), new Vector3(12.4f, 2.30f, 0.16f), p.white, false);
            Box(root, "招牌金边_上", new Vector3(0f, 12.24f, -0.50f), new Vector3(12.6f, 0.10f, 0.12f), p.pink, false);
            Box(root, "招牌金边_下", new Vector3(0f, 9.88f, -0.50f), new Vector3(12.6f, 0.10f, 0.12f), p.pink, false);
            Box(root, "招牌铜边_左", new Vector3(-6.24f, 11.06f, -0.50f), new Vector3(0.10f, 2.44f, 0.12f), p.pink, false);
            Box(root, "招牌铜边_右", new Vector3(6.24f, 11.06f, -0.50f), new Vector3(0.10f, 2.44f, 0.12f), p.pink, false);
            for (int row = 0; row < 2; row++)
            {
                float y = row == 0 ? 12.02f : 10.10f;
                for (int i = 0; i < 11; i++)
                    NeonSphere(root, "招牌灯珠" + (row == 0 ? "上" : "下") + i, new Vector3(-5.0f + i * 1.0f, y, -0.56f), 0.13f, p.glowButter);
            }
            WorldText(root, "招牌主标题", "亿万娃娃屋", new Vector3(0f, 11.06f, -0.54f), 1.55f, Hex(BerryHex), new Vector2(11.6f, 1.8f), true);

            // 目标文字紧贴锁轮上方，整体高于娃娃堆背沿的屏幕投影，避免被堆顶挡住。
            WorldText(root, "目标前缀", "逃离目标", new Vector3(0, 9.44f, -0.36f), 0.40f, Hex(CocoaTextHex), new Vector2(8, 0.7f), true);
            WorldText(root, "目标金额", "¥100,000,000", new Vector3(0, 8.80f, -0.36f), 0.94f, Hex(BerryHex), new Vector2(12.2f, 1.3f), true);

            // 锁轮：薄荷绿圆盘 + 奶白轮辐 + 草莓粉轮毂 + 奶黄轮灯 + 中心小草莓。
            var disc = Primitive(root, "金库锁轮", PrimitiveType.Cylinder, new Vector3(0, 7.35f, -0.45f), new Vector3(2.1f, 0.08f, 2.1f), p.mint, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 3; i++)
                RotatedPrimitive(root, "锁轮辐条" + i, PrimitiveType.Cube, new Vector3(0, 7.35f, -0.565f), new Vector3(1.9f, 0.12f, 0.07f), p.white, 0f, 0f, i * 60f);
            var hub = Primitive(root, "锁轮轮毂", PrimitiveType.Cylinder, new Vector3(0, 7.35f, -0.6f), new Vector3(0.82f, 0.08f, 0.82f), p.pink, false);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                NeonSphere(root, "锁轮灯" + i, new Vector3(Mathf.Cos(a) * 0.78f, 7.35f + Mathf.Sin(a) * 0.78f, -0.56f), 0.15f, p.glowButter);
            }
            Strawberry(root, "锁轮草莓", new Vector3(0f, 7.35f, -0.71f), 0.5f, p);

            // 金库暖光：GiantDollRoom 会在开门时把 intensity 从 1.5 提到 5；只定初始 1.5、奶白暖色、范围与位置。
            var glow = new GameObject("金库暖光").AddComponent<Light>();
            glow.transform.SetParent(root, false);
            glow.transform.localPosition = new Vector3(0, 9.0f, -2.0f);
            glow.type = LightType.Point; glow.range = 16f; glow.intensity = 1.5f; glow.color = Hex("#FFEBCB");
            glow.shadows = LightShadows.None; glow.renderMode = LightRenderMode.ForcePixel;
            room.vaultGlowLight = glow;
        }

        private static void BuildChute(Transform parent, Palette p)
        {
            var root = new GameObject("实际收货口").transform; root.SetParent(parent, false); root.position = GiantDollRoom.ChuteCenter;
            float w = GiantDollRoom.ChuteWidth, d = GiantDollRoom.ChuteDepth, h = GiantDollRoom.ChuteRimHeight;
            Box(root, "收货底板", new Vector3(0, 0.06f, 0), new Vector3(w - 0.4f, 0.12f, d - 0.4f), p.mint, false);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                // 四面挡板保持原尺寸/位置与碰撞体：收货口尺寸、位置与物理边界不变。
                Box(root, "挡板Z" + sign, new Vector3(0, h / 2f, sign * d / 2f), new Vector3(w + 0.4f, h, 0.4f), p.mint, true);
                Box(root, "挡板X" + sign, new Vector3(sign * w / 2f, h / 2f, 0), new Vector3(0.4f, h, d + 0.4f), p.mint, true);
                Box(root, "铜框Z" + sign, new Vector3(0, h + 0.05f, sign * d / 2f), new Vector3(w + 0.5f, 0.1f, 0.5f), p.pink, false);
                Box(root, "铜框X" + sign, new Vector3(sign * w / 2f, h + 0.05f, 0), new Vector3(0.5f, 0.1f, d + 0.5f), p.pink, false);
                // 口沿奶黄细线。
                NeonBox(root, "内沿光带" + sign, new Vector3(0, h - 0.15f, sign * (d / 2f - 0.22f)), new Vector3(w - 0.4f, 0.045f, 0.045f), p.glowButter);
                NeonBox(root, "内沿侧灯" + sign, new Vector3(sign * (w / 2f - 0.22f), h - 0.15f, 0), new Vector3(0.045f, 0.045f, d - 0.4f), p.glowButter);
            }
            // 入仓灯牌：两立柱落在后挡板上，牌面悬在挡板后上方，不占收货口内部空间，全部无碰撞体。
            var signRoot = new GameObject("入仓灯牌").transform; signRoot.SetParent(root, false);
            signRoot.localPosition = new Vector3(0f, 4.25f, d / 2f + 0.32f);
            Box(signRoot, "入仓牌底板", Vector3.zero, new Vector3(4.5f, 1.55f, 0.16f), p.white, false);
            NeonBox(signRoot, "入仓牌铜边左", new Vector3(-2.2f, 0f, -0.11f), new Vector3(0.08f, 1.5f, 0.06f), p.pink);
            NeonBox(signRoot, "入仓牌铜边右", new Vector3(2.2f, 0f, -0.11f), new Vector3(0.08f, 1.5f, 0.06f), p.pink);
            NeonBox(signRoot, "入仓牌铜边上", new Vector3(0f, 0.775f, -0.11f), new Vector3(4.47f, 0.08f, 0.06f), p.butter);
            NeonBox(signRoot, "入仓牌铜边下", new Vector3(0f, -0.775f, -0.11f), new Vector3(4.47f, 0.08f, 0.06f), p.butter);
            WorldText(signRoot, "入仓标识", "珍品入仓", new Vector3(0f, 0.02f, -0.13f), 0.72f, Hex(BerryHex), new Vector2(4.2f, 0.9f), true);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(root, "出口牌立柱" + sign, new Vector3(sign * 1.75f, 3.03f, d / 2f + 0.16f), new Vector3(0.11f, 0.88f, 0.11f), p.white, false);
                NeonSphere(signRoot, "入仓牌暖灯" + sign, new Vector3(sign * 2.36f, 0.35f, -0.02f), 0.14f, p.glowButter);
            }
        }

        /// <summary>后墙：奶油色圆点灯牌 + 粉/薄荷饰线（去暗色霓虹与金色）。位置沿用旧版，避免默认视角遮挡。</summary>
        private static void BuildBackWallShow(Transform root, Palette p)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(root, "后墙立柱饰条" + sign, new Vector3(sign * 19.4f, 11f, 16.9f), new Vector3(0.22f, 21f, 0.14f), p.pinkSoft, false);
                Box(root, "后墙铜线" + sign, new Vector3(sign * 9.4f, 10.4f, 16.86f), new Vector3(0.07f, 19.4f, 0.07f), p.pink, false);
                Box(root, "后墙铜线外" + sign, new Vector3(sign * 15.9f, 10.4f, 16.86f), new Vector3(0.07f, 19.4f, 0.07f), p.mint, false);
                NeonBox(root, "后墙底部暖线" + sign, new Vector3(sign * 14.6f, 0.55f, 16.88f), new Vector3(13.6f, 0.06f, 0.06f), p.glowButter);
            }
            Box(root, "后墙高位铜线", new Vector3(0f, 20.6f, 16.80f), new Vector3(41f, 0.08f, 0.08f), p.pinkSoft, false);

            // 圆点灯牌：草莓粉圈 + 奶白盘 + 一圈奶黄灯珠 + 站酷快乐体短词「抓空 / 一亿」。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float cx = sign * 12.35f, cy = 8.8f;
                RotatedPrimitive(root, "圆点灯牌外圈" + sign, PrimitiveType.Cylinder, new Vector3(cx, cy, 16.90f), new Vector3(3.36f, 0.04f, 3.36f), p.pink, 90f, 0f, 0f);
                RotatedPrimitive(root, "圆点灯牌盘面" + sign, PrimitiveType.Cylinder, new Vector3(cx, cy, 16.85f), new Vector3(3.0f, 0.03f, 3.0f), p.white, 90f, 0f, 0f);
                for (int i = 0; i < 10; i++)
                {
                    float a = (i * 36f + 18f) * Mathf.Deg2Rad;
                    NeonSphere(root, "圆点灯牌灯珠" + sign + "_" + i, new Vector3(cx + Mathf.Cos(a) * 1.34f, cy + Mathf.Sin(a) * 1.34f, 16.77f), 0.15f, p.glowButter);
                }
                WorldText(root, "圆点灯牌字" + sign, sign < 0 ? "抓空" : "一亿", new Vector3(cx, cy, 16.75f), 0.78f, Hex(BerryHex), new Vector2(2.6f, 1.2f), true);
            }
        }

        /// <summary>悬挂星点：奶白细吊线 + 奶油黄星星 + 暖白星芯，落在画面上缘两侧，不挡娃娃堆。</summary>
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
                var wire = Box(root, "星点吊线" + i, new Vector3(pos.x, (22f + pos.y) * 0.5f, pos.z), new Vector3(0.035f, 22f - pos.y, 0.035f), p.white, false);
                NoShadow(wire);
                var star = new GameObject("悬挂星点" + i); star.transform.SetParent(root, false); star.transform.localPosition = pos;
                NoShadow(RotatedPrimitive(star.transform, "星芒A", PrimitiveType.Cube, Vector3.zero, new Vector3(len, 0.085f, 0.055f), p.starGlow, 0f, 0f, 45f));
                NoShadow(RotatedPrimitive(star.transform, "星芒B", PrimitiveType.Cube, Vector3.zero, new Vector3(0.085f, len, 0.055f), p.starGlow, 0f, 0f, 45f));
                NeonSphere(star.transform, "星芯", Vector3.zero, len * 0.3f, p.glowCream);
            }
        }

        // ============================================================================================
        //  灯光（明亮暖白主光 + 柔和天空补光，低对比、软阴影；对象名沿用旧版）
        // ============================================================================================

        private static void BuildHallLights(Transform root, Palette p)
        {
            // 暖白主光：方向光，明亮但不过曝（主光 0.62 + 压低的环境光 → 有明暗层次、奶油墙不发白）；天空补光抬暗部。
            var sun = new GameObject("暖色主光").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 0.62f; sun.color = Hex("#FFF4E4");
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.46f; sun.shadowBias = 0.05f;
            sun.transform.rotation = Quaternion.Euler(50f, -32f, 0f);
            var fill = new GameObject("青灰补光").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.24f; fill.color = Hex("#D9EAFF");
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(26f, 150f, 0f);

            // 抓取区柔光：两盏暖白柜灯 + 一盏前厅补光 + 两盏顶部柔光射灯（全部无阴影，控制附加灯数量）。
            PointLight(root, "暖柜灯_左", new Vector3(-12.0f, 12.5f, 3.0f), Hex("#FFF1E2"), 11f, 30f);
            PointLight(root, "暖柜灯_右", new Vector3(12.0f, 12.5f, 5.0f), Hex("#FFF4EA"), 10f, 30f);
            PointLight(root, "抓取区补光", new Vector3(0f, 9.5f, -5.5f), Hex("#FFF7F0"), 7f, 24f);
            SpotLight(root, "暖色射灯_左", new Vector3(-10.5f, 20.8f, 5.5f), new Vector3(-2.5f, 1.5f, 2.0f), Hex("#FFF7EC"), 34f, 34f, 58f, 34f);
            SpotLight(root, "暖色射灯_右", new Vector3(10.5f, 20.8f, 5.5f), new Vector3(2.5f, 1.5f, 2.0f), Hex("#FFF7EC"), 34f, 34f, 58f, 34f);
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
            // 玩具感抓爪：粉蓝金属 + 草莓粉机身 + 奶黄饰带 + 奶白爪尖；物理爪仍由运行时受力装配。
            crane.metalMaterial = p.clawMetal; crane.darkMaterial = p.clawPink; crane.accentMaterial = p.butter; crane.tipMaterial = p.white;
            // 用户确认只去掉「最长的横梁」：`移动横梁` 不再生成可见长条（主结构/饰带/灯带），只保留空 Transform 引用（SyncCarriage 照常写坐标，CraneController 不空引用）。
            var bridge = new GameObject("移动横梁").transform; bridge.SetParent(craneGo.transform, false); crane.bridgeTransform = bridge;
            // 恢复夹爪挂着的「小长方体」：`轨道电动小车` 可见车体（机身/金边/散热格栅/编号 01/车灯 L、R），可爱配色不变。
            var trolley = new GameObject("轨道电动小车").transform; trolley.SetParent(craneGo.transform, false); crane.trolleyTransform = trolley;
            Box(trolley, "小车机身", Vector3.zero, new Vector3(2.2f, 0.65f, 1.5f), p.pinkSoft, false);
            Box(trolley, "小车金边", new Vector3(0, 0.27f, 0), new Vector3(2.24f, 0.07f, 1.54f), p.white, false);
            Box(trolley, "小车散热格栅", new Vector3(0, -0.1f, -0.76f), new Vector3(1.5f, 0.28f, 0.04f), p.mintDeep, false);
            WorldText(trolley, "小车编号", "01", new Vector3(0, 0.12f, -0.80f), 0.22f, Hex(CocoaTextHex), new Vector2(1.2f, 0.4f), true);
            NeonSphere(trolley, "小车车灯L", new Vector3(-0.82f, 0.05f, -0.80f), 0.15f, p.glowButter);
            NeonSphere(trolley, "小车车灯R", new Vector3(0.82f, 0.05f, -0.80f), 0.15f, p.glowButter);
            // 卷扬钢索挂在小车下方：静止夹爪 (9,16.6,0) → 索头 17.2；top = RailY-0.7 = 18.9（小车底部附近）→ 中点 18.05、半长 0.85。
            // 运行时 SyncCarriage 每帧按实际位置接管（top 见 CraneController）；保存态与静止位一致，避免场景里吊索停在原点。
            var cable = Primitive(craneGo.transform, "卷扬钢索", PrimitiveType.Cylinder, new Vector3(9f, 18.05f, 0f), new Vector3(0.06f, 0.85f, 0.06f), p.white, false);
            crane.cableTransform = cable.transform;
            return crane;
        }

        // ============================================================================================
        //  传送门（原左前收货口位置，物理收集区不动；柔粉/薄荷/奶黄光柱、圆点刻度、星点光尘）
        // ============================================================================================

        private static PortalVisualController BuildPortal(Transform parent, Palette p, CraneController crane)
        {
            var go = new GameObject("Portal"); go.transform.SetParent(parent, false); go.transform.localPosition = GiantDollRoom.ChuteCenter;
            var portal = go.AddComponent<PortalVisualController>();
            Transform t = go.transform;

            // 外圈草莓粉圆环（24 段，压在收货口铜框上方 y≈2.76）
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f; float deg = i * 15f;
                var seg = RotatedPrimitive(t, "传送环_黄铜" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * 3.22f, 2.76f, Mathf.Sin(a) * 3.22f), new Vector3(0.74f, 0.18f, 0.36f), p.pink, 0f, -(90f + deg), 0f);
                NoShadow(seg);
            }
            // 内圈薄荷绿（20 段）
            for (int i = 0; i < 20; i++)
            {
                float a = i * Mathf.PI * 2f / 20f; float deg = i * 18f;
                var seg = RotatedPrimitive(t, "传送环_铜绿" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * 2.66f, 2.67f, Mathf.Sin(a) * 2.66f), new Vector3(0.62f, 0.12f, 0.56f), p.mint, 0f, -(90f + deg), 0f);
                NoShadow(seg);
            }
            // 自发光细环（32 段，柔粉）
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI * 2f / 32f; float deg = i * 11.25f;
                var seg = RotatedPrimitive(t, "传送环_光" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(a) * 3.02f, 2.87f, Mathf.Sin(a) * 3.02f), new Vector3(0.48f, 0.045f, 0.10f), p.glowPink, 0f, -(90f + deg), 0f);
                NoShadow(seg);
            }

            // 旋转刻度：外圈 24 颗奶黄/奶白小圆点（每 3 颗一颗大奶黄星点）+ 内圈 12 颗柔粉小点，旋转时可见。
            var tickRoot = new GameObject("旋转刻度").transform; tickRoot.SetParent(t, false); tickRoot.localPosition = new Vector3(0f, 2.94f, 0f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                bool major = i % 3 == 0;
                float r = major ? 2.96f : 2.84f;
                NeonSphere(tickRoot, "外刻度" + i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), major ? 0.30f : 0.16f, major ? p.glowButter : p.white);
            }
            var tickInner = new GameObject("内旋转刻度").transform; tickInner.SetParent(t, false); tickInner.localPosition = new Vector3(0f, 2.88f, 0f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f + 0.26f;
                NeonSphere(tickInner, "内刻度" + i, new Vector3(Mathf.Cos(a) * 2.46f, 0f, Mathf.Sin(a) * 2.46f), 0.15f, i % 2 == 0 ? p.pinkSoft : p.white);
            }
            portal.tickRing = tickRoot;
            portal.tickRingInner = tickInner;

            // 光柱：三层叠加圆柱（外柔内亮），柔粉/薄荷/奶油黄；无碰撞、不投影。
            var beamRoot = new GameObject("光柱").transform; beamRoot.SetParent(t, false); beamRoot.localPosition = Vector3.zero;
            AddBeamCylinder(beamRoot, "光柱_外", 8.0f, 3.20f, 5.60f, p.beamOuter);
            AddBeamCylinder(beamRoot, "光柱_中", 7.8f, 1.80f, 5.20f, p.beamMid);
            AddBeamCylinder(beamRoot, "光柱_芯", 7.6f, 0.80f, 4.90f, p.beamInner);
            portal.beamRoot = beamRoot;

            // 传送门点光源（柔粉，脉冲时转奶黄）
            var lightGo = new GameObject("传送门光源"); lightGo.transform.SetParent(t, false); lightGo.transform.localPosition = new Vector3(0f, 4.8f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point; light.color = Hex("#FFD9E6"); light.intensity = 4.5f; light.range = 12f;
            light.shadows = LightShadows.None; light.renderMode = LightRenderMode.ForcePixel;
            portal.portalLight = light;
            portal.baseLightIntensity = 4.5f;
            portal.pulseLightBoost = 6.5f;
            portal.lightBaseColor = new Color(1f, 0.82f, 0.90f, 1f);
            portal.lightPulseColor = new Color(1f, 0.95f, 0.76f, 1f);
            portal.waveCoolColor = new Color(1f, 0.72f, 0.84f, 1f);
            portal.waveWarmColor = new Color(1f, 0.92f, 0.66f, 1f);

            // 上升光尘（运行时由 PortalVisualController 驱动上升/绕行/循环）：柔粉与奶黄交替。
            var moteRoot = new GameObject("光尘").transform; moteRoot.SetParent(t, false);
            var motes = new Transform[16];
            for (int i = 0; i < motes.Length; i++)
            {
                float a = i * 2.399f;
                float r = 2.1f + (i % 5) * 0.17f;
                float y = 3.0f + (i % 4) * 0.85f;
                float dia = 0.10f + (i % 3) * 0.03f;
                var mote = NeonSphere(moteRoot, "光尘" + i, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), dia, i % 2 == 0 ? p.glowPink : p.glowButter);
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
        //  门厅自由区（浅粉墙 + 浅木地板 + 粉/奶白软装 + 云朵灯 + 陈列柜 + 接收装置 + 入口门）
        // ============================================================================================

        private static Transform BuildFreeArea(Transform parent, Palette p)
        {
            var free = new GameObject("FreeArea").transform; free.SetParent(parent, false);
            Transform t = free;

            // 走行面与围合（全部带碰撞）：顶面 y=0；门厅内空现为 x∈[-21.5,21.5]（43m，比娃娃机内空 x±21.0 每侧宽 0.5m），z∈[-29.8,-18.0]；
            // 旧 ±16.3 侧墙已移除，门厅不再比娃娃机窄、不挡机器前侧与收货口；出口由原前侧玻璃物理边界挡住。
            Box(t, "门厅木地板", new Vector3(0f, -0.25f, -24.2f), new Vector3((FoyerHalfWidth + 0.5f) * 2f, 0.5f, 12.4f), p.floorFoyer, true);
            Box(t, "门厅左墙", new Vector3(-FoyerSideWallX, 3.7f, -24.2f), new Vector3(0.6f, 7.4f, 12.4f), p.wallPink, true);
            Box(t, "门厅右墙", new Vector3(FoyerSideWallX, 3.7f, -24.2f), new Vector3(0.6f, 7.4f, 12.4f), p.wallPink, true);
            // 入口墙：碰撞盒仍是整面墙（对象名保留、不可穿过），但渲染改为围绕门洞的三段墙；墙随门厅加宽（半宽 = 侧墙中心+0.5 = 22.3 → 44.6m）。
            // 门洞 x∈[-GateHalfWidth, GateHalfWidth]、y∈[0, GateTop] 被关闭的双开门扇盖住；打开后露出门洞内 z=-30.12 的「门外暖光」（门/门洞位置不变）。
            float entranceWallHalf = FoyerSideWallX + 0.5f;
            var entranceWall = Box(t, "入口墙", new Vector3(0f, 3.7f, -30.1f), new Vector3(entranceWallHalf * 2f, 7.4f, 0.6f), p.wallPink, true);
            var entranceWallRenderer = entranceWall.GetComponent<Renderer>();
            if (entranceWallRenderer != null) entranceWallRenderer.enabled = false;
            float wallSideWidth = entranceWallHalf - GateHalfWidth;
            Box(t, "入口墙段_左", new Vector3(-GateHalfWidth - wallSideWidth * 0.5f, 3.7f, -30.1f), new Vector3(wallSideWidth, 7.4f, 0.6f), p.wallPink, false);
            Box(t, "入口墙段_右", new Vector3(GateHalfWidth + wallSideWidth * 0.5f, 3.7f, -30.1f), new Vector3(wallSideWidth, 7.4f, 0.6f), p.wallPink, false);
            Box(t, "入口墙段_上", new Vector3(0f, (GateTop + 7.4f) * 0.5f, -30.1f), new Vector3(GateHalfWidth * 2f, 7.4f - GateTop, 0.6f), p.wallPink, false);

            // 木地板拼缝 + 中央草莓牛奶色地毯（无碰撞，纯视觉）。拼缝随 44m 宽地板扩到 x=±20.4。
            for (int i = -6; i <= 6; i++)
                Box(t, "木地板拼缝" + i, new Vector3(i * 3.4f, 0.008f, -24.2f), new Vector3(0.035f, 0.012f, 12.2f), p.floorSeam, false);
            Box(t, "门厅地毯", new Vector3(0f, 0.012f, -24.6f), new Vector3(5.4f, 0.02f, 9.8f), p.rug, false);
            Box(t, "地毯铜边_左", new Vector3(-2.76f, 0.024f, -24.6f), new Vector3(0.10f, 0.012f, 9.9f), p.rugBorder, false);
            Box(t, "地毯铜边_右", new Vector3(2.76f, 0.024f, -24.6f), new Vector3(0.10f, 0.012f, 9.9f), p.rugBorder, false);
            Box(t, "地毯铜边_前", new Vector3(0f, 0.024f, -29.49f), new Vector3(5.4f, 0.012f, 0.10f), p.rugBorder, false);
            Box(t, "地毯铜边_后", new Vector3(0f, 0.024f, -19.71f), new Vector3(5.4f, 0.012f, 0.10f), p.rugBorder, false);
            // 地毯上点缀几颗奶油白小圆点（简约可爱）。
            for (int ix = -1; ix <= 1; ix++)
                for (int iz = 0; iz < 3; iz++)
                {
                    var dot = Primitive(t, "地毯圆点_" + ix + "_" + iz, PrimitiveType.Sphere, new Vector3(ix * 1.45f, 0.034f, -27.4f + iz * 2.9f + (ix == 0 ? 1.45f : 0f)), new Vector3(0.34f, 0.03f, 0.34f), p.cream, false);
                    NoShadow(dot);
                }

            // 侧墙护墙板/浅粉壁板/奶白壁柱：x 从旧内表面 16.0 外移到新内表面 21.5（相对内表面的偏移量不变）；z 位置与尺寸不变。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float innerX = FoyerHalfWidth;
                Box(t, "门厅护墙板" + sign, new Vector3(sign * (innerX - 0.03f), 0.60f, -24.2f), new Vector3(0.06f, 1.2f, 12.2f), p.wainscot, false);
                Box(t, "门厅护墙铜线" + sign, new Vector3(sign * (innerX - 0.07f), 1.24f, -24.2f), new Vector3(0.08f, 0.06f, 12.3f), p.white, false);
                for (int i = 0; i < 3; i++)
                {
                    float z = -27.5f + i * 3.6f;
                    Box(t, "门厅丝绒壁板" + sign + "_" + i, new Vector3(sign * (innerX - 0.04f), 3.25f, z), new Vector3(0.06f, 3.5f, 2.6f), p.wallPinkDeep, false);
                    Box(t, "门厅壁板铜框上" + sign + "_" + i, new Vector3(sign * (innerX - 0.10f), 5.02f, z), new Vector3(0.05f, 0.05f, 2.72f), p.white, false);
                    Box(t, "门厅壁板铜框下" + sign + "_" + i, new Vector3(sign * (innerX - 0.10f), 1.48f, z), new Vector3(0.05f, 0.05f, 2.72f), p.white, false);
                }
                for (int i = 0; i < 4; i++)
                {
                    float z = -29.4f + i * 3.75f;
                    Box(t, "门厅黄铜壁柱" + sign + "_" + i, new Vector3(sign * (innerX - 0.07f), 3.7f, z), new Vector3(0.14f, 7.3f, 0.14f), p.white, false);
                }
            }

            // 入口墙内表面装饰（门两侧）：护墙板/铜线在门洞处断开（门打开后门洞底部无遮挡）；随 43m 门厅加宽（半宽 21.5）；原对象名保留为左段，另加右段。
            float wallTrimWidth = FoyerHalfWidth - GateHalfWidth;
            Box(t, "入口墙护墙板", new Vector3(-GateHalfWidth - wallTrimWidth * 0.5f, 0.60f, -29.78f), new Vector3(wallTrimWidth, 1.2f, 0.06f), p.wainscot, false);
            Box(t, "入口墙护墙板_右", new Vector3(GateHalfWidth + wallTrimWidth * 0.5f, 0.60f, -29.78f), new Vector3(wallTrimWidth, 1.2f, 0.06f), p.wainscot, false);
            Box(t, "入口墙护墙铜线", new Vector3(-GateHalfWidth - wallTrimWidth * 0.5f, 1.24f, -29.74f), new Vector3(wallTrimWidth, 0.06f, 0.08f), p.white, false);
            Box(t, "入口墙护墙铜线_右", new Vector3(GateHalfWidth + wallTrimWidth * 0.5f, 1.24f, -29.74f), new Vector3(wallTrimWidth, 0.06f, 0.08f), p.white, false);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                // 入口墙壁板循环扩到 3 块（±6.2 / ±11.8 / ±17.4），覆盖加宽后的 44.6m 入口墙。
                for (int i = 0; i < 3; i++)
                {
                    float x = sign * (6.2f + i * 5.6f);
                    Box(t, "入口墙丝绒壁板" + sign + "_" + i, new Vector3(x, 3.45f, -29.77f), new Vector3(4.4f, 3.6f, 0.06f), p.wallPinkDeep, false);
                    Box(t, "入口墙壁板铜框上" + sign + "_" + i, new Vector3(x, 5.26f, -29.72f), new Vector3(4.5f, 0.05f, 0.05f), p.white, false);
                    Box(t, "入口墙壁板铜框下" + sign + "_" + i, new Vector3(x, 1.64f, -29.72f), new Vector3(4.5f, 0.05f, 0.05f), p.white, false);
                }
                Box(t, "入口墙黄铜饰条" + sign, new Vector3(sign * 3.4f, 4.2f, -29.74f), new Vector3(0.10f, 5.9f, 0.08f), p.white, false);
                // 饰条外：旧位于 16.0-0.9=15.1 → 新内表面 21.5-0.9=20.6。
                Box(t, "入口墙黄铜饰条外" + sign, new Vector3(sign * (FoyerHalfWidth - 0.9f), 4.2f, -29.74f), new Vector3(0.10f, 5.9f, 0.08f), p.white, false);
            }
            // 入口墙云朵挂饰（淡蓝白云朵，呼应 Candy 小屋氛围；简约两朵）。
            Cloud(t, "入口墙云朵_左", new Vector3(-5.2f, 4.72f, -29.72f), 1.0f, p.cloud, 180f);
            Cloud(t, "入口墙云朵_右", new Vector3(5.2f, 4.72f, -29.72f), 1.0f, p.cloud, 180f);

            // 门厅上方保持开敞（不做整片玻璃顶棚/铜梁）：俯瞰抓取时这些梁会横在镜头与娃娃堆之间。
            // 只在两侧墙顶与入口墙顶加奶油粉压顶，并在入口门内侧做一小片薄荷框玻璃雨棚。
            for (int sign = -1; sign <= 1; sign += 2)
                Box(t, "门厅墙顶铜檐" + sign, new Vector3(sign * (FoyerHalfWidth + 0.02f), 7.42f, -24.2f), new Vector3(0.42f, 0.12f, 12.5f), p.pinkSoft, false);
            Box(t, "入口墙顶铜檐", new Vector3(0f, 7.42f, -29.87f), new Vector3((FoyerHalfWidth + 0.2f) * 2f, 0.12f, 0.42f), p.pinkSoft, false);
            var awning = Box(t, "入口玻璃雨棚", new Vector3(0f, 6.52f, -29.15f), new Vector3(5.2f, 0.04f, 1.35f), p.glassFacade, false);
            NoShadow(awning);
            Box(t, "雨棚铜梁_前", new Vector3(0f, 6.47f, -28.50f), new Vector3(5.36f, 0.12f, 0.12f), p.mint, false);
            Box(t, "雨棚铜梁_左", new Vector3(-2.62f, 6.47f, -29.15f), new Vector3(0.12f, 0.12f, 1.38f), p.mint, false);
            Box(t, "雨棚铜梁_右", new Vector3(2.62f, 6.47f, -29.15f), new Vector3(0.12f, 0.12f, 1.38f), p.mint, false);
            Box(t, "雨棚铜梁_后", new Vector3(0f, 6.47f, -29.78f), new Vector3(5.36f, 0.12f, 0.12f), p.white, false);

            // 四盏奶油圆球吊灯（奶白细吊线 + 草莓粉灯座 + 奶白灯罩）
            BuildPendantLamp(t, "吊灯_左前", -8.2f, -25.0f, p);
            BuildPendantLamp(t, "吊灯_右前", 8.2f, -25.0f, p);
            BuildPendantLamp(t, "吊灯_左后", -8.2f, -20.4f, p);
            BuildPendantLamp(t, "吊灯_右后", 8.2f, -20.4f, p);

            // 两侧云朵壁灯（奶白/浅粉/淡蓝云团 + 小点光源）：整体外移到新门厅侧墙内表面 21.5（保持旧 16.0 内表面的偏移量）。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float innerX = FoyerHalfWidth;
                Box(t, "门厅壁灯底座" + sign, new Vector3(sign * (innerX - 0.07f), 3.95f, -26.3f), new Vector3(0.12f, 0.46f, 0.24f), p.pinkSoft, false);
                var arm = Primitive(t, "门厅壁灯臂" + sign, PrimitiveType.Cylinder, new Vector3(sign * (innerX - 0.20f), 4.0f, -26.3f), new Vector3(0.06f, 0.10f, 0.06f), p.white, false);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Primitive(t, "门厅壁灯铜托" + sign, PrimitiveType.Cylinder, new Vector3(sign * (innerX - 0.34f), 4.02f, -26.3f), new Vector3(0.26f, 0.03f, 0.26f), p.pink, false);
                // 云朵灯罩：主团（沿用旧对象名）+ 三团小云朵（新增），柔光奶白。
                var globe = Primitive(t, "门厅壁灯乳白罩" + sign, PrimitiveType.Sphere, new Vector3(sign * (innerX - 0.37f), 4.2f, -26.3f), new Vector3(0.38f, 0.36f, 0.44f), p.glowCream, false);
                NoShadow(globe);
                NoShadow(Primitive(t, "云朵灯团A" + sign, PrimitiveType.Sphere, new Vector3(sign * (innerX - 0.36f), 4.33f, -26.54f), new Vector3(0.26f, 0.24f, 0.26f), p.glowCream, false));
                NoShadow(Primitive(t, "云朵灯团B" + sign, PrimitiveType.Sphere, new Vector3(sign * (innerX - 0.36f), 4.33f, -26.06f), new Vector3(0.26f, 0.24f, 0.26f), p.glowCream, false));
                NoShadow(Primitive(t, "云朵灯团C" + sign, PrimitiveType.Sphere, new Vector3(sign * (innerX - 0.34f), 4.10f, -26.3f), new Vector3(0.24f, 0.22f, 0.40f), p.glowCream, false));
                PointLight(t, "门厅壁灯光" + sign, new Vector3(sign * (innerX - 0.85f), 4.15f, -26.3f), Hex("#FFEFDC"), 4f, 8.5f);
            }
            // 门厅侧墙云朵挂饰（淡蓝白，两朵；简约）：外移到新内表面 21.5（旧 16.0-0.1 → 21.5-0.1）。
            Cloud(t, "门厅侧墙云朵_左", new Vector3(-(FoyerHalfWidth - 0.10f), 5.75f, -21.0f), 1.05f, p.cloud, -90f);
            Cloud(t, "门厅侧墙云朵_右", new Vector3(FoyerHalfWidth - 0.10f, 5.75f, -21.0f), 1.05f, p.cloud, 90f);

            // 两侧珍品陈列柜（薄荷底座 + 奶白台面 + 草莓粉圆框玻璃罩 + 展示娃 + 奶黄铭牌）；底座带碰撞。
            BuildVitrine(t, -1, 4, 1, "优质珍品", p);
            BuildVitrine(t, 1, 7, 2, "稀有珍品", p);

            // 门厅右侧「接收装置」：薄荷底座 + 奶黄环 + 发光薄荷球，与左侧传送门呼应（带碰撞底座）。
            Box(t, "接收装置底座", new Vector3(11.6f, 0.55f, -19.1f), new Vector3(0.86f, 1.1f, 0.86f), p.white, true);
            Box(t, "接收装置铜台", new Vector3(11.6f, 1.13f, -19.1f), new Vector3(0.94f, 0.07f, 0.94f), p.pink, false);
            Primitive(t, "接收装置铜环", PrimitiveType.Cylinder, new Vector3(11.6f, 1.24f, -19.1f), new Vector3(0.66f, 0.035f, 0.66f), p.butter, false);
            NeonSphere(t, "接收装置铜绿球", new Vector3(11.6f, 1.52f, -19.1f), 0.42f, p.glowMint);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.5f;
                var claw = RotatedPrimitive(t, "接收装置铜爪" + i, PrimitiveType.Cube, new Vector3(11.6f + Mathf.Cos(a) * 0.24f, 1.42f, -19.1f + Mathf.Sin(a) * 0.24f), new Vector3(0.05f, 0.26f, 0.05f), p.mint, 18f, 0f, 0f);
                claw.transform.localRotation = Quaternion.Euler(18f, -a * Mathf.Rad2Deg, 0f);
            }

            BuildEntranceDoor(t, p);
            return free;
        }

        private static void BuildPendantLamp(Transform parent, string name, float x, float z, Palette p)
        {
            var root = new GameObject(name).transform; root.SetParent(parent, false);
            // 开敞门厅：奶白细吊线一路向上伸出画面（隐藏在亮色背景里），不依赖顶棚。
            Primitive(root, "吊线", PrimitiveType.Cylinder, new Vector3(x, 8.95f, z), new Vector3(0.022f, 3.05f, 0.022f), p.white, false);
            Primitive(root, "灯头铜座", PrimitiveType.Cylinder, new Vector3(x, 5.95f, z), new Vector3(0.32f, 0.09f, 0.32f), p.pink, false);
            var globe = Primitive(root, "乳白灯罩", PrimitiveType.Sphere, new Vector3(x, 5.56f, z), new Vector3(0.60f, 0.66f, 0.60f), p.glowWarm, false);
            NoShadow(globe);
            Primitive(root, "灯罩铜箍", PrimitiveType.Cylinder, new Vector3(x, 5.87f, z), new Vector3(0.34f, 0.04f, 0.34f), p.pink, false);
            NeonSphere(root, "灯底铜珠", new Vector3(x, 5.22f, z), 0.11f, p.butter);
            PointLight(root, "吊灯光源", new Vector3(x, 5.42f, z), Hex("#FFF1DC"), 5.5f, 11f);
        }

        private static void BuildVitrine(Transform parent, int sign, int theme, int tier, string label, Palette p)
        {
            float vx = sign * 15.25f, vz = -23.0f;
            string tag = sign < 0 ? "L" : "R";
            Box(parent, "陈列柜底座" + tag, new Vector3(vx, 0.50f, vz), new Vector3(1.1f, 1.0f, 3.2f), p.mint, true);
            Box(parent, "陈列柜铜台" + tag, new Vector3(vx, 1.03f, vz), new Vector3(1.16f, 0.07f, 3.26f), p.white, false);
            Box(parent, "陈列柜丝绒背板" + tag, new Vector3(vx + sign * 0.48f, 2.42f, vz), new Vector3(0.04f, 2.6f, 2.86f), p.pinkSoft, false);
            var caseGlass = Box(parent, "陈列柜玻璃罩" + tag, new Vector3(vx, 2.43f, vz), new Vector3(1.02f, 2.72f, 3.02f), p.glassCase, false);
            NoShadow(caseGlass);
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                    Box(parent, "陈列柜铜柱" + tag + ix + iz, new Vector3(vx + ix * 0.52f, 2.43f, vz + iz * 1.52f), new Vector3(0.075f, 2.74f, 0.075f), p.pink, false);
            Box(parent, "陈列柜顶框外" + tag, new Vector3(vx - sign * 0.52f, 3.80f, vz), new Vector3(0.08f, 0.08f, 3.12f), p.pink, false);
            Box(parent, "陈列柜顶框内" + tag, new Vector3(vx + sign * 0.52f, 3.80f, vz), new Vector3(0.08f, 0.08f, 3.12f), p.pink, false);
            Box(parent, "陈列柜顶框前" + tag, new Vector3(vx, 3.80f, vz - 1.52f), new Vector3(1.10f, 0.08f, 0.08f), p.pink, false);
            Box(parent, "陈列柜顶框后" + tag, new Vector3(vx, 3.80f, vz + 1.52f), new Vector3(1.10f, 0.08f, 0.08f), p.pink, false);
            NeonSphere(parent, "陈列柜顶饰" + tag, new Vector3(vx, 3.92f, vz), 0.16f, p.lavender);
            // 陈列柜顶上的小草莓（简约可爱）。
            Strawberry(parent, "陈列柜草莓" + tag, new Vector3(vx, 4.16f, vz), 0.42f, p);
            Primitive(parent, "陈列柜展台" + tag, PrimitiveType.Cylinder, new Vector3(vx, 1.16f, vz), new Vector3(0.95f, 0.09f, 0.95f), p.white, false);

            // 展示娃：直接用场景娃娃网格 + 顶点绒面材质，站姿面向门厅中央。
            // 按 mesh.bounds 自动适配（修复旧版 depth 1.21m > 柜内宽 1.02m、底部低于展台导致的穿出玻璃/背板）：
            // 绕 Y ±90° 后世界 X 深度 = mesh.size.z、Z 宽度 = mesh.size.x；缩放到 AABB 宽(X)≤0.82m（rubric v2：完全落在 [vx-0.41,vx+0.41]、
            // 距玻璃/背板各留 ≥5cm/≥3cm）、高≤2.30m、Z 长≤2.70m；柜内居中（AABB 中心 x=vx、z=vz），底 = 展台顶(1.25)+0.01；
            // 整体必在玻璃罩内：x∈[vx-0.41,vx+0.41]、y∈[1.26,3.56]、z∈[vz-1.35,vz+1.35]。
            var fabric = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/PlushFabric.mat");
            if (fabric != null)
            {
                Mesh dollMesh = PlushMeshFactory.Get(theme, tier);
                var doll = new GameObject("展示珍品_" + tag);
                doll.transform.SetParent(parent, false);
                Bounds b = dollMesh != null ? dollMesh.bounds : new Bounds(Vector3.zero, new Vector3(0.8f, 1.8f, 1.05f));
                Vector3 size = b.size;
                if (size.x < 0.05f || size.y < 0.05f || size.z < 0.05f) size = new Vector3(0.8f, 1.8f, 1.05f);
                float fitScale = Mathf.Min(0.82f / size.z, Mathf.Min(2.30f / size.y, 2.70f / size.x));
                fitScale = Mathf.Clamp(fitScale, 0.05f, 1.5f);
                Quaternion rot = Quaternion.Euler(0f, sign * 90f, 0f);
                doll.transform.localRotation = rot;
                doll.transform.localScale = Vector3.one * fitScale;
                Vector3 rotatedCenter = rot * (b.center * fitScale);        // mesh.bounds 中心经旋转+缩放后的世界偏移
                Vector3 targetCenter = new Vector3(vx, 1.26f + size.y * fitScale * 0.5f, vz);   // x=vx 居中；底=展台顶 1.25+0.01
                doll.transform.localPosition = targetCenter - rotatedCenter;
                doll.AddComponent<MeshFilter>().sharedMesh = dollMesh;
                var r = doll.AddComponent<MeshRenderer>();
                r.sharedMaterial = fabric;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            Box(parent, "陈列柜铭牌" + tag, new Vector3(sign * 14.69f, 0.72f, vz), new Vector3(0.03f, 0.26f, 1.35f), p.butter, false);
            WorldText(parent, "陈列柜铭牌字" + tag, label, new Vector3(sign * 14.665f, 0.72f, vz), 0.20f, Hex(CocoaTextHex), new Vector2(1.3f, 0.31f), true, sign * 90f);
        }

        private static void BuildEntranceDoor(Transform free, Palette p)
        {
            var door = new GameObject("EntranceDoor").transform; door.SetParent(free, false); door.localPosition = new Vector3(0f, 0f, -29.95f);
            Transform t = door;

            // 门框：圆润草莓粉圆柱门梃 + 粉横梁 + 薄荷门槛 + 奶白顶饰。
            Primitive(t, "门框左", PrimitiveType.Cylinder, new Vector3(-1.34f, 1.68f, 0.17f), new Vector3(0.26f, 1.68f, 0.30f), p.pink, false);
            Primitive(t, "门框右", PrimitiveType.Cylinder, new Vector3(1.34f, 1.68f, 0.17f), new Vector3(0.26f, 1.68f, 0.30f), p.pink, false);
            Box(t, "门框上", new Vector3(0f, 3.42f, 0.17f), new Vector3(2.98f, 0.28f, 0.34f), p.pink, false);
            Box(t, "门坎", new Vector3(0f, 0.05f, 0.24f), new Vector3(2.72f, 0.10f, 0.38f), p.mint, false);
            Box(t, "门框顶饰", new Vector3(0f, 3.64f, 0.17f), new Vector3(3.30f, 0.14f, 0.38f), p.white, false);

            // 双开门扇：奶白门板 + 蜜桃嵌板 + 草莓粉嵌框 + 奶黄踢脚/把手；按左右归到「门扇根L/门扇根R」容器。
            // 门扇根位于关闭时门扇中心（±0.60）；门轴在外侧门框沿（±1.17，hingeInset=0.57），EntranceDoorController 绕轴朝门外旋转推开。
            Transform leafL = null, leafR = null;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                string tag = sign < 0 ? "L" : "R";
                var leafRoot = new GameObject("门扇根" + tag).transform;
                leafRoot.SetParent(t, false);
                leafRoot.localPosition = new Vector3(sign * 0.60f, 0f, 0f);
                if (sign < 0) leafL = leafRoot; else leafR = leafRoot;
                Box(leafRoot, "门扇" + tag, new Vector3(0f, 1.56f, 0.20f), new Vector3(1.14f, 3.0f, 0.10f), p.white, false);
                Box(leafRoot, "门扇嵌板_下" + tag, new Vector3(0f, 0.98f, 0.26f), new Vector3(0.76f, 0.98f, 0.04f), p.peach, false);
                Box(leafRoot, "门扇嵌板_上" + tag, new Vector3(0f, 2.20f, 0.26f), new Vector3(0.76f, 1.00f, 0.04f), p.peach, false);
                Box(leafRoot, "门扇嵌板铜框上" + tag, new Vector3(0f, 2.72f, 0.27f), new Vector3(0.80f, 0.05f, 0.04f), p.pink, false);
                Box(leafRoot, "门扇嵌板铜框中" + tag, new Vector3(0f, 1.58f, 0.27f), new Vector3(0.80f, 0.05f, 0.04f), p.pink, false);
                Box(leafRoot, "门扇踢脚铜板" + tag, new Vector3(0f, 0.24f, 0.27f), new Vector3(0.98f, 0.26f, 0.035f), p.butter, false);
                // 把手/把手珠靠近中缝：原世界局部 x=sign*0.13 → 相对门扇根（sign*0.60）为 -sign*0.47。
                float handleX = -sign * 0.47f;
                var handle = Primitive(leafRoot, "门把手" + tag, PrimitiveType.Cylinder, new Vector3(handleX, 1.34f, 0.30f), new Vector3(0.055f, 0.24f, 0.055f), p.butter, false);
                handle.transform.localRotation = Quaternion.identity;
                NeonSphere(leafRoot, "门把手珠" + tag, new Vector3(handleX, 1.56f, 0.30f), 0.11f, p.butter);
                NeonSphere(leafRoot, "门把手珠下" + tag, new Vector3(handleX, 1.12f, 0.30f), 0.09f, p.pink);
            }
            // 中缝铜线：挂在左门扇根上（local x=+0.60 → 关闭时仍在中缝 x=0），开门时随左门扇绕外门轴转走，不在门洞中央残留。
            if (leafL != null) Box(leafL, "门缝铜线", new Vector3(0.60f, 1.56f, 0.26f), new Vector3(0.05f, 3.0f, 0.05f), p.pinkSoft, false);

            // 门外暖光：门洞内 z=-30.12（门扇后）的奶黄/奶油发光面 + 渐亮暖光点光源；关闭时被门扇挡住，开门后露出。
            var glowPlane = NeonBox(t, "门外暖光", new Vector3(0f, (GateTop + 0.02f) * 0.5f, -0.17f), new Vector3(GateHalfWidth * 2f + 0.10f, GateTop - 0.01f, 0.04f), p.outsideGlow);
            var outsideLightGo = new GameObject("门外暖光光源"); outsideLightGo.transform.SetParent(t, false);
            outsideLightGo.transform.localPosition = new Vector3(0f, 1.85f, 0.26f);
            var outsideLight = outsideLightGo.AddComponent<Light>();
            outsideLight.type = LightType.Point; outsideLight.color = Hex("#FFE1A6"); outsideLight.range = 8f; outsideLight.intensity = 0f;
            outsideLight.shadows = LightShadows.None; outsideLight.renderMode = LightRenderMode.ForcePixel;

            // 开门控制器：只让左右门扇根绕各自外侧门轴旋转推开（门框/门头/门槛/灯不动），不新增碰撞；GameFlow 负责 F 触发 Open() 与结算。
            var doorController = door.gameObject.AddComponent<EntranceDoorController>();
            doorController.leftLeaf = leafL; doorController.rightLeaf = leafR;
            doorController.hingeInset = 0.57f; doorController.openAngle = 102f; doorController.openDuration = 0.9f;
            doorController.outsideGlow = glowPlane.GetComponent<Renderer>();
            doorController.outsideLight = outsideLight;
            doorController.outsideGlowClosedBrightness = 0.22f; doorController.outsideLightMaxIntensity = 1.6f;

            // 门头品牌灯牌（面向门厅内部：旋转 180°）：奶白底板 + 草莓粉边框 + 快乐体「亿万娃娃屋」+ 两侧小草莓。
            Box(t, "门头底板", new Vector3(0f, 5.06f, 0.14f), new Vector3(6.2f, 1.30f, 0.12f), p.white, false);
            Box(t, "门头铜边上", new Vector3(0f, 5.74f, 0.19f), new Vector3(6.36f, 0.09f, 0.09f), p.pink, false);
            Box(t, "门头铜边下", new Vector3(0f, 4.38f, 0.19f), new Vector3(6.36f, 0.09f, 0.09f), p.pink, false);
            Box(t, "门头铜边左", new Vector3(-3.12f, 5.06f, 0.19f), new Vector3(0.09f, 1.38f, 0.09f), p.pink, false);
            Box(t, "门头铜边右", new Vector3(3.12f, 5.06f, 0.19f), new Vector3(0.09f, 1.38f, 0.09f), p.pink, false);
            WorldText(t, "门头品牌字", "亿万娃娃屋", new Vector3(0f, 5.10f, 0.23f), 0.58f, Hex(BerryHex), new Vector2(5.8f, 0.9f), true, 180f);
            Strawberry(t, "门头草莓L", new Vector3(-2.42f, 5.06f, 0.25f), 0.38f, p, 180f);
            Strawberry(t, "门头草莓R", new Vector3(2.42f, 5.06f, 0.25f), 0.38f, p, 180f);
            // 门头两侧奶黄圆球壁灯（纯视觉）。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Primitive(t, "门头壁灯座" + sign, PrimitiveType.Cylinder, new Vector3(sign * 2.42f, 3.92f, 0.18f), new Vector3(0.30f, 0.04f, 0.30f), p.pink, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var g = Primitive(t, "门头暖灯" + sign, PrimitiveType.Sphere, new Vector3(sign * 2.42f, 4.08f, 0.24f), new Vector3(0.24f, 0.28f, 0.24f), p.glowButter, false);
                NoShadow(g);
            }
        }

        // ============================================================================================
        //  圆润奶油立柱玻璃幕墙（整片低反光玻璃 + 7.25m 圆润奶白立柱；位置与旧版一致）
        // ============================================================================================

        private static void BuildGlassPavilion(Transform parent, Palette p)
        {
            var pav = new GameObject("GlassPavilion").transform; pav.SetParent(parent, false);
            Transform t = pav;
            const float gz = GlassPlaneZ;
            // 整面低反光玻璃（一次成片，无横档/顶梁）：俯瞰抓取时镜头在玻璃外侧俯视，横梁/竖梃越少越不挡娃娃堆。
            var pane = Box(t, "玻璃幕墙", new Vector3(0f, 10.05f, gz), new Vector3(43.4f, 19.0f, 0.04f), p.glassFacade, false);
            NoShadow(pane);
            // 竖梃：只保留 ±9.8 及以外的圆润奶油立柱，只做到 7.25m 高（带草莓粉柱头与奶黄顶珠）：
            // 第一人称出生视角里仍到画面顶部形成玻璃框；俯瞰抓取时柱顶落到画面底部 HUD 之下，不再横穿娃娃堆。
            float[] mullions = { -21.6f, -19.6f, -14.7f, -9.8f, 9.8f, 14.7f, 19.6f, 21.6f };
            for (int i = 0; i < mullions.Length; i++)
            {
                float x = mullions[i];
                Primitive(t, "黄铜竖梃" + i, PrimitiveType.Cylinder, new Vector3(x, 3.90f, gz - 0.07f), new Vector3(0.20f, 3.35f, 0.20f), p.white, false);
                Primitive(t, "竖梃柱脚" + i, PrimitiveType.Cylinder, new Vector3(x, 0.66f, gz - 0.07f), new Vector3(0.34f, 0.10f, 0.34f), p.pink, false);
                Primitive(t, "竖梃柱头" + i, PrimitiveType.Cylinder, new Vector3(x, 7.22f, gz - 0.07f), new Vector3(0.34f, 0.07f, 0.34f), p.pink, false);
                NeonSphere(t, "竖梃顶珠" + i, new Vector3(x, 7.36f, gz - 0.07f), 0.18f, p.butter);
            }
            // 底部窗台（门厅侧）通长：奶白石底 + 圆润草莓粉压条。
            Box(t, "幕墙底槛", new Vector3(0f, 0.26f, gz - 0.10f), new Vector3(43.8f, 0.52f, 0.26f), p.white, false);
            var sill = Primitive(t, "幕墙底槛铜线", PrimitiveType.Cylinder, new Vector3(0f, 0.58f, gz - 0.10f), new Vector3(0.22f, 21.9f, 0.24f), p.pink, false);
            sill.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        // ============================================================================================
        //  第一人称玩家（CharacterController + PlayerCamera + 奶白/草莓粉手臂）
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
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex(CameraBgHex);
            cam.fieldOfView = 68f; cam.nearClipPlane = 0.06f; cam.farClipPlane = 140f; cam.allowHDR = true;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            controller.playerCamera = cam;

            var arms = new GameObject("FirstPersonArms").transform;
            arms.SetParent(camGo.transform, false);
            arms.localPosition = Vector3.zero;
            arms.localRotation = Quaternion.identity;
            BuildFirstPersonArms(arms, p, controller);
            controller.armRoot = arms;
            controller.rightArm = arms.Find("RightArm");
            controller.leftArm = arms.Find("LeftArm");
            camGo.SetActive(false);
            return controller;
        }

        private static void BuildFirstPersonArms(Transform arms, Palette p, FirstPersonPlayerController controller)
        {
            // 每组以手部（腕部锚点）为锚点：控制器在「休闲」（收小、移向两侧下角）、「靠近操控台」（沿摇杆/按钮射线对齐并伸出手）
            // 与指姿（Rest 放松微屈 / Ready 准备微展 / Grip 握摇杆球 / Press 按按钮）之间切换。
            // 造型：奶油软手套（程序化 SDF 网格：4 指 3 节 + 2 节拇指 + 掌骨/虎口/掌根 + 掌纹/指节纹/同色指尖缝线 + 手背草莓绣章/针织边）
            // + 奶油外翻腕口 + 草莓粉宽罗纹袖口 + 哑光小蝴蝶结 + 小草莓挂饰（5 片果萼）+ 暖奶白泡泡袖；无碰撞。
            // 左手：Rest/Ready/Grip；右手：Rest/Ready/Press（构建器把 3 个指姿组按 [Rest, Ready, Action] 顺序交给控制器）。
            controller.leftPoseGroups = AddFirstPersonArm(arms, "LeftArm", new Vector3(-0.46f, -0.58f, 0.12f), new Vector3(-0.25f, -0.33f, 0.55f), -1f, p, FirstPersonHandPose.Grip);
            controller.rightPoseGroups = AddFirstPersonArm(arms, "RightArm", new Vector3(0.46f, -0.55f, 0.14f), new Vector3(0.23f, -0.265f, 0.60f), 1f, p, FirstPersonHandPose.Press);
        }

        /// <summary>生成一侧第一人称手臂：root 下挂 3 个指姿组（各含「手套」「掌纹」）与共享的袖口/蝴蝶结/挂饰/绣章/衣袖；返回 [Rest, Ready, Action] 指姿组。</summary>
        private static Transform[] AddFirstPersonArm(Transform arms, string groupName, Vector3 elbow, Vector3 hand, float side, Palette p, FirstPersonHandPose actionPose)
        {
            var root = new GameObject(groupName).transform; root.SetParent(arms, false);
            root.localPosition = hand; root.localRotation = Quaternion.identity; root.localScale = Vector3.one;
            // armDir：手腕 → 肘部（袖口/衣袖沿它向画面外下角延伸）；左右手由工厂按 X 镜像并校正绕序。
            Vector3 armDir = (elbow - hand).normalized;
            float armLength = (elbow - hand).magnitude;
            bool right = side > 0f;
            string assetPrefix = right ? "FirstPersonHand_R" : "FirstPersonHand_L";
            var poses = new[] { FirstPersonHandPose.Rest, FirstPersonHandPose.Ready, actionPose };
            var groups = new Transform[poses.Length];
            for (int pi = 0; pi < poses.Length; pi++)
            {
                FirstPersonHandPose pose = poses[pi];
                var parts = FirstPersonHandMeshFactory.BuildHand(right, armDir, armLength, pose);
                if (parts == null || parts.Count == 0) { Debug.LogWarning("第一人称手部网格生成失败：" + groupName + " / " + pose); continue; }
                var poseGroup = new GameObject("指姿_" + pose).transform;
                poseGroup.SetParent(root, false);
                poseGroup.localPosition = Vector3.zero; poseGroup.localRotation = Quaternion.identity; poseGroup.localScale = Vector3.one;
                groups[pi] = poseGroup;
                if (pose != FirstPersonHandPose.Rest) poseGroup.gameObject.SetActive(false);
                for (int i = 0; i < parts.Count; i++)
                {
                    HandMeshPart part = parts[i];
                    // 共享部件（袖口/蝴蝶结/挂饰/绣章/衣袖）只在 Rest 那次生成并挂到 root；手套/掌纹挂到各自指姿组。
                    if (!part.poseDependent && pose != FirstPersonHandPose.Rest) continue;
                    Transform parent = part.poseDependent ? poseGroup : root;
                    var go = new GameObject(part.name); go.transform.SetParent(parent, false);
                    go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
                    go.AddComponent<MeshFilter>().sharedMesh = SaveHandMesh(assetPrefix + "_" + part.assetName, part);
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = HandMaterial(part.materialKey, p);
                    if (HandCastShadows && part.materialKey != "gloveShade" && part.materialKey != "stitch" && part.materialKey != "ribShade")
                    {
                        // 手/袖口/饰件投影 + 接收阴影：腕口/袖口/指缝有自阴影层次（细线纹路与折影环不投影避免噪点）。
                        renderer.shadowCastingMode = ShadowCastingMode.On;
                        renderer.receiveShadows = true;
                    }
                    else NoShadow(go);
                }
            }
            return groups;
        }

        /// <summary>把程序化手部网格写入 Assets/Meshes/Generated（已存在则原地更新，保留资产 GUID / 场景引用）。</summary>
        private static Mesh SaveHandMesh(string assetName, HandMeshPart part)
        {
            string path = MeshDir + "/" + assetName + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.name = assetName;
            mesh.vertices = part.vertices;
            mesh.normals = part.normals;
            mesh.triangles = part.triangles;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>手部材质键 → 调色板材质（键见 FirstPersonHandMeshFactory 各部件 materialKey）。</summary>
        private static Material HandMaterial(string key, Palette p)
        {
            switch (key)
            {
                case "glove": return p.glove;
                case "gloveShade": return p.gloveShade;
                case "stitch": return p.stitch;
                case "ribShade": return p.ribShade;
                case "bow": return p.bow;
                case "bowDeep": return p.bowDeep;
                case "handSleeve": return p.handSleeve;
                case "pink": return p.pink;
                case "pinkDeep": return p.pinkDeep;
                case "pinkSoft": return p.pinkSoft;
                case "cream": return p.cream;
                case "white": return p.white;
                case "butter": return p.butter;
                case "strawberry": return p.strawberry;
                case "leaf": return p.leaf;
                case "sleeve": return p.sleeve;
                default: return p.glove;
            }
        }

        // ============================================================================================
        //  玻璃前奶油草莓操控台（薄荷台面 + 浅木摇杆 + 草莓粉大按钮 + 草莓围裙操作员）
        // ============================================================================================

        private static ConsoleOperatorController BuildConsole(Transform parent, Palette p, FirstPersonPlayerController player, CraneController crane)
        {
            var go = new GameObject("Console"); go.transform.SetParent(parent, false); go.transform.localPosition = ConsolePosition;
            Transform t = go.transform;

            // 台体（带碰撞，挡住玩家；x ±1.8，z ±0.475，高 1.1，碰撞体与旧版一致）
            Box(t, "操控台主体", new Vector3(0f, 0.55f, 0f), new Vector3(3.6f, 1.10f, 0.95f), p.white, true);
            // 操控台射灯：从门厅上方打向操控台，让俯瞰时操作员/摇杆/按钮在画面底部也清晰可读。
            var lampGo = new GameObject("操控台射灯"); lampGo.transform.SetParent(t, false);
            lampGo.transform.position = new Vector3(0f, 6.9f, -21.2f);
            lampGo.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.7f, -19.0f) - lampGo.transform.position, Vector3.up);
            var consoleLamp = lampGo.AddComponent<Light>();
            consoleLamp.type = LightType.Spot; consoleLamp.color = Hex("#FFF2E2"); consoleLamp.intensity = 20f; consoleLamp.range = 12f;
            consoleLamp.spotAngle = 54f; consoleLamp.innerSpotAngle = 30f; consoleLamp.shadows = LightShadows.None; consoleLamp.renderMode = LightRenderMode.ForcePixel;
            Box(t, "操控台底座", new Vector3(0f, 0.07f, 0f), new Vector3(3.72f, 0.14f, 1.0f), p.pinkSoft, false);
            Box(t, "操控台铜沿", new Vector3(0f, 1.135f, 0f), new Vector3(3.74f, 0.08f, 1.04f), p.pink, false);

            // 前侧（朝入口）：草莓粉面板 + 奶白框 + 奶黄铭牌「操控台」+ 两侧小草莓
            Box(t, "操控台丝绒面板", new Vector3(0f, 0.67f, -0.48f), new Vector3(2.5f, 0.58f, 0.05f), p.pinkDeep, false);
            Box(t, "面板铜框_上", new Vector3(0f, 0.99f, -0.50f), new Vector3(2.66f, 0.05f, 0.07f), p.white, false);
            Box(t, "面板铜框_下", new Vector3(0f, 0.35f, -0.50f), new Vector3(2.66f, 0.05f, 0.07f), p.white, false);
            Box(t, "面板铜框_左", new Vector3(-1.31f, 0.67f, -0.50f), new Vector3(0.05f, 0.68f, 0.07f), p.white, false);
            Box(t, "面板铜框_右", new Vector3(1.31f, 0.67f, -0.50f), new Vector3(0.05f, 0.68f, 0.07f), p.white, false);
            for (int sign = -1; sign <= 1; sign += 2)
                Box(t, "铜包角" + sign, new Vector3(sign * 1.72f, 0.55f, -0.47f), new Vector3(0.12f, 1.10f, 0.07f), p.pink, false);
            Box(t, "操控台铭牌", new Vector3(0f, 0.80f, -0.525f), new Vector3(1.35f, 0.34f, 0.03f), p.butter, false);
            WorldText(t, "铭牌文字", "操控台", new Vector3(0f, 0.81f, -0.55f), 0.30f, Hex(CocoaTextHex), new Vector2(1.3f, 0.42f), true);
            Strawberry(t, "操控台草莓L", new Vector3(-0.94f, 0.68f, -0.55f), 0.32f, p);
            Strawberry(t, "操控台草莓R", new Vector3(0.94f, 0.68f, -0.55f), 0.32f, p);

            // 斜面操作台板：薄荷色
            RotatedPrimitive(t, "斜面操作台", PrimitiveType.Cube, new Vector3(0f, 1.175f, 0.02f), new Vector3(3.3f, 0.06f, 0.84f), p.mint, 10f, 0f, 0f);

            // 摇杆（左）：奶黄底座 + 粉防尘套 + 浅木杆身 + 草莓粉球头
            Primitive(t, "摇杆底座", PrimitiveType.Cylinder, new Vector3(-0.58f, 1.215f, -0.02f), new Vector3(0.50f, 0.03f, 0.50f), p.butter, false);
            Primitive(t, "摇杆防尘套", PrimitiveType.Cylinder, new Vector3(-0.58f, 1.25f, -0.02f), new Vector3(0.24f, 0.06f, 0.24f), p.pinkSoft, false);
            var joystick = new GameObject("摇杆").transform; joystick.SetParent(t, false); joystick.localPosition = new Vector3(-0.58f, 1.24f, -0.02f);
            Primitive(joystick, "摇杆杆身", PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0f), new Vector3(0.075f, 0.16f, 0.075f), p.woodLight, false);
            Primitive(joystick, "摇杆铜箍", PrimitiveType.Cylinder, new Vector3(0f, 0.31f, 0f), new Vector3(0.15f, 0.025f, 0.15f), p.butter, false);
            Primitive(joystick, "摇杆球头", PrimitiveType.Sphere, new Vector3(0f, 0.40f, 0f), new Vector3(0.21f, 0.21f, 0.21f), p.strawberry, false);

            // 大按钮（右）：奶黄外圈 + 粉底座 + 草莓红按钮帽（按下变亮并下沉）
            Primitive(t, "按钮外圈", PrimitiveType.Cylinder, new Vector3(0.58f, 1.215f, -0.02f), new Vector3(0.56f, 0.035f, 0.56f), p.butter, false);
            Primitive(t, "按钮底座", PrimitiveType.Cylinder, new Vector3(0.58f, 1.245f, -0.02f), new Vector3(0.42f, 0.025f, 0.42f), p.pinkSoft, false);
            var buttonCap = Primitive(t, "大按钮", PrimitiveType.Cylinder, new Vector3(0.58f, 1.29f, -0.02f), new Vector3(0.34f, 0.035f, 0.34f), p.buttonIdle, false);
            buttonCap.transform.localPosition = new Vector3(0.58f, 1.29f, -0.02f);

            // 台面中央：奶黄小圆表 + 淡紫表盘 + 薄荷指示灯
            Primitive(t, "台面圆表", PrimitiveType.Cylinder, new Vector3(0f, 1.215f, 0.04f), new Vector3(0.34f, 0.03f, 0.34f), p.butter, false);
            Primitive(t, "台面表盘", PrimitiveType.Cylinder, new Vector3(0f, 1.235f, 0.04f), new Vector3(0.26f, 0.02f, 0.26f), p.lavender, false);
            NeonSphere(t, "台面指示灯", new Vector3(0f, 1.26f, 0.04f), 0.09f, p.glowMint);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                NeonSphere(t, "台面暖灯" + sign, new Vector3(sign * 1.28f, 1.195f, -0.28f), 0.07f, p.glowButter);
                Primitive(t, "台面铜钉" + sign, PrimitiveType.Cylinder, new Vector3(sign * 1.55f, 1.19f, 0.30f), new Vector3(0.10f, 0.02f, 0.10f), p.white, false);
            }

            // 可爱操作员：站在台后靠玻璃一侧（世界 (0,0,-18.52)），面向入口（本地 +Z）；仅抓取模式显示。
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
            controller.buttonIdleMaterial = p.buttonIdle;
            controller.buttonPressedMaterial = p.buttonPressed;
            controller.operatorRoot = opRoot;
            controller.operatorBody = body;
            controller.joystickArm = joystickArm;
            controller.buttonArm = buttonArm;
            opRoot.gameObject.SetActive(false);
            // 第一人称手臂的操控台落点（自由区靠近操控台时，左手落到摇杆球、右手落到按钮上）
            if (player != null) { player.consoleJoystick = joystick; player.consoleButton = buttonCap.transform; }
            return controller;
        }

        private static void BuildOperator(Transform body, Palette p, out Transform joystickArm, out Transform buttonArm)
        {
            // 可爱简约操作员（面向本地 +Z，即入口方向）：奶白衬衫 + 草莓粉围裙 + 薄荷/淡紫领结 + 天蓝裤子 + 可可鞋 + 双发髻 + 腮红。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Primitive(body, sign > 0 ? "右腿" : "左腿", PrimitiveType.Cylinder, new Vector3(sign * 0.13f, 0.38f, 0f), new Vector3(0.17f, 0.38f, 0.17f), p.sky, false);
                Primitive(body, sign > 0 ? "右鞋" : "左鞋", PrimitiveType.Cube, new Vector3(sign * 0.13f, 0.05f, 0.06f), new Vector3(0.20f, 0.10f, 0.32f), p.cocoa, false);
            }
            Primitive(body, "马甲躯干", PrimitiveType.Capsule, new Vector3(0f, 1.02f, 0f), new Vector3(0.54f, 0.40f, 0.44f), p.apron, false);
            Box(body, "衬衫前襟", new Vector3(0f, 1.08f, 0.205f), new Vector3(0.20f, 0.48f, 0.04f), p.sleeve, false);
            NeonSphere(body, "马甲铜扣上", new Vector3(0f, 1.20f, 0.235f), 0.04f, p.butter);
            NeonSphere(body, "马甲铜扣下", new Vector3(0f, 1.02f, 0.235f), 0.04f, p.butter);
            Primitive(body, "衬衫领", PrimitiveType.Cylinder, new Vector3(0f, 1.405f, 0.01f), new Vector3(0.28f, 0.035f, 0.28f), p.sleeve, false);
            Box(body, "领结左", new Vector3(-0.055f, 1.385f, 0.225f), new Vector3(0.09f, 0.06f, 0.035f), p.lavender, false);
            Box(body, "领结右", new Vector3(0.055f, 1.385f, 0.225f), new Vector3(0.09f, 0.06f, 0.035f), p.lavender, false);
            Primitive(body, "脖颈", PrimitiveType.Cylinder, new Vector3(0f, 1.455f, 0.02f), new Vector3(0.12f, 0.04f, 0.12f), p.skin, false);
            Primitive(body, "头", PrimitiveType.Sphere, new Vector3(0f, 1.62f, 0.03f), new Vector3(0.34f, 0.36f, 0.34f), p.skin, false);
            Primitive(body, "头发", PrimitiveType.Sphere, new Vector3(0f, 1.72f, -0.005f), new Vector3(0.36f, 0.22f, 0.36f), p.hair, false);
            // 双发髻（可爱圆丸子头）。
            NeonSphere(body, "发髻左", new Vector3(-0.165f, 1.80f, -0.02f), 0.16f, p.hair);
            NeonSphere(body, "发髻右", new Vector3(0.165f, 1.80f, -0.02f), 0.16f, p.hair);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                NeonSphere(body, sign > 0 ? "右眼" : "左眼", new Vector3(sign * 0.065f, 1.64f, 0.185f), 0.04f, p.cocoaDark);
                Primitive(body, sign > 0 ? "右耳" : "左耳", PrimitiveType.Sphere, new Vector3(sign * 0.175f, 1.61f, 0.02f), new Vector3(0.08f, 0.10f, 0.08f), p.skin, false);
                NoShadow(Primitive(body, sign > 0 ? "腮红右" : "腮红左", PrimitiveType.Sphere, new Vector3(sign * 0.108f, 1.585f, 0.172f), new Vector3(0.08f, 0.055f, 0.04f), p.cheek, false));
            }
            NeonSphere(body, "鼻尖", new Vector3(0f, 1.60f, 0.21f), 0.05f, p.skin);
            NoShadow(Primitive(body, "微笑", PrimitiveType.Sphere, new Vector3(0f, 1.555f, 0.196f), new Vector3(0.07f, 0.022f, 0.03f), p.cocoaDark, false));
            // 围裙上的小草莓。
            Strawberry(body, "围裙草莓", new Vector3(0f, 1.10f, 0.25f), 0.18f, p, 180f);

            // 手臂：肩部枢轴 + 沿 -Y 的简化整臂（奶白袖/草莓粉袖口/蜜桃前臂与手）；静止姿态由肩指向摇杆球头/按钮帽。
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
            Primitive(pivot, "上臂袖", PrimitiveType.Capsule, new Vector3(0f, -0.15f, 0f), new Vector3(0.15f, 0.17f, 0.15f), p.sleeve, false);
            Primitive(pivot, "袖口", PrimitiveType.Cylinder, new Vector3(0f, -0.325f, 0f), new Vector3(0.145f, 0.03f, 0.145f), p.pink, false);
            Primitive(pivot, "前臂", PrimitiveType.Capsule, new Vector3(0f, -0.45f, 0f), new Vector3(0.105f, 0.15f, 0.105f), p.skin, false);
            Primitive(pivot, "手掌", PrimitiveType.Sphere, new Vector3(0f, -0.655f, 0f), new Vector3(0.14f, 0.14f, 0.15f), p.skin, false);
            return pivot;
        }

        // ============================================================================================
        //  后处理（明亮柔和、低对比、Bloom 适度不过曝）
        // ============================================================================================

        private static void BuildPostProcessing()
        {
            string path = "Assets/Settings/CatchDollPostProfile.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            // 重复重建时先清理旧 VolumeComponent，避免组件和子资产累积。
            foreach (var old in p.components.ToArray()) { p.components.Remove(old); Object.DestroyImmediate(old, true); }
            // Bloom：阈值 1.25、强度 0.25、scatter 0.56，只让奶白灯罩/灯珠/星星/传送门光柱起柔和光晕，不再整屋泛白。
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.value = 1.25f; bloom.intensity.value = 0.25f; bloom.scatter.value = 0.56f;
            bloom.tint.value = new Color(1f, 0.97f, 0.92f, 1f);
            bloom.highQualityFiltering.value = true;
            // ACES：曝光 -0.06、对比 +7、饱和 +16，压住高光、拉开奶油白/草莓粉/薄荷/天蓝/奶黄层次，不发白不发灰。
            var tone = p.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
            var color = p.Add<ColorAdjustments>(true); color.postExposure.value = -0.06f; color.contrast.value = 7f; color.saturation.value = 16f;
            var vig = p.Add<Vignette>(true); vig.intensity.value = 0.10f; vig.smoothness.value = 0.55f; vig.color.value = new Color(0.42f, 0.28f, 0.28f, 1f);
            foreach (var component in p.components) if (!AssetDatabase.Contains(component)) AssetDatabase.AddObjectToAsset(component, p);
            EditorUtility.SetDirty(p);
            var volume = new GameObject("亿万娃娃屋后处理").AddComponent<Volume>(); volume.isGlobal = true; volume.sharedProfile = p;
        }

        // ============================================================================================
        //  通用小工具
        // ============================================================================================

        /// <summary>世界空间文字；默认用站酷快乐体（KuaiLe，场景文案均已覆盖），display=false 时用默认 Noto；rotY=180 表示面向 +Z。</summary>
        private static void WorldText(Transform parent, string name, string text, Vector3 pos, float fontSize, Color color, Vector2 size, bool display = true, float rotY = 0f)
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
            // 新展示字体：站酷快乐体（Lead 重新生成 ZCOOLKuaiLe_SDF；缺字由 TMP fallback 回退 Noto）。
            var font = Resources.Load<TMP_FontAsset>("Fonts/ZCOOLKuaiLe_SDF");
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        /// <summary>圆润小草莓（果身+果尖+三片叶+奶油籽），正面朝本地 -Z；纯装饰，无碰撞、不投影。</summary>
        private static GameObject Strawberry(Transform parent, string name, Vector3 pos, float size, Palette p, float rotY = 0f)
        {
            var root = new GameObject(name).transform; root.SetParent(parent, false); root.localPosition = pos; root.localRotation = Quaternion.Euler(0f, rotY, 0f);
            NoShadow(Primitive(root, "果身", PrimitiveType.Sphere, Vector3.zero, new Vector3(size * 0.86f, size * 0.94f, size * 0.78f), p.strawberry, false));
            NoShadow(Primitive(root, "果尖", PrimitiveType.Sphere, new Vector3(0f, -size * 0.40f, 0f), new Vector3(size * 0.46f, size * 0.38f, size * 0.44f), p.strawberry, false));
            NoShadow(Primitive(root, "叶蒂", PrimitiveType.Sphere, new Vector3(0f, size * 0.43f, 0f), new Vector3(size * 0.26f, size * 0.18f, size * 0.26f), p.leaf, false));
            for (int i = -1; i <= 1; i += 2)
            {
                var leaf = Primitive(root, "叶片" + (i < 0 ? "L" : "R"), PrimitiveType.Sphere, new Vector3(i * size * 0.19f, size * 0.40f, 0f), new Vector3(size * 0.40f, size * 0.13f, size * 0.28f), p.leaf, false);
                leaf.transform.localRotation = Quaternion.Euler(0f, 0f, -i * 28f);
                NoShadow(leaf);
            }
            Vector3[] seeds =
            {
                new Vector3(0f, size * 0.12f, -size * 0.37f), new Vector3(-size * 0.15f, -size * 0.08f, -size * 0.34f),
                new Vector3(size * 0.15f, -size * 0.08f, -size * 0.34f), new Vector3(0f, -size * 0.25f, -size * 0.29f)
            };
            for (int i = 0; i < seeds.Length; i++)
                NoShadow(Primitive(root, "果籽" + i, PrimitiveType.Sphere, seeds[i], Vector3.one * (size * 0.075f), p.cream, false));
            return root.gameObject;
        }

        /// <summary>圆润小云朵（5 团扁球簇成云形，位于本地 XY 平面、正面朝 -Z）；纯装饰或灯罩，无碰撞、不投影。</summary>
        private static GameObject Cloud(Transform parent, string name, Vector3 pos, float size, Material mat, float rotY = 0f)
        {
            var root = new GameObject(name).transform; root.SetParent(parent, false); root.localPosition = pos; root.localRotation = Quaternion.Euler(0f, rotY, 0f);
            float[,] puffs =
            {
                { -0.52f, 0.00f, 0.00f, 0.62f },
                { -0.16f, 0.18f, 0.02f, 0.82f },
                { 0.24f, 0.14f, 0.00f, 0.74f },
                { 0.58f, -0.04f, 0.02f, 0.56f },
                { 0.04f, -0.14f, 0.05f, 0.72f }
            };
            for (int i = 0; i < puffs.GetLength(0); i++)
            {
                var puff = NeonSphere(root, "云团" + i, new Vector3(puffs[i, 0] * size, puffs[i, 1] * size, puffs[i, 2] * size), puffs[i, 3] * size, mat);
                puff.transform.localScale = new Vector3(puffs[i, 3] * size, puffs[i, 3] * size, puffs[i, 3] * size * 0.72f);
            }
            return root.gameObject;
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
