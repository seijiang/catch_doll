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
    /// 夜晚糖果霓虹游乐厅「亿万娃娃屋」场景；机械爪由运行时受力装配生成，场景中不保留旧假爪。
    /// 物理边界（地板/三面墙/前侧玻璃/收货口挡板）与尺寸、位置保持不变；这里只改视觉、灯光、招牌和后处理。
    /// </summary>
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

            // 唯一色板（docs/ART_DIRECTION.md）：夜色底/墙/地板/面板/奶油白/金/钢/橡胶 + 自发光霓虹条。
            var floor = Material("Rebuild_Floor", "#1A1738", 0.12f, 0.55f);
            var wall = Material("Rebuild_Wall", "#15132F", 0.06f, 0.32f);
            var panel = Material("Rebuild_Panel", "#23214A", 0.16f, 0.46f);
            var deepPanel = Material("Rebuild_DeepPanel", "#161B36", 0.10f, 0.40f);
            var ivory = Material("Rebuild_Ivory", "#FFF0D6", 0.10f, 0.48f);
            var gold = Material("Rebuild_Champagne", "#FFD166", 0.68f, 0.60f); // 资产名沿用旧文件，颜色改为鎏金
            var metal = Material("Rebuild_SatinSteel", "#C9D4EA", 0.72f, 0.62f);
            var rubber = Material("Rebuild_Rubber", "#262545", 0.05f, 0.26f);
            var warmStrip = Material("Rebuild_WarmStrip", "#FFE3B0", 0f, 0.4f, 2.2f);
            var blueStrip = Material("Rebuild_BlueStrip", "#45D7FF", 0f, 0.4f, 2.4f);
            var pinkStrip = Material("Rebuild_PinkStrip", "#FF4D8D", 0f, 0.4f, 2.4f);
            var greenStrip = Material("Rebuild_GreenStrip", "#42E3B0", 0f, 0.4f, 2.2f);
            var goldStrip = Material("Rebuild_GoldStrip", "#FFD166", 0f, 0.4f, 1.8f);
            EnsureShaderMaterial("CatchDoll/PlushFabric", "Assets/Resources/PlushFabric.mat");
            EnsureShaderMaterial("CatchDoll/UIHoloFoil", "Assets/Resources/CardFoil.mat");

            // 夜间游艺厅环境光：靛紫三色，让暗面保有颜色；暖白主光负责体积与软阴影，冷色补光只抬轮廓。
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#5A5DB8");
            RenderSettings.ambientEquatorColor = Hex("#3B357C");
            RenderSettings.ambientGroundColor = Hex("#241E4A");
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
            QualitySettings.shadowDistance = 48f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var urp = UniversalRenderPipeline.asset;
            if (urp != null)
            {
                // 只设置已确认存在的公开属性；High Fidelity 资产本身已开启 HDR、逐像素附加灯(上限 8)与附加灯阴影，留给 Lead 实跑核对。
                urp.supportsHDR = true;
                urp.shadowDistance = 48f;
                urp.msaaSampleCount = 2;
                EditorUtility.SetDirty(urp);
            }
            var sun = new GameObject("暖白主光").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.35f; sun.color = Hex("#FFF3E0");
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.62f; sun.shadowBias = 0.04f;
            sun.transform.rotation = Quaternion.Euler(50f, -28f, 0f);
            var fill = new GameObject("冷色补光").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.42f; fill.color = Hex("#8FC2FF");
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(28f, 150f, 0f);
            BuildPostProcessing();

            var root = new GameObject("亿万娃娃屋").transform;
            var room = root.gameObject.AddComponent<GiantDollRoom>();
            room.targetDollCount = 1800; room.dollBaseRadius = 0.62f;
            BuildRoomShell(root, floor, wall, panel, deepPanel, gold, metal, blueStrip, pinkStrip);
            BuildVault(root, room, deepPanel, gold, metal, pinkStrip, goldStrip, warmStrip);
            BuildChute(root, panel, deepPanel, gold, metal, greenStrip, pinkStrip);
            BuildBackWallShow(root, panel, deepPanel, gold, pinkStrip, blueStrip, goldStrip, warmStrip);
            BuildHangingStars(root, warmStrip, goldStrip, rubber);
            BuildNeonLights(root);
            var crane = BuildCrane(panel, deepPanel, ivory, gold, metal, rubber, warmStrip, blueStrip);
            crane.room = room;

            var cameraGo = new GameObject("Main Camera"); cameraGo.tag = "MainCamera";
            var cam = cameraGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("#090D1C");
            cam.fieldOfView = 46f; cam.nearClipPlane = 0.15f; cam.farClipPlane = 160f; cam.allowHDR = true;
            cameraGo.AddComponent<AudioListener>();
            var data = cameraGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var orbit = cameraGo.AddComponent<OrbitCameraController>(); orbit.crane = crane;
            // 初始机位保留原值（运行时由 OrbitCameraController 接管，默认全景参数不变）。
            cameraGo.transform.position = new Vector3(10, 27, -35); cameraGo.transform.LookAt(new Vector3(1, 5, 0));
            var bootstrap = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            bootstrap.dollRoom = room; bootstrap.craneController = crane; bootstrap.cameraController = orbit;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            // 公司名/产品名关系到 PlayerPrefs 存档路径，保持原值不改。
            PlayerSettings.companyName = "Plush Reserve"; PlayerSettings.productName = "亿万娃娃屋";
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true; PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            AssetDatabase.SaveAssets();
            Debug.Log("场景已重建（夜晚糖果霓虹游乐厅·亿万娃娃屋），尚需物理与画面验收：" + ScenePath);
        }

        /// <summary>房间壳体：物理边界尺寸/位置完全沿用旧版；只更换材质、嵌缝和霓虹轮廓。</summary>
        private static void BuildRoomShell(Transform root, Material floor, Material wall, Material panel, Material deepPanel, Material gold, Material metal, Material blueStrip, Material pinkStrip)
        {
            // 物理边界：地板/后墙/左右围墙/前侧玻璃物理边界保持原位置与尺寸，碰撞体不变。
            Box(root, "承重地板", new Vector3(0, -0.5f, 0), new Vector3(44, 1, 36), floor, true);
            Box(root, "展厅后墙", new Vector3(0, 11, 17.5f), new Vector3(44, 22, 1), wall, true);
            Box(root, "左侧围墙", new Vector3(-21.5f, 6, 0), new Vector3(1, 12, 36), wall, true);
            Box(root, "右侧围墙", new Vector3(21.5f, 6, 0), new Vector3(1, 12, 36), wall, true);
            // 前侧是观察窗：保留物理边界，不用整块透明盒子覆盖画面。
            var front = Box(root, "前侧玻璃物理边界", new Vector3(0, 10, -17.5f), new Vector3(44, 20, 1), panel, true);
            front.GetComponent<Renderer>().enabled = false;
            Box(root, "前侧观察窗基座", new Vector3(0, 0.4f, -17.15f), new Vector3(43, 0.8f, 0.32f), deepPanel, false);
            Box(root, "前侧细铜边", new Vector3(0, 0.84f, -17.15f), new Vector3(43, 0.07f, 0.35f), gold, false);
            NeonBox(root, "观察窗青色霓虹", new Vector3(0f, 0.72f, -17.33f), new Vector3(43f, 0.05f, 0.05f), blueStrip);

            // 地板嵌缝：位置沿用原网格，线宽略加粗让暗场下仍能读出地砖。
            for (int x = -18; x <= 18; x += 6)
                Box(root, "地板嵌缝_X" + x, new Vector3(x, 0.005f, 0), new Vector3(0.05f, 0.012f, 34), panel, false);
            for (int z = -12; z <= 12; z += 6)
                Box(root, "地板嵌缝_Z" + z, new Vector3(0, 0.005f, z), new Vector3(42, 0.012f, 0.05f), panel, false);

            // 两侧：左粉右青的霓虹轮廓，结构柱/柱脚/龙门侧轨沿用原位置。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Material neon = sign < 0 ? pinkStrip : blueStrip;
                NeonBox(root, "侧面上沿光带" + sign, new Vector3(sign * 20.9f, 11.2f, 0f), new Vector3(0.07f, 0.12f, 33.5f), neon);
                NeonBox(root, "侧墙底部霓虹" + sign, new Vector3(sign * 20.93f, 0.55f, 0f), new Vector3(0.06f, 0.07f, 33f), neon);
                for (int z = -16; z <= 16; z += 32)
                {
                    Box(root, "结构柱" + sign + z, new Vector3(sign * 20.6f, 9.8f, z), new Vector3(0.65f, 19.6f, 0.65f), panel, false);
                    Box(root, "柱脚镶边" + sign + z, new Vector3(sign * 20.6f, 1.2f, z), new Vector3(0.72f, 0.06f, 0.72f), gold, false);
                    if (z > 0) NeonBox(root, "立柱霓虹" + sign, new Vector3(sign * 20.6f, 10.4f, 15.64f), new Vector3(0.08f, 16.5f, 0.07f), neon);
                }
                Box(root, "龙门侧轨" + sign, new Vector3(sign * 20.3f, 19.6f, 0f), new Vector3(0.6f, 0.55f, 34f), metal, false);
            }
        }

        private static void BuildVault(Transform parent, GiantDollRoom room, Material deepPanel, Material gold, Material metal, Material pinkStrip, Material goldStrip, Material warmStrip)
        {
            var root = new GameObject("目标金库").transform; root.SetParent(parent, false); root.localPosition = new Vector3(0, 0, 16.6f);
            // 金库内衬：滑门打开后露出整面金光（关闭时被门扇挡住）。
            NeonBox(root, "金库内衬金光", new Vector3(0f, 6.2f, 0.34f), new Vector3(12.3f, 12.05f, 0.06f), goldStrip);

            // 金库框保持原有尺寸和位置，材质改为鎏金。
            Box(root, "金库顶框", new Vector3(0, 13, 0), new Vector3(14.6f, 0.7f, 0.5f), gold, false);
            Box(root, "金库左框", new Vector3(-6.65f, 6.5f, 0), new Vector3(0.7f, 13f, 0.5f), gold, false);
            Box(root, "金库右框", new Vector3(6.65f, 6.5f, 0), new Vector3(0.7f, 13f, 0.5f), gold, false);
            // 金库霓虹描边：左右框面粉色竖条 + 顶框金色横条（贴框正面，避免与招牌互相遮挡）。
            NeonBox(root, "金库霓虹左", new Vector3(-6.65f, 6.3f, -0.29f), new Vector3(0.08f, 12.3f, 0.06f), pinkStrip);
            NeonBox(root, "金库霓虹右", new Vector3(6.65f, 6.3f, -0.29f), new Vector3(0.08f, 12.3f, 0.06f), pinkStrip);
            NeonBox(root, "金库霓虹上", new Vector3(0f, 12.58f, -0.29f), new Vector3(13.2f, 0.08f, 0.06f), goldStrip);

            // 门扇：位置/尺寸必须保持 GiantDollRoom.ApplyVaultPose 的滑门行程（±3.1 → ±8.8）。
            room.vaultDoorLeft = Box(root, "左侧门扇", new Vector3(-3.1f, 6.2f, -0.08f), new Vector3(6.1f, 12.2f, 0.35f), deepPanel, false).transform;
            room.vaultDoorRight = Box(root, "右侧门扇", new Vector3(3.1f, 6.2f, -0.08f), new Vector3(6.1f, 12.2f, 0.35f), deepPanel, false).transform;
            Box(root, "门缝铜线", new Vector3(0, 6.2f, -0.3f), new Vector3(0.05f, 12f, 0.06f), gold, false);

            // 品牌灯牌：挂在金库门上部（y 10.05–12.15）。默认 43° 俯角 + HUD 顶栏(顶部约 100px) 下完整可见；
            // 深色底板 + 金色上下沿 + 粉色侧边 + 两排暖光灯珠 + 站酷快乐体中文大字。
            Box(root, "招牌底板", new Vector3(0f, 11.1f, -0.42f), new Vector3(12.4f, 2.1f, 0.16f), deepPanel, false);
            Box(root, "招牌金边_上", new Vector3(0f, 12.19f, -0.50f), new Vector3(12.6f, 0.08f, 0.10f), gold, false);
            Box(root, "招牌金边_下", new Vector3(0f, 10.01f, -0.50f), new Vector3(12.6f, 0.08f, 0.10f), gold, false);
            NeonBox(root, "招牌粉边_左", new Vector3(-6.24f, 11.1f, -0.50f), new Vector3(0.08f, 2.1f, 0.10f), pinkStrip);
            NeonBox(root, "招牌粉边_右", new Vector3(6.24f, 11.1f, -0.50f), new Vector3(0.08f, 2.1f, 0.10f), pinkStrip);
            for (int row = 0; row < 2; row++)
            {
                float y = row == 0 ? 11.99f : 10.21f;
                for (int i = 0; i < 11; i++)
                    NeonSphere(root, "招牌灯珠" + (row == 0 ? "上" : "下") + i, new Vector3(-5.0f + i * 1.0f, y, -0.56f), 0.14f, warmStrip);
            }
            // 品牌名 5 个字均在站酷快乐体字集中；标语与说明文字用 Noto 保证不缺字。
            WorldText(root, "招牌主标题", "亿万娃娃屋", new Vector3(0f, 11.0f, -0.54f), 1.55f, Hex("#FFF0D6"), new Vector2(12f, 1.8f), true);

            // 目标文字紧贴锁轮上方，且整体高于娃娃堆背沿的屏幕投影，避免被堆顶挡住；主金额用站酷快乐体。
            WorldText(root, "目标前缀", "逃离目标", new Vector3(0, 9.58f, -0.36f), 0.42f, Hex("#FFE9C2"), new Vector2(8, 0.8f));
            WorldText(root, "目标金额", "¥100,000,000", new Vector3(0, 8.92f, -0.36f), 0.95f, Hex("#FFD166"), new Vector2(12.2f, 1.3f), true);

            // 锁轮：金色圆盘 + 钢色轮辐/轮毂 + 粉色轮灯（圆心由 7.6 下移到 7.35，给目标金额让位，仍在默认视角清晰可见）。
            var disc = Primitive(root, "金库锁轮", PrimitiveType.Cylinder, new Vector3(0, 7.35f, -0.45f), new Vector3(2.1f, 0.08f, 2.1f), gold, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 3; i++)
                RotatedPrimitive(root, "锁轮辐条" + i, PrimitiveType.Cube, new Vector3(0, 7.35f, -0.565f), new Vector3(1.9f, 0.12f, 0.07f), metal, 0f, 0f, i * 60f);
            var hub = Primitive(root, "锁轮轮毂", PrimitiveType.Cylinder, new Vector3(0, 7.35f, -0.6f), new Vector3(0.82f, 0.08f, 0.82f), metal, false);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                NeonSphere(root, "锁轮灯" + i, new Vector3(Mathf.Cos(a) * 0.78f, 7.35f + Mathf.Sin(a) * 0.78f, -0.56f), 0.16f, pinkStrip);
            }

            // 金库暖光：GiantDollRoom 会在开门时把 intensity 从 1.5 提到 5；这里只定初始 1.5、颜色、范围与更靠近门面的位置。
            var glow = new GameObject("金库暖光").AddComponent<Light>();
            glow.transform.SetParent(root, false);
            glow.transform.localPosition = new Vector3(0, 9.0f, -2.0f);
            glow.type = LightType.Point; glow.range = 16f; glow.intensity = 1.5f; glow.color = Hex("#FFD08A");
            glow.shadows = LightShadows.None; glow.renderMode = LightRenderMode.ForcePixel;
            room.vaultGlowLight = glow;
        }

        private static void BuildChute(Transform parent, Material panel, Material deepPanel, Material gold, Material metal, Material greenStrip, Material pinkStrip)
        {
            var root = new GameObject("实际收货口").transform; root.SetParent(parent, false); root.position = GiantDollRoom.ChuteCenter;
            float w = GiantDollRoom.ChuteWidth, d = GiantDollRoom.ChuteDepth, h = GiantDollRoom.ChuteRimHeight;
            Box(root, "收货底板", new Vector3(0, 0.06f, 0), new Vector3(w - 0.4f, 0.12f, d - 0.4f), deepPanel, false);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                // 四面挡板保持原尺寸/位置与碰撞体：收货口尺寸、位置与物理边界不变。
                Box(root, "挡板Z" + sign, new Vector3(0, h / 2f, sign * d / 2f), new Vector3(w + 0.4f, h, 0.4f), panel, true);
                Box(root, "挡板X" + sign, new Vector3(sign * w / 2f, h / 2f, 0), new Vector3(0.4f, h, d + 0.4f), panel, true);
                Box(root, "铜框Z" + sign, new Vector3(0, h + 0.05f, sign * d / 2f), new Vector3(w + 0.5f, 0.1f, 0.5f), gold, false);
                Box(root, "铜框X" + sign, new Vector3(sign * w / 2f, h + 0.05f, 0), new Vector3(0.5f, 0.1f, d + 0.5f), gold, false);
                // 出口改绿色霓虹：四边内沿 + 侧沿。
                NeonBox(root, "内沿光带" + sign, new Vector3(0, h - 0.15f, sign * (d / 2f - 0.22f)), new Vector3(w - 0.4f, 0.04f, 0.04f), greenStrip);
                NeonBox(root, "内沿侧灯" + sign, new Vector3(sign * (w / 2f - 0.22f), h - 0.15f, 0), new Vector3(0.04f, 0.04f, d - 0.4f), greenStrip);
            }
            // 出口霓虹牌：两立柱落在后挡板上，牌面悬在挡板后上方，不占收货口内部空间，全部无碰撞体。
            var signRoot = new GameObject("出口霓虹牌").transform; signRoot.SetParent(root, false);
            signRoot.localPosition = new Vector3(0f, 4.25f, d / 2f + 0.32f);
            Box(signRoot, "出口牌底板", Vector3.zero, new Vector3(4.5f, 1.55f, 0.16f), deepPanel, false);
            NeonBox(signRoot, "出口牌绿边左", new Vector3(-2.2f, 0f, -0.11f), new Vector3(0.07f, 1.5f, 0.05f), greenStrip);
            NeonBox(signRoot, "出口牌绿边右", new Vector3(2.2f, 0f, -0.11f), new Vector3(0.07f, 1.5f, 0.05f), greenStrip);
            NeonBox(signRoot, "出口牌绿边上", new Vector3(0f, 0.775f, -0.11f), new Vector3(4.47f, 0.07f, 0.05f), greenStrip);
            NeonBox(signRoot, "出口牌绿边下", new Vector3(0f, -0.775f, -0.11f), new Vector3(4.47f, 0.07f, 0.05f), greenStrip);
            WorldText(signRoot, "出口标识", "出口", new Vector3(0f, 0.22f, -0.13f), 0.9f, Hex("#B8FFE8"), new Vector2(4.2f, 1.0f), true);
            WorldText(signRoot, "入仓标识", "入仓口", new Vector3(0f, -0.4f, -0.13f), 0.38f, Hex("#FFF0D6"), new Vector2(4.2f, 0.5f));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(root, "出口牌立柱" + sign, new Vector3(sign * 1.75f, 3.03f, d / 2f + 0.16f), new Vector3(0.11f, 0.88f, 0.11f), metal, false);
                NeonSphere(signRoot, "出口牌粉灯" + sign, new Vector3(sign * 2.36f, 0.35f, -0.02f), 0.16f, pinkStrip);
            }
        }

        /// <summary>后墙：高位大标语 + 目标说明 + 圆点灯牌 + 竖向霓虹与踢脚霓虹。品牌大字灯牌挂在金库门上方（见 BuildVault）；
        /// 默认 43° 俯角 + HUD 顶栏(顶部约 100px) 下：主招牌(y≈11.0)、目标金额(y≈8.9)、锁轮(y≈7.35) 与两块圆点灯牌可见；
        /// 后墙高位标语(y≈15.55)与目标说明(y≈14.2)在压低俯角时可见。</summary>
        private static void BuildBackWallShow(Transform root, Material panel, Material deepPanel, Material gold, Material pinkStrip, Material blueStrip, Material goldStrip, Material warmStrip)
        {
            // 后墙高位大标语：上下粉/青霓虹横条夹住；标语 16 字用 Noto 保证不缺字、可读（站酷快乐体缺「山/凑/齐」）。
            WorldText(root, "后墙大标语", "抓空整座娃娃山，凑齐一亿就逃跑", new Vector3(0f, 15.55f, 16.76f), 0.95f, Hex("#FFD166"), new Vector2(22f, 1.6f));
            NeonBox(root, "后墙标语上沿", new Vector3(0f, 16.35f, 16.80f), new Vector3(17.5f, 0.07f, 0.08f), blueStrip);
            NeonBox(root, "后墙标语下沿", new Vector3(0f, 14.78f, 16.80f), new Vector3(17.5f, 0.07f, 0.08f), pinkStrip);
            WorldText(root, "目标说明", "凑齐一亿，金库开门", new Vector3(0f, 14.2f, 16.76f), 0.48f, Hex("#FFF0D6"), new Vector2(18f, 0.8f));

            // 后墙竖向霓虹（粉条夹金库、青条靠两侧）与避开金库门洞的底部踢脚霓虹。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Box(root, "后墙立柱饰条" + sign, new Vector3(sign * 19.4f, 11f, 16.9f), new Vector3(0.22f, 21f, 0.14f), panel, false);
                NeonBox(root, "后墙粉色霓虹" + sign, new Vector3(sign * 9.4f, 10.4f, 16.86f), new Vector3(0.09f, 19.4f, 0.09f), pinkStrip);
                NeonBox(root, "后墙青色霓虹" + sign, new Vector3(sign * 15.9f, 10.4f, 16.86f), new Vector3(0.09f, 19.4f, 0.09f), blueStrip);
                NeonBox(root, "后墙底部霓虹" + sign, new Vector3(sign * 14.6f, 0.55f, 16.88f), new Vector3(13.6f, 0.07f, 0.07f), sign < 0 ? pinkStrip : blueStrip);
            }
            NeonBox(root, "后墙高位霓虹", new Vector3(0f, 20.6f, 16.80f), new Vector3(41f, 0.08f, 0.08f), blueStrip);

            // 圆点灯牌：金圈 + 深色盘 + 一圈暖光灯珠 + 中文短词「抓空 / 一亿」，框住金库两翼；y=8.8 让默认镜头里两块灯牌基本完整露出。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float cx = sign * 12.35f, cy = 8.8f;
                RotatedPrimitive(root, "圆点灯牌外圈" + sign, PrimitiveType.Cylinder, new Vector3(cx, cy, 16.90f), new Vector3(3.36f, 0.04f, 3.36f), gold, 90f, 0f, 0f);
                RotatedPrimitive(root, "圆点灯牌盘面" + sign, PrimitiveType.Cylinder, new Vector3(cx, cy, 16.85f), new Vector3(3.0f, 0.03f, 3.0f), deepPanel, 90f, 0f, 0f);
                for (int i = 0; i < 10; i++)
                {
                    float a = (i * 36f + 18f) * Mathf.Deg2Rad;
                    NeonSphere(root, "圆点灯牌灯珠" + sign + "_" + i, new Vector3(cx + Mathf.Cos(a) * 1.34f, cy + Mathf.Sin(a) * 1.34f, 16.77f), 0.17f, warmStrip);
                }
                WorldText(root, "圆点灯牌字" + sign, sign < 0 ? "抓空" : "一亿", new Vector3(cx, cy, 16.75f), 0.78f, sign < 0 ? Hex("#9EEBFF") : Hex("#FFD166"), new Vector2(2.6f, 1.2f), true);
            }
        }

        /// <summary>少量悬挂星点：细吊线 + 两片交叉金色灯条 + 暖白星芯，落在画面上缘两侧，不挡娃娃堆。</summary>
        private static void BuildHangingStars(Transform root, Material warm, Material goldGlow, Material dark)
        {
            // 左右高度不同是为了抵消透视：默认镜头里左远右近，世界 y 较低才不会跑到画面上缘外；目标都落在 HUD 顶栏下方。
            Vector3[] positions =
            {
                new Vector3(-17.6f, 12.2f, 11.0f), new Vector3(-14.2f, 13.2f, 8.8f), new Vector3(-18.6f, 13.8f, 5.4f),
                new Vector3(17.4f, 15.6f, 10.4f), new Vector3(14.4f, 16.2f, 8.4f), new Vector3(18.4f, 14.3f, 5.0f)
            };
            float[] sizes = { 0.64f, 0.5f, 0.42f, 0.64f, 0.5f, 0.42f };
            for (int i = 0; i < positions.Length; i++)
            {
                var p = positions[i]; float len = sizes[i];
                var wire = Box(root, "星点吊线" + i, new Vector3(p.x, (22f + p.y) * 0.5f, p.z), new Vector3(0.035f, 22f - p.y, 0.035f), dark, false);
                NoShadow(wire);
                var star = new GameObject("悬挂星点" + i); star.transform.SetParent(root, false); star.transform.localPosition = p;
                NoShadow(RotatedPrimitive(star.transform, "星芒A", PrimitiveType.Cube, Vector3.zero, new Vector3(len, 0.085f, 0.055f), goldGlow, 0f, 0f, 45f));
                NoShadow(RotatedPrimitive(star.transform, "星芒B", PrimitiveType.Cube, Vector3.zero, new Vector3(0.085f, len, 0.055f), goldGlow, 0f, 0f, 45f));
                NeonSphere(star.transform, "星芯", Vector3.zero, len * 0.3f, warm);
            }
        }

        /// <summary>彩色点光：共 3 盏（粉/青/绿），全部无阴影；金库暖光另由 BuildVault 创建。</summary>
        private static void BuildNeonLights(Transform root)
        {
            PointLight(root, "霓虹粉光", new Vector3(-11.5f, 8.5f, -1.5f), Hex("#FF4D8D"), 38f, 28f);
            PointLight(root, "霓虹青光", new Vector3(11.5f, 9.5f, 3.0f), Hex("#45D7FF"), 40f, 28f);
            PointLight(root, "出口绿光", new Vector3(-15.5f, 5.4f, -7.0f), Hex("#42E3B0"), 14f, 15f);
        }

        private static Light PointLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point; light.color = color; light.intensity = intensity; light.range = range;
            light.shadows = LightShadows.None; light.renderMode = LightRenderMode.ForcePixel;
            return light;
        }

        /// <summary>天车/小车：奶油白机身 + 金边 + 钢/深色结构，位置由 CraneController 运行时驱动，节点名保持旧版。</summary>
        private static CraneController BuildCrane(Material panel, Material deepPanel, Material ivory, Material gold, Material metal, Material rubber, Material warmStrip, Material blueStrip)
        {
            var craneGo = new GameObject("龙门天车");
            var crane = craneGo.AddComponent<CraneController>();
            // room / bridgeTransform / trolleyTransform / cableTransform 由 BuildMainScene 补齐，字段名与旧版一致。
            crane.metalMaterial = metal; crane.darkMaterial = deepPanel; crane.accentMaterial = gold; crane.tipMaterial = rubber;
            var bridge = new GameObject("移动横梁").transform; bridge.SetParent(craneGo.transform, false); crane.bridgeTransform = bridge;
            Box(bridge, "横梁主结构", Vector3.zero, new Vector3(40.5f, 0.48f, 0.85f), panel, false);
            Box(bridge, "横梁饰带", new Vector3(0, 0.27f, 0), new Vector3(40.4f, 0.06f, 0.88f), gold, false);
            NeonBox(bridge, "横梁青色霓虹", new Vector3(0f, -0.02f, -0.44f), new Vector3(40.2f, 0.05f, 0.04f), blueStrip);
            var trolley = new GameObject("轨道电动小车").transform; trolley.SetParent(craneGo.transform, false); crane.trolleyTransform = trolley;
            Box(trolley, "小车机身", Vector3.zero, new Vector3(2.2f, 0.65f, 1.5f), ivory, false);
            Box(trolley, "小车金边", new Vector3(0, 0.27f, 0), new Vector3(2.24f, 0.07f, 1.54f), gold, false);
            Box(trolley, "小车散热格栅", new Vector3(0, -0.1f, -0.76f), new Vector3(1.5f, 0.28f, 0.04f), rubber, false);
            WorldText(trolley, "小车编号", "01", new Vector3(0, 0.12f, -0.80f), 0.22f, Hex("#23214A"), new Vector2(1.2f, 0.4f), true);
            NeonSphere(trolley, "小车车灯L", new Vector3(-0.82f, 0.05f, -0.80f), 0.16f, warmStrip);
            NeonSphere(trolley, "小车车灯R", new Vector3(0.82f, 0.05f, -0.80f), 0.16f, warmStrip);
            var cable = Primitive(craneGo.transform, "卷扬钢索", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.06f, 1, 0.06f), metal, false);
            crane.cableTransform = cable.transform;
            return crane;
        }

        private static void BuildPostProcessing()
        {
            string path = "Assets/Settings/CatchDollPostProfile.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            // 重复重建时先清理旧 VolumeComponent，避免组件和子资产累积。
            foreach (var old in p.components.ToArray()) { p.components.Remove(old); Object.DestroyImmediate(old, true); }
            // Bloom：阈值 1.15 只让自发光霓虹/灯珠/金库金光起晕，娃娃本体受光低于阈值不被糊；强度比旧版 0.16 明显提高。
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.value = 1.15f; bloom.intensity.value = 0.55f; bloom.scatter.value = 0.62f;
            bloom.highQualityFiltering.value = true;
            // ACES：糖果色更通透；曝光 +0.35、对比 +12、饱和 +14 抵消 ACES 对高饱和色的压缩。
            var tone = p.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
            var color = p.Add<ColorAdjustments>(true); color.postExposure.value = 0.35f; color.contrast.value = 12f; color.saturation.value = 14f;
            var vig = p.Add<Vignette>(true); vig.intensity.value = 0.22f; vig.smoothness.value = 0.45f; vig.color.value = new Color(0.02f, 0.01f, 0.04f, 1f);
            foreach (var component in p.components) if (!AssetDatabase.Contains(component)) AssetDatabase.AddObjectToAsset(component, p);
            EditorUtility.SetDirty(p);
            var volume = new GameObject("亿万娃娃屋后处理").AddComponent<Volume>(); volume.isGlobal = true; volume.sharedProfile = p;
        }

        /// <summary>世界空间文字；display=true 时优先用站酷快乐体（缺字由 Noto 回退），否则用 Noto 正文。</summary>
        private static void WorldText(Transform parent, string name, string text, Vector3 pos, float fontSize, Color color, Vector2 size, bool display = false)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = display ? DisplayFont() : TMP_Settings.defaultFontAsset;
            tmp.text = text; tmp.fontSize = fontSize * 10f; tmp.color = TmpColor(color); tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = size; tmp.enableWordWrapping = false;
        }

        /// <summary>3D TMP 直接把颜色写进顶点色，线性工程里按 sRGB 原值写入会被当成线性而发白；这里转成线性，让屏幕色接近色板。</summary>
        private static Color TmpColor(Color sRGB) { return QualitySettings.activeColorSpace == ColorSpace.Linear ? sRGB.linear : sRGB; }

        private static TMP_FontAsset DisplayFont()
        {
            var font = Resources.Load<TMP_FontAsset>("Fonts/ZCOOLKuaiLe_SDF");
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

        private static Material Material(string name, string hex, float metallic, float smooth, float emission = 0)
        {
            string path = MatDir + "/" + name + ".mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", Hex(hex)); mat.SetFloat("_Metallic", metallic); mat.SetFloat("_Smoothness", smooth); mat.enableInstancing = true;
            if (emission > 0) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Hex(hex) * emission); } else { mat.DisableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Color.black); }
            EditorUtility.SetDirty(mat); return mat;
        }

        private static void EnsureShaderMaterial(string shaderName, string path)
        {
            var shader = Shader.Find(shaderName); if (shader == null) throw new System.InvalidOperationException("缺失着色器：" + shaderName);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path); if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); } else mat.shader = shader;
            mat.enableInstancing = true; EditorUtility.SetDirty(mat);
        }

        private static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
    }
}
