using System.Collections.Generic;
using UnityEngine;

namespace CatchDoll.World
{
    /// <summary>第一人称手部指姿：Rest 放松微屈 / Ready 准备微展 / Grip 握摇杆球 / Press 按按钮。</summary>
    public enum FirstPersonHandPose { Rest = 0, Ready = 1, Grip = 2, Press = 3 }

    /// <summary>第一人称手部的一个可渲染部件：节点名 / 材质键（由构建器映射到调色板）/ 资产名（ASCII）/ 纯几何数据。</summary>
    public sealed class HandMeshPart
    {
        public string name;
        public string materialKey;
        public string assetName;
        public Vector3[] vertices;
        public Vector3[] normals;
        public int[] triangles;
        /// <summary>true = 随指姿变化（手套 / 掌纹），每个指姿各有一份；false = 共享部件（只在 Rest 那次生成/挂接）。</summary>
        public bool poseDependent;
    }

    /// <summary>
    /// 第一人称 Player 手部程序化建模工厂（奶油草莓风：奶油软手套 + 草莓粉宽罗纹袖口 + 蝴蝶结 + 小草莓挂饰）。
    /// <para>设计：手部本体用隐式曲面（SDF）雕刻：掌/掌根/大鱼际/小鱼际/掌指关节 + 4 指各 3 节（长度/粗细/弯曲渐变、微张开）
    /// + 拇指 2 节（虎口过渡、自然内收）；用 Surface Nets 提取平滑闭合网格并从 SDF 梯度取解析法线（无球形拼接感）。
    /// 指腹（蜜桃红晕）、指甲（奶白粉釉）、掌纹、手套缝线、手背草莓绣章、袖口卷边、罗纹袖口、蝴蝶结、小草莓挂饰、衣袖为参数化圆角体/放样体。</para>
    /// <para>坐标：全部输出在「手部锚点」root 局部坐标（+Z 朝手指前向、+Y 手背朝上、+X 画面右）。
    /// 右手拇指朝 -X（朝画面中心/内侧），左手整体按 X 镜像并校正绕序。armDir = 手腕指向肘部的单位向量（袖口/衣袖沿它向画面外延伸）。</para>
    /// <para>纯几何计算（只用 Vector3/Quaternion/Mathf），可在离线 harness 中直接生成网格数据 / 预览；不产生碰撞、不投影由构建器设置。</para>
    /// </summary>
    public static class FirstPersonHandMeshFactory
    {
        // ============================================================================================
        //  调参常量
        // ============================================================================================

        // 手套 SDF 采样网格（cell 越小越圆润、三角形越多；0.0038m ≈ 8~10k 三角形/手/指姿）
        private const float GloveCell = 0.0038f;
        private static readonly Vector3 GloveMin = new Vector3(-0.114f, -0.080f, -0.064f);
        private static readonly Vector3 GloveMax = new Vector3(0.080f, 0.036f, 0.186f);

        // 手整体姿态（root 局部）：手指略向上、略向内侧，手背略向画面中心倾斜（让手背草莓绣章与袖口更可见）
        private const float HandPitchUp = 6f;
        private const float HandYawIn = 7f;
        private const float HandRoll = 4f;

        // 袖口 / 衣袖尺寸（沿 armDir 的距离 t，单位米）
        private const int CuffRibCount = 18;
        private const int CuffSegs = 72;
        private const int SleeveSegs = 44;

        // 握杆时摇杆球心在右手标准手型（手腕原点、+Z 指前、+Y 手背、-X 拇指侧）里的位置；
        // 球心在掌下略偏前：掌心压住球顶，四指顺着球面弧度向前下包住球肩/球面（三节都可见）、拇指在对侧对压。
        private static readonly Vector3 GripBallCanonical = new Vector3(0.0f, -0.120f, 0.050f);

        private struct FingerPath
        {
            public Vector3 p0, p1, p2, p3;
            public float r0, r1, r2, rt;
        }

        private struct ThumbPath
        {
            public Vector3 p0, p1, p2;
            public float r0, r1, rt;
        }

        // 当前指姿（ConfigurePose 设置；构建时单线程使用）。
        private static FingerPath[] _fingers;
        private static ThumbPath _thumb;

        // ============================================================================================
        //  对外入口
        // ============================================================================================

        private static Quaternion HandRot(bool rightSide)
        {
            return Quaternion.Euler(-HandPitchUp, rightSide ? -HandYawIn : HandYawIn, rightSide ? HandRoll : -HandRoll);
        }

        /// <summary>握杆时摇杆球心应位于 arm-root 局部的位置（与 Grip 指姿配套；控制器用它把手对齐到摇杆球）。</summary>
        public static Vector3 GripAnchorLocal(bool rightSide)
        {
            Vector3 c = GripBallCanonical;
            if (!rightSide) c.x = -c.x;
            return HandRot(rightSide) * c;
        }

        /// <summary>按键时按钮顶面接触点（食/中指指腹下缘，Press 指姿）应位于 arm-root 局部的位置。</summary>
        public static Vector3 PressAnchorLocal(bool rightSide)
        {
            ConfigurePose(FirstPersonHandPose.Press);
            FingerPath fi = _fingers[0], fm = _fingers[1];
            Vector3 c = (fi.p3 + fm.p3) * 0.5f;
            c.y -= Mathf.Lerp(fi.rt, fm.rt, 0.5f) * 0.85f;
            c.z += 0.003f;
            if (!rightSide) c.x = -c.x;
            return HandRot(rightSide) * c;
        }

        /// <summary>
        /// 生成一只手的全部网格部件（右手 true / 左手 false）。armDir：手腕指向肘部的单位向量；armLength：手腕到肘部距离。
        /// pose：指姿（Rest 放松微屈 / Ready 准备微展 / Grip 握摇杆球 / Press 按按钮）；随指姿变化的只有「手套」「掌纹」两个部件
        /// （part.poseDependent = true，资产名带指姿后缀），其余（袖口/蝴蝶结/挂饰/绣章/衣袖）与指姿无关。
        /// 构建器对每个指姿调用一次、只取 poseDependent 部件或（Rest 那次）取全部共享部件。
        /// </summary>
        public static List<HandMeshPart> BuildHand(bool rightSide, Vector3 armDir, float armLength, FirstPersonHandPose pose = FirstPersonHandPose.Rest)
        {
            if (armDir.sqrMagnitude < 1e-8f) armDir = new Vector3(rightSide ? 0.39f : -0.39f, -0.48f, -0.78f);
            armDir.Normalize();
            if (armLength < 0.25f) armLength = 0.55f;
            float side = rightSide ? 1f : -1f;
            Quaternion handRot = HandRot(rightSide);
            string poseTag = pose.ToString();

            // ---- 随指姿变化的部件：手套 + 掌纹/指节纹/指尖同色缝线 ----
            ConfigurePose(pose);
            var glove = new PartBuffer("手套", "glove", "Glove_" + poseTag, true);
            var palmLines = new PartBuffer("掌纹", "gloveShade", "PalmLines_" + poseTag, true);
            BuildGlove(glove);
            BuildPalmLines(palmLines);

            // ---- 与指姿无关的部件（以 Rest 手型取手背曲面做绣章投影）----
            ConfigurePose(FirstPersonHandPose.Rest);
            var stitches = new PartBuffer("绣章缝线", "stitch", "PatchStitches", true);
            var patchRim = new PartBuffer("绣章描边", "pinkDeep", "PatchRim", true);
            var patchBack = new PartBuffer("绣章底", "pinkSoft", "PatchBacking", true);
            var patchBerry = new PartBuffer("绣章草莓", "strawberry", "PatchBerry", true);
            var patchLeaves = new PartBuffer("绣章叶", "leaf", "PatchLeaves", true);
            var patchSeeds = new PartBuffer("绣章籽", "butter", "PatchSeeds", true);
            var cuffRoll = new PartBuffer("袖口卷边", "cream", "CuffRoll", false);
            var cuffFold = new PartBuffer("袖口折影", "ribShade", "CuffFold", false);
            var cuff = new PartBuffer("袖口", "pink", "CuffRib", false);
            var bow = new PartBuffer("蝴蝶结", "bow", "CuffBow", false);
            var bowWrap = new PartBuffer("蝴蝶结带", "bowDeep", "CuffBowWrap", false);
            var charmRing = new PartBuffer("袖扣金环", "butter", "CharmRing", false);
            var charmBerry = new PartBuffer("袖扣草莓", "strawberry", "CharmBerry", false);
            var charmLeaves = new PartBuffer("袖扣叶", "leaf", "CharmLeaves", false);
            var sleeve = new PartBuffer("衣袖", "handSleeve", "Sleeve", false);

            BuildGloveSeamsAndPatch(stitches, patchRim, patchBack, patchBerry, patchLeaves, patchSeeds);
            BuildCuffAndSleeve(cuffRoll, cuffFold, cuff, sleeve, armDir, armLength);
            BuildBowAndCharm(bow, bowWrap, charmRing, charmBerry, charmLeaves, armDir, side);

            var parts = new List<PartBuffer>
            {
                glove, palmLines, stitches, patchRim, patchBack, patchBerry, patchLeaves, patchSeeds,
                cuffRoll, cuffFold, cuff, bow, bowWrap, charmRing, charmBerry, charmLeaves, sleeve
            };
            var result = new List<HandMeshPart>(parts.Count);
            for (int i = 0; i < parts.Count; i++)
            {
                HandMeshPart part = FinalizePart(parts[i], rightSide, handRot);
                if (part != null && part.triangles.Length > 0)
                {
                    part.poseDependent = parts[i].name == "手套" || parts[i].name == "掌纹";
                    result.Add(part);
                }
            }
            return result;
        }

        // ============================================================================================
        //  手部 SDF（右手标准坐标系：+X 小指侧、-X 拇指侧、+Y 手背、+Z 手指前向；手腕中心为原点）
        // ============================================================================================

        /// <summary>按指姿配置 4 指（食指/中指/无名指/小指）+ 拇指的路径与粗细（手型比例：指长 7.0–9.6cm、半径 1.17–1.39cm、指根间距 22–24mm；拇指 2 节加长）。</summary>
        private static void ConfigurePose(FirstPersonHandPose pose)
        {
            // 指径 +9%（去掉"细长香肠感"）、指根间距 26–28mm（加粗后仍保留指缝）、指尖更圆
            float[] baseX = { -0.0415f, -0.0138f, 0.0150f, 0.0408f };
            float[] baseY = { 0.0008f, 0.0024f, 0.0014f, -0.0022f };
            float[] baseZ = { 0.0585f, 0.0625f, 0.0605f, 0.0545f };
            float[] lengths = { 0.086f, 0.096f, 0.088f, 0.070f };
            float[] radii = { 0.0148f, 0.0154f, 0.0145f, 0.0130f };
            float[] yaws, pitches, bend1, bend2;
            switch (pose)
            {
                case FirstPersonHandPose.Ready:
                    // 准备：微展、略向前（比 Rest 直一些，像要伸手去够）
                    yaws = new float[] { -6.0f, -2.0f, 2.5f, 7.0f };
                    pitches = new float[] { 5.0f, 6.0f, 7.0f, 9.0f };
                    bend1 = new float[] { 14f, 15f, 16f, 18f };
                    bend2 = new float[] { 10f, 11f, 12f, 13f };
                    break;
                case FirstPersonHandPose.Grip:
                    // 握杆：掌心压在摇杆球顶，四指沿球面弧度向前下包（三节共 ~82°，可看见指节/指尖搭在球肩与球面）、略收拢；拇指对掌扣住球侧
                    yaws = new float[] { -7.0f, -2.2f, 2.6f, 8.2f };
                    pitches = new float[] { 14.0f, 15.0f, 16.0f, 17.0f };
                    bend1 = new float[] { 38f, 40f, 41f, 42f };
                    bend2 = new float[] { 30f, 31f, 31f, 30f };
                    break;
                case FirstPersonHandPose.Press:
                    // 按键：食/中指下压（近节下倾、中远节微屈形成指腹压面），无名指/小指蜷起避让，拇指内收
                    yaws = new float[] { -5.0f, -1.0f, 3.0f, 8.0f };
                    pitches = new float[] { 22f, 24f, 34f, 36f };
                    bend1 = new float[] { 14f, 15f, 42f, 44f };
                    bend2 = new float[] { 8f, 9f, 30f, 32f };
                    break;
                default: // Rest：自然放松、微屈
                    yaws = new float[] { -5.5f, -1.5f, 2.5f, 7.0f };
                    pitches = new float[] { 8.0f, 10.0f, 11.0f, 13.0f };
                    bend1 = new float[] { 24f, 26f, 28f, 30f };
                    bend2 = new float[] { 18f, 20f, 21f, 22f };
                    break;
            }
            _fingers = new FingerPath[4];
            for (int i = 0; i < 4; i++)
                _fingers[i] = MakeFinger(new Vector3(baseX[i], baseY[i], baseZ[i]), yaws[i], pitches[i], bend1[i], bend2[i], lengths[i], radii[i]);

            // 拇指 2 节（加长 + 指节；随指姿内收/对掌）
            float ty1, tp1, ty2, tp2, tl1, tl2, tr0, tr1, trt;
            switch (pose)
            {
                case FirstPersonHandPose.Ready: ty1 = -57f; tp1 = 4f; ty2 = -40f; tp2 = 16f; tl1 = 0.038f; tl2 = 0.034f; tr0 = 0.0185f; tr1 = 0.0161f; trt = 0.0128f; break;
                case FirstPersonHandPose.Grip: ty1 = -66f; tp1 = 26f; ty2 = -42f; tp2 = 52f; tl1 = 0.040f; tl2 = 0.036f; tr0 = 0.0188f; tr1 = 0.0164f; trt = 0.0130f; break;
                case FirstPersonHandPose.Press: ty1 = -52f; tp1 = 24f; ty2 = -32f; tp2 = 46f; tl1 = 0.038f; tl2 = 0.032f; tr0 = 0.0183f; tr1 = 0.0157f; trt = 0.0126f; break;
                default: ty1 = -55f; tp1 = 8f; ty2 = -36f; tp2 = 24f; tl1 = 0.038f; tl2 = 0.034f; tr0 = 0.0183f; tr1 = 0.0159f; trt = 0.0128f; break;
            }
            _thumb.p0 = new Vector3(-0.0380f, -0.0080f, 0.0120f);
            Vector3 td0 = Dir(ty1, tp1), td1 = Dir(ty2, tp2);
            _thumb.p1 = _thumb.p0 + td0 * tl1;
            _thumb.p2 = _thumb.p1 + td1 * tl2;
            _thumb.r0 = tr0; _thumb.r1 = tr1; _thumb.rt = trt;
        }

        private static Vector3 Dir(float yawDeg, float pitchDownDeg)
        {
            float y = yawDeg * Mathf.Deg2Rad, p = pitchDownDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(y) * Mathf.Cos(p), -Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
        }

        private static FingerPath MakeFinger(Vector3 basePos, float yaw, float pitch0, float bend1, float bend2, float length, float radius)
        {
            Vector3 d0 = Dir(yaw, pitch0);
            Vector3 d1 = Dir(yaw, pitch0 + bend1);
            Vector3 d2 = Dir(yaw, pitch0 + bend1 + bend2);
            var f = new FingerPath();
            f.p0 = basePos;
            f.p1 = f.p0 + d0 * (length * 0.42f);
            f.p2 = f.p1 + d1 * (length * 0.32f);
            f.p3 = f.p2 + d2 * (length * 0.26f);
            f.r0 = radius; f.r1 = radius * 0.972f; f.r2 = radius * 0.935f; f.rt = radius * 0.900f;   // 指尖更圆润（不再钝/锥）
            return f;
        }

        private static float SmMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        private static float SdSphere(Vector3 p, Vector3 c, float r) { return (p - c).magnitude - r; }

        private static float SdEllipsoid(Vector3 p, Vector3 c, Vector3 r)
        {
            Vector3 q = p - c;
            float k0 = new Vector3(q.x / r.x, q.y / r.y, q.z / r.z).magnitude;
            float k1 = new Vector3(q.x / (r.x * r.x), q.y / (r.y * r.y), q.z / (r.z * r.z)).magnitude;
            if (k1 < 1e-6f) return -Mathf.Min(r.x, Mathf.Min(r.y, r.z));
            return k0 * (k0 - 1f) / k1;
        }

        private static float SdCapsule(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
        {
            Vector3 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector3.Dot(pa, ba) / Mathf.Max(1e-9f, ba.sqrMagnitude));
            float r = Mathf.Lerp(ra, rb, h);
            return (pa - ba * h).magnitude - r;
        }

        private static float SdRoundBox(Vector3 p, Vector3 c, Vector3 outerHalf, float round)
        {
            Vector3 q = p - c;
            Vector3 h = new Vector3(outerHalf.x - round, outerHalf.y - round, outerHalf.z - round);
            float dx = Mathf.Abs(q.x) - h.x, dy = Mathf.Abs(q.y) - h.y, dz = Mathf.Abs(q.z) - h.z;
            float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f), oz = Mathf.Max(dz, 0f);
            float outside = Mathf.Sqrt(ox * ox + oy * oy + oz * oz);
            float inside = Mathf.Min(Mathf.Max(dx, Mathf.Max(dy, dz)), 0f);
            return outside + inside - round;
        }

        private static float PalmSdf(Vector3 p)
        {
            // 掌体（圆角厚板：宽 10.9cm、厚 4.0cm、长 8.9cm；与加粗后指根/间距匹配）
            float d = SdRoundBox(p, new Vector3(0.0005f, 0.0005f, 0.0320f), new Vector3(0.0545f, 0.0200f, 0.0445f), 0.0135f);
            // 大鱼际（拇指侧掌丘，给虎口/拇指根过渡；略收小避免掌心轮廓呈"心形"）
            d = SmMin(d, SdEllipsoid(p, new Vector3(-0.0310f, -0.0040f, 0.0185f), new Vector3(0.0215f, 0.0156f, 0.0245f)), 0.016f);
            // 小鱼际（小指侧掌丘）
            d = SmMin(d, SdEllipsoid(p, new Vector3(0.0345f, -0.0035f, 0.0230f), new Vector3(0.0188f, 0.0144f, 0.0235f)), 0.016f);
            // 掌根
            d = SmMin(d, SdEllipsoid(p, new Vector3(0.0f, 0.0005f, -0.0010f), new Vector3(0.0382f, 0.0204f, 0.0240f)), 0.018f);
            // 手腕（穿入袖口；收窄）
            d = SmMin(d, SdCapsule(p, new Vector3(0.0f, 0.0f, -0.006f), new Vector3(0.0f, 0.0f, -0.030f), 0.0300f, 0.0280f), 0.016f);
            // 手背四条浅掌骨/肌腱起伏（让手背从腕到指根有自然的扇形筋骨感）
            float[] tendonX = { -0.0290f, -0.0142f, 0.0012f, 0.0165f };
            float[] tendonEndX = { -0.0390f, -0.0136f, 0.0148f, 0.0395f };
            for (int i = 0; i < 4; i++)
                d = SmMin(d, SdCapsule(p, new Vector3(tendonX[i] * 0.72f, 0.0128f, 0.0135f), new Vector3(tendonEndX[i], 0.0134f, 0.0510f), 0.0058f, 0.0064f), 0.011f);
            // 手背掌指关节小丘（4 个，让手背有起伏而非一块板；对齐新指根）
            d = SmMin(d, SdEllipsoid(p, new Vector3(-0.0415f, 0.0110f, 0.0590f), new Vector3(0.0120f, 0.0086f, 0.0110f)), 0.011f);
            d = SmMin(d, SdEllipsoid(p, new Vector3(-0.0138f, 0.0128f, 0.0630f), new Vector3(0.0122f, 0.0086f, 0.0114f)), 0.011f);
            d = SmMin(d, SdEllipsoid(p, new Vector3(0.0150f, 0.0118f, 0.0610f), new Vector3(0.0120f, 0.0084f, 0.0110f)), 0.011f);
            d = SmMin(d, SdEllipsoid(p, new Vector3(0.0408f, 0.0082f, 0.0550f), new Vector3(0.0110f, 0.0080f, 0.0102f)), 0.011f);
            return d;
        }

        private static float FingerSdf(Vector3 p, FingerPath f)
        {
            float d = SdCapsule(p, f.p0, f.p1, f.r0, f.r1);
            d = Mathf.Min(d, SdCapsule(p, f.p1, f.p2, f.r1, f.r2));
            d = Mathf.Min(d, SdCapsule(p, f.p2, f.p3, f.r2, f.rt));
            d = Mathf.Min(d, SdSphere(p, f.p3, f.rt));           // 圆润指尖
            d = Mathf.Min(d, SdSphere(p, f.p1, f.r1 * 1.03f));    // 近指间关节微鼓
            d = Mathf.Min(d, SdSphere(p, f.p2, f.r2 * 1.03f));    // 远指间关节微鼓
            return d;
        }

        private static float ThumbSdf(Vector3 p)
        {
            ThumbPath t = _thumb;
            float d = SdCapsule(p, t.p0, t.p1, t.r0, t.r1);
            d = Mathf.Min(d, SdCapsule(p, t.p1, t.p2, t.r1, t.rt));
            d = Mathf.Min(d, SdSphere(p, t.p2, t.rt));
            d = Mathf.Min(d, SdSphere(p, t.p1, t.r1 * 1.04f));
            return d;
        }

        private static float HandSdf(Vector3 p)
        {
            float d = PalmSdf(p);
            // 指根并集 k 0.011→0.0075：让 4 指之间保留指缝/轮廓（不再并成一片手套棱），同时通过掌体/掌指关节过渡保持柔和
            for (int i = 0; i < _fingers.Length; i++) d = SmMin(d, FingerSdf(p, _fingers[i]), 0.0072f);
            d = SmMin(d, ThumbSdf(p), 0.0100f);
            return d;
        }

        private static Vector3 HandGradient(Vector3 p)
        {
            const float e = 0.0006f;
            float gx = HandSdf(new Vector3(p.x + e, p.y, p.z)) - HandSdf(new Vector3(p.x - e, p.y, p.z));
            float gy = HandSdf(new Vector3(p.x, p.y + e, p.z)) - HandSdf(new Vector3(p.x, p.y - e, p.z));
            float gz = HandSdf(new Vector3(p.x, p.y, p.z + e)) - HandSdf(new Vector3(p.x, p.y, p.z - e));
            var g = new Vector3(gx, gy, gz);
            return g.sqrMagnitude > 1e-12f ? g.normalized : Vector3.up;
        }

        /// <summary>从曲面外一点沿 dir 步进找第一处 SDF 命中（线性步进 0.6mm + 二分细化），返回命中点与法线。</summary>
        private static bool FindSurface(Vector3 from, Vector3 dir, float maxDist, out Vector3 hit, out Vector3 normal)
        {
            const float step = 0.0006f;
            Vector3 prev = from;
            float prevS = HandSdf(from);
            float t = 0f;
            while (t < maxDist)
            {
                t += step;
                Vector3 p = from + dir * t;
                float s = HandSdf(p);
                if (s <= 0f)
                {
                    Vector3 a = prev, b = p;
                    for (int i = 0; i < 22; i++)
                    {
                        Vector3 m = (a + b) * 0.5f;
                        if (HandSdf(m) > 0f) a = m; else b = m;
                    }
                    hit = (a + b) * 0.5f;
                    normal = HandGradient(hit);
                    return true;
                }
                prev = p; prevS = s;
            }
            hit = from; normal = Vector3.up;
            return false;
        }

        private static Vector3 DorsalPoint(float x, float z, out Vector3 normal)
        {
            Vector3 hit; Vector3 n;
            FindSurface(new Vector3(x, 0.060f, z), Vector3.down, 0.11f, out hit, out n);
            normal = n;
            return hit;
        }

        private static Vector3 PalmarPoint(float x, float z, out Vector3 normal)
        {
            Vector3 hit; Vector3 n;
            FindSurface(new Vector3(x, -0.060f, z), Vector3.up, 0.11f, out hit, out n);
            normal = n;
            return hit;
        }

        // ============================================================================================
        //  Surface Nets：把手部 SDF 提取成平滑闭合网格
        // ============================================================================================

        private static void BuildGlove(PartBuffer pb)
        {
            int nx = Mathf.CeilToInt((GloveMax.x - GloveMin.x) / GloveCell);
            int ny = Mathf.CeilToInt((GloveMax.y - GloveMin.y) / GloveCell);
            int nz = Mathf.CeilToInt((GloveMax.z - GloveMin.z) / GloveCell);
            float hx = (GloveMax.x - GloveMin.x) / nx, hy = (GloveMax.y - GloveMin.y) / ny, hz = (GloveMax.z - GloveMin.z) / nz;

            int sx = nx + 1, sy = ny + 1, sz = nz + 1;
            float[] samples = new float[sx * sy * sz];
            for (int k = 0; k < sz; k++)
                for (int j = 0; j < sy; j++)
                    for (int i = 0; i < sx; i++)
                        samples[(i * sy + j) * sz + k] = HandSdf(new Vector3(GloveMin.x + i * hx, GloveMin.y + j * hy, GloveMin.z + k * hz));

            int[] cellVert = new int[nx * ny * nz];
            for (int i = 0; i < cellVert.Length; i++) cellVert[i] = -1;
            var verts = new List<Vector3>(12000);

            for (int k = 0; k < nz; k++)
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        float v000 = samples[(i * sy + j) * sz + k], v100 = samples[((i + 1) * sy + j) * sz + k];
                        float v010 = samples[(i * sy + j + 1) * sz + k], v110 = samples[((i + 1) * sy + j + 1) * sz + k];
                        float v001 = samples[(i * sy + j) * sz + k + 1], v101 = samples[((i + 1) * sy + j) * sz + k + 1];
                        float v011 = samples[(i * sy + j + 1) * sz + k + 1], v111 = samples[((i + 1) * sy + j + 1) * sz + k + 1];
                        float mn = Mathf.Min(Mathf.Min(Mathf.Min(v000, v100), Mathf.Min(v010, v110)), Mathf.Min(Mathf.Min(v001, v101), Mathf.Min(v011, v111)));
                        float mx = Mathf.Max(Mathf.Max(Mathf.Max(v000, v100), Mathf.Max(v010, v110)), Mathf.Max(Mathf.Max(v001, v101), Mathf.Max(v011, v111)));
                        if (mn >= 0f || mx < 0f) continue;

                        Vector3 p000 = new Vector3(GloveMin.x + i * hx, GloveMin.y + j * hy, GloveMin.z + k * hz);
                        Vector3 p100 = p000 + new Vector3(hx, 0f, 0f), p010 = p000 + new Vector3(0f, hy, 0f), p001 = p000 + new Vector3(0f, 0f, hz);
                        Vector3 p110 = p000 + new Vector3(hx, hy, 0f), p101 = p000 + new Vector3(hx, 0f, hz), p011 = p000 + new Vector3(0f, hy, hz);
                        Vector3 p111 = p000 + new Vector3(hx, hy, hz);

                        Vector3 sum = Vector3.zero; int cnt = 0;
                        AddCrossing(ref sum, ref cnt, p000, v000, p100, v100);
                        AddCrossing(ref sum, ref cnt, p010, v010, p110, v110);
                        AddCrossing(ref sum, ref cnt, p001, v001, p101, v101);
                        AddCrossing(ref sum, ref cnt, p011, v011, p111, v111);
                        AddCrossing(ref sum, ref cnt, p000, v000, p010, v010);
                        AddCrossing(ref sum, ref cnt, p100, v100, p110, v110);
                        AddCrossing(ref sum, ref cnt, p001, v001, p011, v011);
                        AddCrossing(ref sum, ref cnt, p101, v101, p111, v111);
                        AddCrossing(ref sum, ref cnt, p000, v000, p001, v001);
                        AddCrossing(ref sum, ref cnt, p100, v100, p101, v101);
                        AddCrossing(ref sum, ref cnt, p010, v010, p011, v011);
                        AddCrossing(ref sum, ref cnt, p110, v110, p111, v111);
                        if (cnt == 0) continue;
                        cellVert[(i * ny + j) * nz + k] = verts.Count;
                        verts.Add(sum * (1f / cnt));
                    }

            // 顶点法线：SDF 梯度（解析、平滑）
            int baseVertex = pb.verts.Count;
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < verts.Count; i++) normals[i] = HandGradient(verts[i]);
            for (int i = 0; i < verts.Count; i++) pb.Add(verts[i], normals[i]);

            // 四边形：每条穿过曲面的网格棱连接周围 4 个 cell 的顶点
            // X 向棱
            for (int k = 1; k < nz; k++)
                for (int j = 1; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        float a0 = samples[(i * sy + j) * sz + k], a1 = samples[((i + 1) * sy + j) * sz + k];
                        if ((a0 < 0f) == (a1 < 0f)) continue;
                        int q0 = cellVert[(i * ny + (j - 1)) * nz + (k - 1)], q1 = cellVert[(i * ny + j) * nz + (k - 1)];
                        int q2 = cellVert[(i * ny + j) * nz + k], q3 = cellVert[(i * ny + (j - 1)) * nz + k];
                        if (q0 < 0 || q1 < 0 || q2 < 0 || q3 < 0) continue;
                        pb.Quad(baseVertex + q0, baseVertex + q1, baseVertex + q2, baseVertex + q3);
                    }
            // Y 向棱
            for (int k = 1; k < nz; k++)
                for (int j = 0; j < ny; j++)
                    for (int i = 1; i < nx; i++)
                    {
                        float a0 = samples[(i * sy + j) * sz + k], a1 = samples[(i * sy + j + 1) * sz + k];
                        if ((a0 < 0f) == (a1 < 0f)) continue;
                        int q0 = cellVert[((i - 1) * ny + j) * nz + (k - 1)], q1 = cellVert[(i * ny + j) * nz + (k - 1)];
                        int q2 = cellVert[(i * ny + j) * nz + k], q3 = cellVert[((i - 1) * ny + j) * nz + k];
                        if (q0 < 0 || q1 < 0 || q2 < 0 || q3 < 0) continue;
                        pb.Quad(baseVertex + q0, baseVertex + q1, baseVertex + q2, baseVertex + q3);
                    }
            // Z 向棱
            for (int k = 0; k < nz; k++)
                for (int j = 1; j < ny; j++)
                    for (int i = 1; i < nx; i++)
                    {
                        float a0 = samples[(i * sy + j) * sz + k], a1 = samples[(i * sy + j) * sz + k + 1];
                        if ((a0 < 0f) == (a1 < 0f)) continue;
                        int q0 = cellVert[((i - 1) * ny + (j - 1)) * nz + k], q1 = cellVert[(i * ny + (j - 1)) * nz + k];
                        int q2 = cellVert[(i * ny + j) * nz + k], q3 = cellVert[((i - 1) * ny + j) * nz + k];
                        if (q0 < 0 || q1 < 0 || q2 < 0 || q3 < 0) continue;
                        pb.Quad(baseVertex + q0, baseVertex + q1, baseVertex + q2, baseVertex + q3);
                    }
        }

        private static void AddCrossing(ref Vector3 sum, ref int cnt, Vector3 pa, float va, Vector3 pb, float vb)
        {
            if ((va < 0f) == (vb < 0f)) return;
            float t = va / (va - vb);
            sum += pa + (pb - pa) * Mathf.Clamp01(t);
            cnt++;
        }

        // ============================================================================================
        //  手部细节：指甲 / 指腹 / 掌纹 / 缝线 / 手背草莓绣章
        // ============================================================================================

        private static void BuildPalmLines(PartBuffer lines)
        {
            // 柔和的掌纹：三条主线铺在掌心表面（更深嵌入 + 更细 → 读作浅凹/AO 而不是"深棕划痕"）
            float[][] heart = { new[] { -0.0355f, 0.0525f }, new[] { -0.0200f, 0.0500f }, new[] { -0.0030f, 0.0436f }, new[] { 0.0135f, 0.0390f }, new[] { 0.0315f, 0.0374f } };
            float[][] head = { new[] { -0.0245f, 0.0422f }, new[] { -0.0105f, 0.0366f }, new[] { 0.0060f, 0.0304f }, new[] { 0.0220f, 0.0240f }, new[] { 0.0345f, 0.0208f } };
            float[][] life = { new[] { -0.0360f, 0.0374f }, new[] { -0.0340f, 0.0272f }, new[] { -0.0280f, 0.0168f }, new[] { -0.0185f, 0.0094f }, new[] { -0.0065f, 0.0062f }, new[] { 0.0045f, 0.0068f } };
            AddPalmCurve(lines, heart, 0.00080f);
            AddPalmCurve(lines, head, 0.00072f);
            AddPalmCurve(lines, life, 0.00076f);
            // 虎口/拇指根 AO 弧 + 指根下方浅 AO 弧：让掌/虎口有接触阴影层次
            float[][] thumbWeb = { new[] { -0.0395f, 0.0440f }, new[] { -0.0420f, 0.0358f }, new[] { -0.0406f, 0.0280f }, new[] { -0.0352f, 0.0216f }, new[] { -0.0284f, 0.0182f } };
            AddPalmCurve(lines, thumbWeb, 0.00078f);
            for (int fi = 0; fi < _fingers.Length; fi++)
            {
                float bx = _fingers[fi].p0.x;
                float[][] rootArc = { new[] { bx - 0.0110f, 0.0495f }, new[] { bx - 0.0042f, 0.0468f }, new[] { bx + 0.0042f, 0.0468f }, new[] { bx + 0.0110f, 0.0495f } };
                AddPalmCurve(lines, rootArc, 0.00068f);
            }

            // 指节浅纹（加深加粗，近拍能读出手指分节）：近指间、远指间各一道短弧（贴指节自身曲面，弯指也正确贴合）
            for (int fi = 0; fi < _fingers.Length; fi++)
            {
                FingerPath f = _fingers[fi];
                AddFingerCrease(lines, f.p1, (f.p2 - f.p0).normalized, f.r1, 0.00074f);
                AddFingerCrease(lines, f.p2, (f.p3 - f.p1).normalized, f.r2, 0.00068f);
                // 指尖同色布片缝线（替代原粉甲/粉垫）：远节背侧浅弧，与手套同暖色系、近看才见
                AddFingerCrease(lines, f.p2 + (f.p3 - f.p2) * 0.58f, (f.p3 - f.p2).normalized, f.rt, 0.00058f);
            }
            {
                ThumbPath t = _thumb;
                AddFingerCrease(lines, t.p1, (t.p2 - t.p0).normalized, t.r1, 0.00072f);
                AddFingerCrease(lines, t.p1 + (t.p2 - t.p1) * 0.58f, (t.p2 - t.p1).normalized, t.rt, 0.00058f);
            }
        }

        private static void AddPalmCurve(PartBuffer pb, float[][] xz, float radius)
        {
            // Catmull-Rom 重采样控制点 → 平滑曲线（11 个采样点投到掌心表面）
            const int samples = 11;
            var pts = new List<Vector3>();
            var rxs = new List<float>();
            Vector3 upHint = Vector3.up;
            for (int s = 0; s < samples; s++)
            {
                float u = s / (float)(samples - 1) * (xz.Length - 1);
                int i0 = Mathf.Clamp(Mathf.FloorToInt(u) - 1, 0, xz.Length - 1);
                int i1 = Mathf.Clamp(Mathf.FloorToInt(u), 0, xz.Length - 1);
                int i2 = Mathf.Clamp(i1 + 1, 0, xz.Length - 1);
                int i3 = Mathf.Clamp(i2 + 1, 0, xz.Length - 1);
                float t = u - Mathf.FloorToInt(u);
                float x = CatmullRom(xz[i0][0], xz[i1][0], xz[i2][0], xz[i3][0], t);
                float z = CatmullRom(xz[i0][1], xz[i1][1], xz[i2][1], xz[i3][1], t);
                Vector3 hit = PalmarPoint(x, z, out Vector3 n);
                // 嵌入掌心 70% 半径（只露出 ~0.2–0.3mm 的柔和浅凹线/AO，不再像浮在表面的深棕细棍）
                pts.Add(hit - n * (radius * 0.70f));
                rxs.Add(radius);
                upHint = -n;
            }
            AddTube(pb, pts, rxs, rxs, 6, upHint);
        }

        private static float CatmullRom(float p0, float p1, float p2, float p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static void AddFingerCrease(PartBuffer pb, Vector3 joint, Vector3 fingerDir, float fingerRadius, float radius)
        {
            // 在指节/指尖「朝上（朝相机一侧）」的曲面做一道横向浅弧：解析贴合指节圆柱，弯指时也会跟着指节转（不再靠手背垂直投影）。
            const int n = 5;
            Vector3 d = fingerDir.normalized;
            Vector3 up = Vector3.up - d * Vector3.Dot(Vector3.up, d);
            if (up.sqrMagnitude < 1e-3f) up = Vector3.forward - d * Vector3.Dot(Vector3.forward, d);
            up.Normalize();
            Vector3 side = Vector3.Cross(d, up).normalized;
            var pts = new List<Vector3>();
            var rr = new List<float>();
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1) * 2f - 1f;
                float lat = u * fingerRadius * 0.62f;
                float height = fingerRadius * 0.985f * Mathf.Sqrt(Mathf.Max(0.05f, 1f - 0.3844f * u * u));
                pts.Add(joint + side * lat + up * height - d * 0.0004f);
                rr.Add(radius * (i == 0 || i == n - 1 ? 0.72f : 1f));
            }
            AddTube(pb, pts, rr, rr, 5, up);
        }

        private static void BuildGloveSeamsAndPatch(PartBuffer st, PartBuffer rim, PartBuffer back, PartBuffer berry, PartBuffer leaves, PartBuffer seeds)
        {
            // ---- 手背草莓绣章（放大到 ~5.4×4.0cm，位于手背中央 x≈0.004/z≈0.033；深莓轮廓 + 清晰针织边 + 草莓图案）----
            Vector3 pCenter = DorsalPoint(0.0040f, 0.0335f, out Vector3 pn);
            Vector3 pFwd = Vector3.forward - pn * Vector3.Dot(Vector3.forward, pn);
            pFwd.Normalize();
            Vector3 pSide = Vector3.Cross(pn, pFwd).normalized;
            float patchHalfW = 0.0274f, patchHalfL = 0.0204f;
            // 绣章底：粉底椭圆软垫（略鼓起）
            AddEllipsoidAxis(back, pCenter + pn * 0.0009f, pSide, pn, pFwd, patchHalfW, 0.0019f, patchHalfL, 26, 6);

            // 深莓轮廓：绕绣章外缘一圈的深莓色包边（pinkDeep，略粗，远看也能一眼读出"绣章"轮廓）
            {
                var rimPts = new List<Vector3>();
                var rimR = new List<float>();
                const int rimN = 44;
                for (int i = 0; i < rimN; i++)
                {
                    float a = i / (float)rimN * Mathf.PI * 2f;
                    Vector3 p = PatchPoint(pCenter, pn, pSide, pFwd, a, patchHalfW + 0.0058f, patchHalfL + 0.0058f);
                    rimPts.Add(p + pn * 0.0004f);
                    rimR.Add(0.00175f);
                }
                rimPts.Add(rimPts[0]);
                rimR.Add(0.00175f);
                AddTube(rim, rimPts, rimR, rimR, 6, pn);
            }
            // 针织边：内圈连续细边 + 外圈 18 段加粗短针脚（奶油粉线，压在内侧）
            {
                var ringPts = new List<Vector3>();
                var ringR = new List<float>();
                const int ringN = 40;
                for (int i = 0; i < ringN; i++)
                {
                    float a = i / (float)ringN * Mathf.PI * 2f;
                    Vector3 p = PatchPoint(pCenter, pn, pSide, pFwd, a, patchHalfW + 0.0014f, patchHalfL + 0.0014f);
                    ringPts.Add(p + pn * 0.0003f);
                    ringR.Add(0.00090f);
                }
                ringPts.Add(ringPts[0]);
                ringR.Add(0.00090f);
                AddTube(st, ringPts, ringR, ringR, 5, pn);
            }
            const int dashes = 18;
            for (int k = 0; k < dashes; k++)
            {
                float a0 = (k + 0.18f) / dashes * Mathf.PI * 2f;
                float a1 = (k + 0.82f) / dashes * Mathf.PI * 2f;
                Vector3 a = PatchPoint(pCenter, pn, pSide, pFwd, a0, patchHalfW + 0.0036f, patchHalfL + 0.0036f);
                Vector3 b = PatchPoint(pCenter, pn, pSide, pFwd, a1, patchHalfW + 0.0036f, patchHalfL + 0.0036f);
                Vector3 mid = PatchPoint(pCenter, pn, pSide, pFwd, (a0 + a1) * 0.5f, patchHalfW + 0.0036f, patchHalfL + 0.0036f);
                AddTube(st, new List<Vector3> { a, mid, b }, new List<float> { 0.00125f, 0.00150f, 0.00125f }, new List<float> { 0.00125f, 0.00150f, 0.00125f }, 5, pn);
            }

            // 绣章草莓：斜躺在绣章上（果尖朝手指+略朝小指侧，果蒂朝手腕）——放大到 3.75×1.48cm
            Vector3 stemToTip = new Vector3(0.30f, 0.06f, 0.95f);
            stemToTip.Normalize();
            Vector3 berryCenter = pCenter + pn * 0.0122f + pFwd * 0.0020f;
            float berryLen = 0.0378f, berryR = 0.0150f;
            AddStrawberry(berry, berryCenter, stemToTip, pn, berryLen, berryR, 22);
            // 果萼（4 片，朝手腕侧散开、贴着果肩）
            Vector3 stemPos = berryCenter - stemToTip * (berryLen * 0.40f) + pn * 0.0008f;
            AddPatchLeaf(leaves, stemPos, new Vector3(-0.82f, 0.10f, -0.56f), pn, 0.0186f, 0.0100f);
            AddPatchLeaf(leaves, stemPos, new Vector3(-0.32f, 0.12f, -0.94f), pn, 0.0180f, 0.0098f);
            AddPatchLeaf(leaves, stemPos, new Vector3(0.34f, 0.12f, -0.93f), pn, 0.0170f, 0.0094f);
            AddPatchLeaf(leaves, stemPos, new Vector3(0.84f, 0.10f, -0.54f), pn, 0.0154f, 0.0086f);
            AddSeedDot(leaves, stemPos + pn * 0.0016f, pn, 0.0028f, 0.0021f, 0.0028f); // 小果蒂
            // 草莓籽（9 颗，分布在果面；黄油色更清晰）
            Vector3 be1 = (pSide - stemToTip * Vector3.Dot(pSide, stemToTip)).normalized;
            Vector3 be2 = Vector3.Cross(stemToTip, be1);
            float[] seedT = { 0.13f, 0.22f, 0.31f, 0.41f, 0.50f, 0.60f, 0.69f, 0.78f, 0.87f };
            float[] seedA = { 0.5f, 3.4f, 1.6f, 4.7f, 0.2f, 2.8f, 5.6f, 1.1f, 3.9f };
            for (int i = 0; i < seedT.Length; i++)
            {
                float t = seedT[i];
                float rr = StrawberryRadius(t, berryR);
                Vector3 radial = be1 * Mathf.Cos(seedA[i]) + be2 * Mathf.Sin(seedA[i]);
                Vector3 sp = berryCenter + stemToTip * ((t - 0.5f) * berryLen) + radial * (rr + 0.0004f);
                AddSeedDot(seeds, sp, radial, 0.00195f, 0.00145f, 0.00195f);
            }
        }

        private static Vector3 PatchPoint(Vector3 center, Vector3 normal, Vector3 side, Vector3 fwd, float angle, float halfW, float halfL)
        {
            Vector3 flat = center + side * (Mathf.Cos(angle) * halfW) + fwd * (Mathf.Sin(angle) * halfL);
            Vector3 hit = DorsalPoint(flat.x, flat.z, out Vector3 n);
            return hit + n * 0.00035f;
        }

        private static void AddPatchLeaf(PartBuffer leaves, Vector3 basePos, Vector3 dir, Vector3 upNormal, float length, float width)
        {
            dir = dir.normalized;
            Vector3 thin = upNormal - dir * Vector3.Dot(upNormal, dir);
            if (thin.sqrMagnitude < 1e-6f) thin = Vector3.up;
            thin.Normalize();
            Vector3 across = Vector3.Cross(dir, thin).normalized;
            Vector3 center = basePos + dir * (length * 0.50f) + thin * 0.0008f;
            AddEllipsoidAxis(leaves, center, across, thin, dir, width * 0.5f, 0.0016f, length * 0.5f, 12, 5);
        }

        private static void AddSeedDot(PartBuffer pb, Vector3 center, Vector3 normal, float rx, float ry, float rz)
        {
            Vector3 n = normal.normalized;
            Vector3 refDir = Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 ax = Vector3.Cross(refDir, n).normalized;
            Vector3 az = Vector3.Cross(n, ax).normalized;
            AddEllipsoidAxis(pb, center, ax, n, az, rx, ry, rz, 8, 4);
        }

        private static float StrawberryRadius(float t, float maxRadius)
        {
            // t: 0 茎端（果肩略收，约 0.52R，果萼包住）→ 0.44 最宽 → 1 果尖（0）→ 心形/水滴草莓
            float s = Mathf.Sin(Mathf.PI * (0.12f + 0.88f * Mathf.Clamp01(t)));
            return maxRadius * Mathf.Pow(Mathf.Max(0f, s), 0.66f);
        }

        private static void AddStrawberry(PartBuffer pb, Vector3 center, Vector3 stemToTip, Vector3 refDir, float length, float maxRadius, int segs)
        {
            Vector3 axis = stemToTip.normalized;
            Vector3 e1 = refDir - axis * Vector3.Dot(refDir, axis);
            if (e1.sqrMagnitude < 1e-6f) e1 = Vector3.right;
            e1.Normalize();
            Vector3 e2 = Vector3.Cross(axis, e1);
            // 轮廓：以茎端为 y=0、果尖为 y=length；茎端再补一个收口小穹顶
            int rings = 16;
            var ys = new List<float>(); var rs = new List<float>();
            float stemY = -length * 0.46f;
            ys.Add(stemY - 0.0032f); rs.Add(0.0004f);
            ys.Add(stemY - 0.0022f); rs.Add(StrawberryRadius(0f, maxRadius) * 0.78f);
            ys.Add(stemY - 0.0010f); rs.Add(StrawberryRadius(0f, maxRadius) * 0.95f);
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                ys.Add(stemY + (0.46f + 0.54f * t) * length);
                rs.Add(Mathf.Max(0.0004f, StrawberryRadius(t, maxRadius)));
            }
            AddLathe(pb, center, axis, e1, e2, ys, rs, segs, 1.0f);
        }

        // ============================================================================================
        //  袖口 / 衣袖（root 局部坐标，沿 armDir）
        // ============================================================================================

        private static void BuildCuffAndSleeve(PartBuffer roll, PartBuffer fold, PartBuffer cuff, PartBuffer sleeve, Vector3 armDir, float armLength)
        {
            Vector3 e1 = Vector3.Cross(armDir, Vector3.up);
            if (e1.sqrMagnitude < 1e-4f) e1 = Vector3.Cross(armDir, Vector3.forward);
            e1.Normalize();
            Vector3 e2 = Vector3.Cross(armDir, e1).normalized;

            // ---- 奶油手套腕口（原厚圆环改为「外翻的奶油布腕口」：从手腕圆滑外扩、在袖口起口处形成圆唇，再向内收进粉色袖口 → 与袖口平顺衔接、无厚白台阶）----
            {
                var rt = new List<float> { -0.0100f, -0.0050f, 0.0000f, 0.0035f, 0.0070f, 0.0105f, 0.0135f, 0.0160f, 0.0185f, 0.0215f, 0.0245f };
                var rr = new List<float> { 0.0004f, 0.0285f, 0.0328f, 0.0398f, 0.0462f, 0.0502f, 0.0516f, 0.0510f, 0.0486f, 0.0432f, 0.0330f };
                AddLoft(roll, armDir, e1, e2, rt, rr, 52);
            }
            // ---- 接触阴影层次（AO 近似，加强）：手套腕口/奶油唇边夹缝 + 奶油唇边下深粉折影 + 袖口/衣袖交界褶环 ----
            AddTorus(fold, armDir * -0.0020f, armDir, e1, 0.0305f, 0.0036f, 48, 8);
            AddTorus(fold, armDir * 0.0205f, armDir, e1, 0.0488f, 0.0031f, 56, 8);
            AddTorus(fold, armDir * 0.0735f, armDir, e1, 0.0472f, 0.0029f, 56, 8);

            // ---- 草莓粉宽罗纹袖口：外翻圆唇 → 鼓起 → 向袖口末端收拢；18 道细罗纹（起伏更细更柔，不再齿状）----
            float[] ct = { 0.0080f, 0.0130f, 0.0190f, 0.0250f, 0.0340f, 0.0460f, 0.0570f, 0.0640f, 0.0690f, 0.0730f, 0.0770f };
            float[] cr = { 0.0458f, 0.0488f, 0.0510f, 0.0524f, 0.0535f, 0.0534f, 0.0518f, 0.0502f, 0.0490f, 0.0464f, 0.0388f };
            float[] ca = { 0.0000f, 0.1000f, 0.4000f, 0.7500f, 1.0000f, 1.0000f, 0.9500f, 0.7500f, 0.4200f, 0.1200f, 0.0000f };
            AddRibbedCuff(cuff, armDir, e1, e2, ct, cr, ca);

            // ---- 衣袖（暖奶白泡泡袖：袖口处收拢 → 2–3 圈布褶起伏 → 中段鼓起 → 向肘部收束；法线带褶皱倾角 → 有布料感、不反光像塑料）----
            float endT = Mathf.Min(0.560f, armLength - 0.020f);
            if (endT < 0.24f) endT = 0.24f;
            var ts = new List<float>(); var rs = new List<float>();
            ts.Add(0.0550f); rs.Add(0.0004f);
            ts.Add(0.0590f); rs.Add(0.0440f);
            ts.Add(0.0660f); rs.Add(0.0508f);
            ts.Add(0.0740f); rs.Add(0.0578f);
            ts.Add(0.0810f); rs.Add(0.0540f);     // 第 1 圈收褶
            ts.Add(0.0890f); rs.Add(0.0630f);
            ts.Add(0.0990f); rs.Add(0.0676f);
            ts.Add(0.1080f); rs.Add(0.0626f);     // 第 2 圈收褶
            ts.Add(0.1180f); rs.Add(0.0690f);
            ts.Add(0.1350f); rs.Add(0.0704f);
            ts.Add(0.1600f); rs.Add(0.0700f);
            ts.Add(0.1850f); rs.Add(0.0668f);     // 第 3 圈柔和收褶
            ts.Add(0.2100f); rs.Add(0.0684f);
            ts.Add(0.2550f); rs.Add(0.0660f);
            ts.Add(0.3100f); rs.Add(0.0636f);
            ts.Add(0.3800f); rs.Add(0.0616f);
            ts.Add(0.4500f); rs.Add(0.0598f);
            ts.Add(endT - 0.035f); rs.Add(0.0578f);
            ts.Add(endT - 0.012f); rs.Add(0.0544f);
            ts.Add(endT); rs.Add(0.0004f);
            AddSleeve(sleeve, armDir, e1, e2, ts, rs);
        }

        /// <summary>绕 armDir 的平滑放样（圆唇/腕口用；法线按轮廓斜率给出，两端封口）。</summary>
        private static void AddLoft(PartBuffer pb, Vector3 armDir, Vector3 e1, Vector3 e2, List<float> ts, List<float> rs, int segs)
        {
            int n = ts.Count;
            int cols = segs + 1;
            int baseIdx = pb.verts.Count;
            for (int i = 0; i < n; i++)
            {
                float slope = 0f;
                if (i > 0 && i < n - 1) slope = (rs[i + 1] - rs[i - 1]) / Mathf.Max(1e-5f, ts[i + 1] - ts[i - 1]);
                for (int j = 0; j <= segs; j++)
                {
                    float th = 2f * Mathf.PI * j / segs;
                    Vector3 radial = e1 * Mathf.Cos(th) + e2 * Mathf.Sin(th);
                    Vector3 p = armDir * ts[i] + radial * Mathf.Max(0.0004f, rs[i]);
                    Vector3 nn = radial - armDir * slope;
                    pb.Add(p, nn.normalized);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a = baseIdx + i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                    pb.Quad(a, b, d, c);
                }
        }

        private static void AddRibbedCuff(PartBuffer pb, Vector3 armDir, Vector3 e1, Vector3 e2, float[] ts, float[] baseR, float[] amp)
        {
            int n = ts.Length;
            int cols = CuffSegs + 1;
            int baseIdx = pb.verts.Count;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j <= CuffSegs; j++)
                {
                    float th = 2f * Mathf.PI * j / CuffSegs;
                    float ct = Mathf.Cos(th), st = Mathf.Sin(th);
                    Vector3 radial = e1 * ct + e2 * st;
                    Vector3 tangentTh = -e1 * st + e2 * ct;
                    float rib = amp[i] * 0.0017f * Mathf.Cos(CuffRibCount * th);
                    float r = Mathf.Max(0.0004f, baseR[i] + rib);
                    Vector3 p = armDir * ts[i] + radial * r;
                    // 螺纹法线：径向 + 沿 theta 的斜率分量（让细罗纹在光照下清晰起伏）
                    float slope = -amp[i] * 0.0017f * CuffRibCount * Mathf.Sin(CuffRibCount * th);
                    Vector3 nn = radial * baseR[i] - tangentTh * slope;
                    if (nn.sqrMagnitude < 1e-10f) nn = radial;
                    pb.Add(p, nn.normalized);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < CuffSegs; j++)
                {
                    int a = baseIdx + i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                    pb.Quad(a, b, d, c);
                }
        }

        private static void AddSleeve(PartBuffer pb, Vector3 armDir, Vector3 e1, Vector3 e2, List<float> ts, List<float> rs)
        {
            int n = ts.Count;
            int cols = SleeveSegs + 1;
            int baseIdx = pb.verts.Count;
            for (int i = 0; i < n; i++)
            {
                float t = ts[i];
                // 布褶：轮廓 rs 已含 3 圈收褶；再叠加沿长度柔和起伏 + 近袖口细褶 + 角向细褶；
                // 法线按轮廓斜率（∂r/∂t）与角向斜率（∂r/∂θ）倾斜 → 布料褶皱有真实明暗，不再像均匀圆柱/塑料。
                float slope = 0f;
                if (i > 0 && i < n - 1) slope = (rs[i + 1] - rs[i - 1]) / Mathf.Max(1e-5f, ts[i + 1] - ts[i - 1]);
                float env = Mathf.Clamp01((0.42f - t) / 0.10f);
                float fold = 0.0015f * Mathf.Sin((t - 0.06f) * 58f + 0.7f) * env;
                float dFold = 0.0015f * 58f * Mathf.Cos((t - 0.06f) * 58f + 0.7f) * env;
                float gatherAmp = 0.0017f * Mathf.Clamp01((0.24f - t) / 0.10f);
                float tanT = Mathf.Clamp(slope + dFold, -1.15f, 1.15f);
                for (int j = 0; j <= SleeveSegs; j++)
                {
                    float th = 2f * Mathf.PI * j / SleeveSegs;
                    float ct = Mathf.Cos(th), st = Mathf.Sin(th);
                    Vector3 radial = e1 * ct + e2 * st;
                    Vector3 tangentTh = -e1 * st + e2 * ct;
                    float r = Mathf.Max(0.0004f, rs[i] + fold + gatherAmp * Mathf.Cos(5f * th + 0.5f));
                    Vector3 p = armDir * t + radial * r;
                    float angDeriv = -gatherAmp * 5f * Mathf.Sin(5f * th + 0.5f);
                    Vector3 nn = radial - armDir * tanT + tangentTh * (angDeriv / Mathf.Max(0.02f, r));
                    pb.Add(p, nn.sqrMagnitude > 1e-10f ? nn.normalized : radial);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < SleeveSegs; j++)
                {
                    int a = baseIdx + i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                    pb.Quad(a, b, d, c);
                }
        }

        // ============================================================================================
        //  蝴蝶结 + 小草莓挂饰（袖口外侧/朝相机一侧）
        // ============================================================================================

        private static void BuildBowAndCharm(PartBuffer bow, PartBuffer wrap, PartBuffer ring, PartBuffer berry, PartBuffer leaves, Vector3 armDir, float side)
        {
            // 蝴蝶结：缩小到原来 ~60%、哑光缎带、向手腕外侧/上侧偏（不再像充气亮塑料球）；左右镜像。
            Vector3 v = new Vector3(side * 0.60f, 0.66f, -0.46f);
            Vector3 bowDir = (v - armDir * Vector3.Dot(v, armDir)).normalized;
            Vector3 bowTan = Vector3.Cross(armDir, bowDir).normalized;
            Vector3 bowBase = armDir * 0.0325f + bowDir * 0.0528f;

            // 两片蝴蝶结环（小而饱满、带厚度；长轴朝两侧略上翘）
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 longAxis = (bowTan * s + armDir * 0.34f).normalized;
                Vector3 inPlane = Vector3.Cross(bowDir, longAxis).normalized;
                Vector3 center = bowBase + bowTan * (s * 0.0088f) + armDir * 0.0012f + bowDir * 0.0018f;
                AddEllipsoidAxis(bow, center, longAxis, inPlane, bowDir, 0.0088f, 0.0063f, 0.0033f, 18, 8);
            }
            // 结心（小圆结）+ 绕结的缎带束带（深一度的粉，给蝴蝶结布带层次）
            AddEllipsoidAxis(bow, bowBase + armDir * 0.0011f + bowDir * 0.0030f, bowTan, armDir, bowDir, 0.0044f, 0.0052f, 0.0040f, 14, 7);
            AddTorus(wrap, bowBase + armDir * 0.0011f + bowDir * 0.0032f, bowDir, bowTan, 0.0049f, 0.00135f, 20, 7);
            // 两条小飘带（宽而薄、垂落在袖口下缘，末端收圆）
            for (int s = -1; s <= 1; s += 2)
            {
                var pts = new List<Vector3>
                {
                    bowBase - armDir * 0.0035f + bowDir * 0.0016f + bowTan * (s * 0.0016f),
                    bowBase - armDir * 0.0105f + bowDir * 0.0022f + bowTan * (s * 0.0042f),
                    bowBase - armDir * 0.0175f + bowDir * 0.0026f + bowTan * (s * 0.0072f),
                    bowBase - armDir * 0.0240f + bowDir * 0.0028f + bowTan * (s * 0.0100f)
                };
                var rxs = new List<float> { 0.0028f, 0.0036f, 0.0042f, 0.0034f };
                var rys = new List<float> { 0.0012f, 0.0014f, 0.0015f, 0.0012f };
                AddTube(bow, pts, rxs, rys, 8, bowDir);
            }

            // 小草莓挂饰（约 3cm）：金色小环挂在蝴蝶结下方，水滴/心形草莓垂在袖口下缘，5 片果萼贴果肩包住，籽点+金环清晰
            Vector3 downDir = new Vector3(-side * 0.10f, -0.92f, -0.36f).normalized;
            Vector3 camDir = new Vector3(-side * 0.35f, 0.42f, -0.84f).normalized;
            Vector3 ringCenter = bowBase + downDir * 0.0132f + camDir * 0.0014f;
            AddTorus(ring, ringCenter, camDir, bowTan, 0.0048f, 0.00125f, 22, 7);

            // 草莓：果蒂朝金环、果尖朝下（水滴/心形：果肩圆、果尖收）
            Vector3 stem = ringCenter + downDir * 0.0052f;
            Vector3 berryCenter = stem + downDir * 0.0112f;
            float berryLen = 0.0200f, berryR = 0.0088f;
            AddStrawberry(berry, berryCenter, downDir, camDir, berryLen, berryR, 16);
            // 果萼 5 片：贴着果肩向下包（不再是浮在旁边的青绿片；与果面贴合、呈放射花萼）
            Vector3 le1 = bowTan, le2 = Vector3.Cross(downDir, bowTan).normalized;
            for (int k = 0; k < 5; k++)
            {
                float a = (k * 72f + 18f) * Mathf.Deg2Rad;
                Vector3 radial = le1 * Mathf.Cos(a) + le2 * Mathf.Sin(a);
                Vector3 dir = (radial * 0.62f + downDir * 0.94f + camDir * 0.10f).normalized;
                Vector3 basePos = stem + downDir * 0.0008f + radial * 0.0014f;
                Vector3 across = Vector3.Cross(dir, camDir).normalized;
                Vector3 center = basePos + dir * 0.0019f + camDir * 0.0005f;
                AddEllipsoidAxis(leaves, center, across, camDir, dir, 0.0038f, 0.0013f, 0.0035f, 10, 5);
            }
            // 5 颗小籽
            Vector3 be1 = (bowTan - downDir * Vector3.Dot(bowTan, downDir)).normalized;
            Vector3 be2 = Vector3.Cross(downDir, be1);
            float[] ts = { 0.24f, 0.40f, 0.56f, 0.72f, 0.86f };
            float[] angs = { 0.4f, 2.9f, 5.0f, 1.5f, 3.9f };
            for (int i = 0; i < ts.Length; i++)
            {
                float rr = StrawberryRadius(ts[i], berryR);
                Vector3 radial = be1 * Mathf.Cos(angs[i]) + be2 * Mathf.Sin(angs[i]);
                Vector3 sp = berryCenter + downDir * ((ts[i] - 0.5f) * berryLen) + radial * (rr + 0.0004f);
                AddSeedDot(ring, sp, radial, 0.00120f, 0.00095f, 0.00120f);
            }
            // 挂饰小珠（金环上方一颗奶黄小珠）
            AddEllipsoidAxis(ring, ringCenter - camDir * 0.0007f - downDir * 0.0056f, bowTan, downDir, camDir, 0.0016f, 0.0018f, 0.0016f, 10, 5);
        }

        // ============================================================================================
        //  基础几何体（顶点法线解析给出；三角形绕序在 Finalize 统一按法线校正）
        // ============================================================================================

        private static void AddEllipsoid(PartBuffer pb, Vector3 center, Vector3 radii, Quaternion rot, int segs, int rings)
        {
            AddEllipsoidAxis(pb, center, rot * Vector3.right, rot * Vector3.up, rot * Vector3.forward, radii.x, radii.y, radii.z, segs, rings);
        }

        private static void AddEllipsoidAxis(PartBuffer pb, Vector3 center, Vector3 ax, Vector3 ay, Vector3 az, float rx, float ry, float rz, int segs, int rings)
        {
            int baseIdx = pb.verts.Count;
            for (int i = 0; i <= rings; i++)
            {
                float phi = Mathf.PI * i / rings;
                float sp = Mathf.Sin(phi), cp = Mathf.Cos(phi);
                for (int j = 0; j <= segs; j++)
                {
                    float th = 2f * Mathf.PI * j / segs;
                    float ct = Mathf.Cos(th), st = Mathf.Sin(th);
                    Vector3 local = new Vector3(sp * ct, cp, sp * st);
                    Vector3 p = center + ax * (local.x * rx) + ay * (local.y * ry) + az * (local.z * rz);
                    Vector3 n = ax * (local.x / rx) + ay * (local.y / ry) + az * (local.z / rz);
                    pb.Add(p, n.sqrMagnitude > 1e-12f ? n.normalized : ay);
                }
            }
            int cols = segs + 1;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a = baseIdx + i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                    pb.Quad(a, b, d, c);
                }
        }

        private static void AddTorus(PartBuffer pb, Vector3 center, Vector3 axis, Vector3 refDir, float majorR, float minorR, int majorSegs, int minorSegs)
        {
            axis = axis.normalized;
            Vector3 e1 = refDir - axis * Vector3.Dot(refDir, axis);
            if (e1.sqrMagnitude < 1e-8f) { e1 = Vector3.Cross(axis, Vector3.up); if (e1.sqrMagnitude < 1e-8f) e1 = Vector3.Cross(axis, Vector3.right); }
            e1.Normalize();
            Vector3 e2 = Vector3.Cross(axis, e1).normalized;
            int baseIdx = pb.verts.Count;
            int cols = minorSegs + 1;
            for (int i = 0; i <= majorSegs; i++)
            {
                float u = 2f * Mathf.PI * i / majorSegs;
                Vector3 radial = e1 * Mathf.Cos(u) + e2 * Mathf.Sin(u);
                Vector3 ringC = center + radial * majorR;
                for (int j = 0; j <= minorSegs; j++)
                {
                    float v = 2f * Mathf.PI * j / minorSegs;
                    float cv = Mathf.Cos(v), sv = Mathf.Sin(v);
                    Vector3 p = ringC + radial * (minorR * cv) + axis * (minorR * sv);
                    Vector3 n = radial * cv + axis * sv;
                    pb.Add(p, n.normalized);
                }
            }
            for (int i = 0; i < majorSegs; i++)
                for (int j = 0; j < minorSegs; j++)
                {
                    int a = baseIdx + i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                    pb.Quad(a, b, d, c);
                }
        }

        private static void AddLathe(PartBuffer pb, Vector3 origin, Vector3 axis, Vector3 e1, Vector3 e2, List<float> ys, List<float> rs, int segs, float unused)
        {
            int baseIdx = pb.verts.Count;
            int n = ys.Count;
            int cols = segs + 1;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j <= segs; j++)
                {
                    float th = 2f * Mathf.PI * j / segs;
                    Vector3 radial = e1 * Mathf.Cos(th) + e2 * Mathf.Sin(th);
                    pb.Add(origin + axis * ys[i] + radial * rs[i], radial);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a = baseIdx + i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                    pb.Quad(a, b, d, c);
                }
        }

        /// <summary>沿折线扫掠椭圆截面管（用于掌纹/缝线/飘带）；rx 沿 right、ry 沿 up。</summary>
        private static void AddTube(PartBuffer pb, List<Vector3> pts, List<float> rx, List<float> ry, int sides, Vector3 upHint)
        {
            int n = pts.Count;
            if (n < 2) return;
            int baseIdx = pb.verts.Count;
            int cols = sides + 1;
            Vector3 up = upHint;
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = pts[Mathf.Max(0, i - 1)], next = pts[Mathf.Min(n - 1, i + 1)];
                Vector3 t = next - prev;
                if (t.sqrMagnitude < 1e-10f) t = Vector3.forward;
                t.Normalize();
                up = up - t * Vector3.Dot(up, t);
                if (up.sqrMagnitude < 1e-8f) { up = Vector3.Cross(t, Vector3.right); if (up.sqrMagnitude < 1e-8f) up = Vector3.Cross(t, Vector3.forward); }
                up.Normalize();
                Vector3 right = Vector3.Cross(t, up).normalized;
                for (int j = 0; j <= sides; j++)
                {
                    float th = 2f * Mathf.PI * j / sides;
                    float ct = Mathf.Cos(th), st = Mathf.Sin(th);
                    Vector3 p = pts[i] + right * (ct * rx[i]) + up * (st * ry[i]);
                    Vector3 nn = right * (ct / Mathf.Max(1e-6f, rx[i])) + up * (st / Mathf.Max(1e-6f, ry[i]));
                    pb.Add(p, nn.sqrMagnitude > 1e-10f ? nn.normalized : up);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = baseIdx + i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                    pb.Quad(a, b, d, c);
                }
        }

        // ============================================================================================
        //  部件缓冲 / 收尾（镜像、旋转、绕序校正、转数组）
        // ============================================================================================

        private sealed class PartBuffer
        {
            public readonly string name;
            public readonly string materialKey;
            public readonly string assetName;
            public readonly bool handFrame;
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<int> tris = new List<int>();

            public PartBuffer(string name, string materialKey, string assetName, bool handFrame)
            {
                this.name = name; this.materialKey = materialKey; this.assetName = assetName; this.handFrame = handFrame;
            }

            public int Add(Vector3 p, Vector3 n)
            {
                verts.Add(p); normals.Add(n); return verts.Count - 1;
            }

            public void Tri(int a, int b, int c) { tris.Add(a); tris.Add(b); tris.Add(c); }

            public void Quad(int a, int b, int c, int d) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }
        }

        private static HandMeshPart FinalizePart(PartBuffer pb, bool rightSide, Quaternion handRot)
        {
            int n = pb.verts.Count;
            if (n == 0) return null;
            var verts = new Vector3[n];
            var normals = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = pb.verts[i], nv = pb.normals[i];
                if (pb.handFrame)
                {
                    // 右手标准坐标 → root 局部：左手先按 X 镜像，再整体施加手部姿态旋转
                    if (!rightSide) { p.x = -p.x; nv.x = -nv.x; }
                    p = handRot * p;
                    nv = handRot * nv;
                }
                verts[i] = p;
                normals[i] = nv.sqrMagnitude > 1e-12f ? nv.normalized : Vector3.up;
            }
            var tris = new List<int>(pb.tris.Count);
            for (int i = 0; i + 2 < pb.tris.Count; i += 3)
            {
                int a = pb.tris[i], b = pb.tris[i + 1], c = pb.tris[i + 2];
                Vector3 pa = verts[a], pbv = verts[b], pc = verts[c];
                Vector3 geo = Vector3.Cross(pbv - pa, pc - pa);
                if (geo.sqrMagnitude < 1e-16f) continue;           // 退化三角形（极点处）直接丢弃
                Vector3 nn = normals[a] + normals[b] + normals[c];
                if (Vector3.Dot(geo, nn) < 0f) { int t = b; b = c; c = t; }
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
            var part = new HandMeshPart
            {
                name = pb.name, materialKey = pb.materialKey, assetName = pb.assetName,
                vertices = verts, normals = normals, triangles = tris.ToArray()
            };
            return part;
        }
    }
}
