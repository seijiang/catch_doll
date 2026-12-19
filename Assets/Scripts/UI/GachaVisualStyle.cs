using UnityEngine;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 「可爱简约 · 奶油草莓」视觉底层：奶油白/浅粉底、草莓红/蜜桃主按钮、薄荷/天蓝/奶黄点缀，
    /// 圆角、浅色、少装饰；一次生成、全工程共享复用。卡片图窗用可可莓深色衬托彩色图稿。
    /// </summary>
    public static class GachaVisualStyle
    {
        // ===== 奶油草莓色板（与 docs 及 scene-avatar 对齐的定稿 hex）=====
        public static readonly Color Cream = H("#FFFBF6");         // 奶油白（主底/面板）
        public static readonly Color CreamWarm = H("#FFF4EA");     // 暖奶油
        public static readonly Color CreamWhite = H("#FFFEFB");    // 卡片白
        public static readonly Color PinkSoft = H("#FFEFF0");      // 浅粉底
        public static readonly Color PinkMid = H("#FFDEE2");       // 浅粉中（描边/轨道）
        public static readonly Color Line = H("#F9E4E2");          // 浅粉线
        public static readonly Color Strawberry = H("#F0526B");    // 糖果草莓红（主按钮/强调；奶油白大字/粗体 3.40:1，按 WCAG 大字 3:1 验收；小字用深草莓/深可可）
        public static readonly Color StrawberryDeep = H("#C43A55");// 深草莓（小字/强调文字；新奶油白 5.10:1 / 新浅粉 4.62:1）
        public static readonly Color StrawberryLight = H("#FF93A6");// 浅草莓（光晕/高光）
        public static readonly Color StrawberryPale = H("#FFE2E8"); // 浅草莓柔光（背景块）
        public static readonly Color Peach = H("#FFBE9A");         // 蜜桃
        public static readonly Color PeachLight = H("#FFDCC6");    // 浅蜜桃
        public static readonly Color PeachDeep = H("#DD8A66");     // 蜜桃深字
        public static readonly Color Butter = H("#FFE89A");        // 奶黄
        public static readonly Color Mint = H("#9BE8D6");          // 薄荷
        public static readonly Color Sky = H("#A9E0FA");           // 天蓝
        public static readonly Color Cocoa = H("#4B3630");         // 可可深字
        public static readonly Color CocoaSoft = H("#7A5F56");     // 暖可可次要字（新奶油白 5.79:1 / 新浅粉 5.24:1）
        public static readonly Color MaskWarm = H("#7A4E5A");
        public static readonly Color RareInk = H("#7B4FC7");     // 稀有娃娃计数（紫；奶油白 5.5:1）
        public static readonly Color TreasureInk = H("#B87F10"); // 珍品娃娃计数（深金；奶油白 3.4:1，23 粗体大字 3:1）    // 暖玫瑰可可遮罩（替代发黑的纯可可遮罩；背景仍可辨）
        public static readonly Color CocoaWindow = H("#7A5666");   // 图窗（衬托图稿）
        public static readonly Color CocoaWindowDeep = H("#6A4757");

        // ===== 旧字段保留给既有调用方（GameBootstrap 等），含义映射到新色板 =====
        public static readonly Color EmeraldBlack = Cocoa;
        public static readonly Color Pine = Cream;
        public static readonly Color Raised = CreamWarm;
        public static readonly Color Wine = StrawberryDeep;
        public static readonly Color Brass = Peach;
        public static readonly Color BrassBright = PeachLight;
        public static readonly Color WarmGray = CocoaSoft;
        public static readonly Color Verdigris = Mint;
        public static readonly Color BloodRed = Strawberry;
        public static readonly Color Hairline = Line;
        public static readonly Color CardInk = Cocoa;
        public static readonly Color CardInkSoft = CocoaSoft;
        public static readonly Color CardPrice = StrawberryDeep;
        public static readonly Color Backdrop = PinkSoft;
        public static readonly Color Panel = Cream;
        public static readonly Color Text = Cocoa;
        public static readonly Color Muted = CocoaSoft;
        public static readonly Color Gold = Strawberry;

        private static Sprite _roundedPanel, _pill, _keycap, _capsule, _circle, _disc, _ring, _innerGlow, _frame, _shadow;
        private static Sprite _star, _petal, _heart, _beam, _boxIcon, _shopIcon, _strawberryIcon, _mouseIcon, _dragIcon, _wheelIcon, _keyIcon;
        private static Sprite _glossBand, _shadeBand, _sheen, _rays, _streak, _coin, _paper, _vignette, _plushDollIcon, _rainbowRing, _rainbowBand;
        private static readonly Sprite[] _giftBoxes = new Sprite[4];
        private static readonly Sprite[] _cardGradients = new Sprite[4];
        private static readonly Sprite[] _sealedGradients = new Sprite[4];

        // 星级色：3★ 薄荷 / 4★ 葡萄紫 / 5★ 奶黄金 / 6★ 草莓红。
        private static readonly Color[] StarColors =
        {
            H("#74D6C4"), H("#AA9CEC"), H("#F6BE4F"), H("#F0526B")
        };
        private static readonly Color[] StarTextColors =
        {
            H("#0E6F60"), H("#523CA8"), H("#8A5C08"), H("#A3203A")
        };
        private static readonly Color[] StarSoftColors =
        {
            H("#E2FAF5"), H("#F1EDFF"), H("#FFF5DD"), H("#FFE7EC")
        };

        public static Sprite RoundedPanel { get { if (_roundedPanel == null) _roundedPanel = CreateShape(0); return _roundedPanel; } }
        /// <summary>可爱胶囊圆角（9 宫格，圆角 24；用于高度 ≥ 48 的按钮/标签；短条由 RoundedSliceFitter 自动收成高度一半）。</summary>
        public static Sprite Pill { get { if (_pill == null) _pill = CreateShape(3); return _pill; } }
        /// <summary>键帽圆角（9 宫格，圆角 11 / border 14；操作说明的键位图标用，避免小键帽圆得过于胶囊）。</summary>
        public static Sprite Keycap { get { if (_keycap == null) _keycap = CreateShape(13); return _keycap; } }
        public static Sprite Capsule { get { if (_capsule == null) _capsule = CreateShape(6); return _capsule; } }
        public static Sprite Circle { get { if (_circle == null) _circle = CreateShape(4); return _circle; } }
        public static Sprite Disc { get { if (_disc == null) _disc = CreateShape(1); return _disc; } }
        public static Sprite Ring { get { if (_ring == null) _ring = CreateShape(2); return _ring; } }
        public static Sprite InnerGlow { get { if (_innerGlow == null) _innerGlow = CreateShape(5); return _innerGlow; } }
        /// <summary>浅粉细描边（9 宫格）；保留旧名兼容。</summary>
        public static Sprite Frame { get { if (_frame == null) _frame = CreateShape(7); return _frame; } }
        /// <summary>柔和投影（9 宫格）：圆角矩形外 10px 渐隐的阴影块，用于卡片/面板/入口的贴纸感。</summary>
        public static Sprite Shadow { get { if (_shadow == null) _shadow = CreateShape(8); return _shadow; } }
        /// <summary>四角星屑（32×32 白色，可染色）。</summary>
        public static Sprite Star { get { if (_star == null) _star = CreateShape(9); return _star; } }
        /// <summary>花瓣/彩纸（24×24 白色椭圆瓣，可染色，旋转后使用）。</summary>
        public static Sprite Petal { get { if (_petal == null) _petal = CreateShape(10); return _petal; } }
        /// <summary>爱心（32×32 白色，可染色）。</summary>
        public static Sprite Heart { get { if (_heart == null) _heart = CreateShape(11); return _heart; } }
        /// <summary>竖向光柱（64×256 白色，底亮顶淡，可染色）。</summary>
        public static Sprite Beam { get { if (_beam == null) _beam = CreateShape(12); return _beam; } }
        /// <summary>「开盒」入口图标：奶油草莓礼盒 + 草莓红缎带蝴蝶结 + 奶黄结心 + 星屑（96×96）。</summary>
        public static Sprite BoxIcon { get { if (_boxIcon == null) _boxIcon = CreateBoxIcon(); return _boxIcon; } }
        /// <summary>「商店」入口图标：薄荷购物车（斜把手 + 推车篮 + 两个轮子 + 奶油爱心，明确不是挂锁；96×96）。</summary>
        public static Sprite ShopIcon { get { if (_shopIcon == null) _shopIcon = CreateShopIcon(); return _shopIcon; } }
        /// <summary>1 亿大门钥匙图标：奶黄金钥匙（爱心柄 + 钥匙齿）+ 草莓小丝带 + 星屑（96×96）。</summary>
        public static Sprite KeyIcon { get { if (_keyIcon == null) _keyIcon = CreateKeyIcon(); return _keyIcon; } }
        /// <summary>空仓空态的小草莓图标（草莓红果身 + 奶油籽 + 薄荷叶，96×96）。</summary>
        public static Sprite StrawberryIcon { get { if (_strawberryIcon == null) _strawberryIcon = CreateStrawberryIcon(); return _strawberryIcon; } }
        /// <summary>操作说明「鼠标」图标（奶油/蜜桃键帽底 + 可可描边 + 草莓滚轮/按键，96×96）。</summary>
        public static Sprite MouseIcon { get { if (_mouseIcon == null) _mouseIcon = CreateMouseIcon(); return _mouseIcon; } }
        /// <summary>操作说明「拖拽」图标（奶油/蜜桃键帽底 + 可可描边 + 草莓四向箭头，96×96）。</summary>
        public static Sprite DragIcon { get { if (_dragIcon == null) _dragIcon = CreateDragIcon(); return _dragIcon; } }
        /// <summary>操作说明「滚轮」图标（奶油/蜜桃键帽底 + 可可描边 + 草莓滚轮/上下箭头，96×96）。</summary>
        public static Sprite WheelIcon { get { if (_wheelIcon == null) _wheelIcon = CreateWheelIcon(); return _wheelIcon; } }
        /// <summary>糖果高光（上亮下透的柔和光带，Simple 拉伸；配合 Image.color 的 alpha 控制强度）。</summary>
        public static Sprite GlossBand { get { if (_glossBand == null) _glossBand = CreateGlossBand(); return _glossBand; } }
        /// <summary>糖果底影（上透下暗的柔和阴影带，Simple 拉伸；深色由 Image.color 给出）。</summary>
        public static Sprite ShadeBand { get { if (_shadeBand == null) _shadeBand = CreateShadeBand(); return _shadeBand; } }
        /// <summary>糖霜斜光（柔和斜向光带，用于卡片/面板的扫光与反光）。</summary>
        public static Sprite Sheen { get { if (_sheen == null) _sheen = CreateSheen(); return _sheen; } }
        /// <summary>星芒射线（256×256 径向光芒，白色可染色；用于爆娃/出货/光柱的放射光）。</summary>
        public static Sprite Rays { get { if (_rays == null) _rays = CreateRays(); return _rays; } }
        /// <summary>流光（细长流线，白色可染色；速度线/星屑拖尾）。</summary>
        public static Sprite Streak { get { if (_streak == null) _streak = CreateStreak(); return _streak; } }
        /// <summary>金币（64×64 奶黄金币：金边 + 渐变面 + 浮雕四角星，用于结算/出货粒子）。</summary>
        public static Sprite Coin { get { if (_coin == null) _coin = CreateCoin(); return _coin; } }
        /// <summary>多色彩虹环（512×512：透明中心、较粗柔边圆环，粉→金→薄荷→蓝→紫 5 段同时可见；6★ UR 外圈/聚光环用，白 tint）。</summary>
        public static Sprite RainbowRing { get { if (_rainbowRing == null) _rainbowRing = CreateRainbowRing(); return _rainbowRing; } }
        /// <summary>横向 5 色彩虹带（256×64，粉/金/薄荷/蓝/紫渐变+上下柔边；6★ 彩虹扫光 RainbowSweep 用，白 tint）。</summary>
        public static Sprite RainbowBand { get { if (_rainbowBand == null) _rainbowBand = CreateRainbowBand(); return _rainbowBand; } }
        /// <summary>可爱娃娃头像（256×256：奶油熊/兔耳+腮红+草莓蝴蝶结；开盒票面「×N」用，烘焙色、白 tint 直接显示）。</summary>
        public static Sprite PlushDollIcon { get { if (_plushDollIcon == null) { _plushDollIcon = Resources.Load<Sprite>("PlushDollIcon"); if (_plushDollIcon == null) _plushDollIcon = CreatePlushDollIcon(); } return _plushDollIcon; } }
        /// <summary>纸纹（128×128 暖奶油纤维/颗粒，低 alpha 叠加；用于卡纸/面板的纸感）。</summary>
        public static Sprite Paper { get { if (_paper == null) _paper = CreatePaper(); return _paper; } }
        /// <summary>暗角（256×256 径向，中心透明→边缘不透明可染色；用于开始页/弹层/提示的聚光与压边）。</summary>
        public static Sprite Vignette { get { if (_vignette == null) _vignette = CreateVignette(); return _vignette; } }
        /// <summary>四档奶油草莓盲盒礼盒（按最高星级：3★ 薄荷 / 4★ 葡萄紫 / 5★ 奶黄金 / 6★ 草莓红缎带），用于拆封页与票面。</summary>
        public static Sprite GiftBox(RarityTier rarity) { int i = Mathf.Clamp((int)rarity - 3, 0, 3); if (_giftBoxes[i] == null) _giftBoxes[i] = CreateGiftBox(i); return _giftBoxes[i]; }

        /// <summary>星级主色：3★ 薄荷、4★ 葡萄紫、5★ 奶黄金、6★ 草莓红。</summary>
        public static Color Accent(RarityTier rarity)
        {
            return StarColors[Mathf.Clamp((int)rarity - 3, 0, 3)];
        }

        /// <summary>浅底上的星级文字色：主色压深，保证在奶油/浅粉底上可读。</summary>
        public static Color AccentText(RarityTier rarity)
        {
            return StarTextColors[Mathf.Clamp((int)rarity - 3, 0, 3)];
        }

        /// <summary>药丸/标签底：星级色的粉彩版本（深色字压在上面）。旧名保留。</summary>
        public static Color AccentSoft(RarityTier rarity)
        {
            return StarSoftColors[Mathf.Clamp((int)rarity - 3, 0, 3)];
        }

        public static Color DeepAccent(RarityTier rarity) { return AccentSoft(rarity); }

        /// <summary>卡面（奶油白纸 + 星色轻染 + 细纸纹）竖向渐变，9 宫格圆角 20。</summary>
        public static Sprite CardGradient(RarityTier rarity)
        {
            int index = RarityIndex(rarity);
            if (_cardGradients[index] == null) _cardGradients[index] = CreateGradient(index, false);
            return _cardGradients[index];
        }

        /// <summary>未翻开卡背（草莓粉渐变 + 奶油光晕 + 角落圆点），9 宫格圆角 20。</summary>
        public static Sprite SealedGradient(RarityTier rarity)
        {
            int index = RarityIndex(rarity);
            if (_sealedGradients[index] == null) _sealedGradients[index] = CreateGradient(index, true);
            return _sealedGradients[index];
        }

        private static int RarityIndex(RarityTier rarity) { return Mathf.Clamp((int)rarity - 3, 0, 3); }
        private static Color H(string hex) { return CollectibleDatabase.Hex(hex); }
        public static Color A(Color color, float alpha) { color.a = alpha; return color; }

        private static Sprite CreateShape(int kind)
        {
            int w = 64, h = 64;
            if (kind == 6) h = 20;
            if (kind == 9 || kind == 11) { w = 32; h = 32; }
            if (kind == 10) { w = 24; h = 24; }
            if (kind == 12) { w = 64; h = 256; }
            string label;
            float radius = 14f, glow = 0f, thickness = 2.2f;
            Vector4 border = Vector4.zero;
            switch (kind)
            {
                case 1: label = "柔光圆"; break;
                case 2: label = "圆环"; break;
                case 3: label = "胶囊圆角"; radius = 24f; border = new Vector4(24, 24, 24, 24); break;
                case 4: label = "实心圆"; radius = 30f; break;
                case 5: label = "内发光"; glow = 10f; border = new Vector4(16, 16, 16, 16); break;
                case 6: label = "胶囊细条"; radius = 10f; border = new Vector4(10, 0, 10, 0); break;
                case 7: label = "圆角描边"; border = new Vector4(16, 16, 16, 16); break;
                case 8: label = "柔和投影"; radius = 12f; border = new Vector4(24, 24, 24, 24); break;
                case 9: label = "四角星"; break;
                case 10: label = "花瓣"; break;
                case 11: label = "爱心"; break;
                case 12: label = "光柱"; break;
                case 13: label = "键帽"; radius = 11f; border = new Vector4(14, 14, 14, 14); break;
                default: label = "圆角面板"; border = new Vector4(16, 16, 16, 16); break;
            }
            var pixels = new Color32[w * h];
            float hw = w * 0.5f, hh = h * 0.5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float alpha;
                if (kind == 1 || kind == 2)
                {
                    float dx = px - hw, dy = py - hh;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (kind == 1)
                    {
                        float falloff = Mathf.Clamp01(1f - r / 31f);
                        alpha = falloff * falloff;
                    }
                    else alpha = Mathf.Clamp01(1.5f - Mathf.Abs(r - 28.5f));
                }
                else if (kind == 8)
                {
                    // 阴影：圆角矩形内全实，向外 9px 渐隐（四角也要柔和）。
                    float sd = RoundedSd(px, py, hw, hh, hw - 2f, hh - 2f, radius);
                    float a = Mathf.Clamp01(1f - Mathf.Max(sd, 0f) / 9f);
                    alpha = a * a;
                }
                else if (kind == 9)
                {
                    // 四角星：两条细长菱形取并集。
                    float dx = Mathf.Abs(px - hw), dy = Mathf.Abs(py - hh);
                    float d = Mathf.Min(dx * 2.4f + dy, dy * 2.4f + dx);
                    alpha = Mathf.Clamp01(0.5f + 9.5f - d);
                }
                else if (kind == 10)
                {
                    // 花瓣：竖向椭圆，边缘 1px 柔化。
                    float dx = (px - hw) / 7.5f, dy = (py - hh) / 10.5f;
                    float e = Mathf.Sqrt(dx * dx + dy * dy);
                    alpha = Mathf.Clamp01((1f - e) * 10f);
                }
                else if (kind == 11)
                {
                    // 爱心隐式方程。
                    float hx = (px - hw) / 13f, hy = (py - (hh - 1.5f)) / 12f;
                    float f = Mathf.Pow(hx * hx + hy * hy - 1f, 3f) - hx * hx * hy * hy * hy;
                    alpha = Mathf.Clamp01(-f * 16f);
                }
                else if (kind == 12)
                {
                    // 光柱：横向高斯、纵向底亮顶淡（底端 8% 也柔化）。
                    float u = (px - 0.5f) / w;
                    float v = (py - 0.5f) / h;
                    float hx = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.24f, 2f));
                    float vy = Mathf.Pow(1f - v, 0.75f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.10f));
                    alpha = hx * vy;
                }
                else
                {
                    // 圆角矩形有向距离场：内部为负，边缘 0，外部为正。
                    float qx = Mathf.Abs(px - hw) - (hw - radius);
                    float qy = Mathf.Abs(py - hh) - (hh - radius);
                    float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float sd = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    if (kind == 7)
                    {
                        alpha = Mathf.Clamp01(thickness * 0.5f + 0.5f - Mathf.Abs(sd + thickness * 0.5f));
                    }
                    else
                    {
                        alpha = Mathf.Clamp01(0.5f - sd);
                        if (glow > 0f) alpha *= Mathf.Clamp01(1f + sd / glow);
                    }
                }
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
            }
            return Finish(pixels, w, h, label, border);
        }

        private static Sprite CreateGradient(int index, bool sealedBack)
        {
            const int w = 96, h = 160;
            const float radius = 20f;
            Color accent = Accent((RarityTier)(index + 3));
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float t = 1f - (y + 0.5f) / h; // 0 顶部，1 底部
                Color c;
                if (sealedBack)
                {
                    // 草莓粉卡背：浅草莓 → 草莓红渐变，顶部奶油柔光，四角奶油圆点与细星屑。
                    Color top = H("#FFB8C4"), mid = H("#FF8093"), bottom = H("#F25C74");
                    c = t < 0.45f ? Color.Lerp(top, mid, Mathf.SmoothStep(0f, 1f, t / 0.45f))
                                  : Color.Lerp(mid, bottom, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f));
                    float halo = Mathf.Exp(-((u - 0.5f) * (u - 0.5f) * 7f + (t - 0.34f) * (t - 0.34f) * 9f));
                    c = Color.Lerp(c, CreamWhite, halo * 0.26f);
                    c = Color.Lerp(c, accent, halo * 0.10f);
                    // 四角奶油圆点（落在 9 宫格边角，不被拉伸）。
                    float px = x + 0.5f, py = y + 0.5f;
                    float dot = 0f;
                    float[] dxs = { 14f, 82f, 17f, 80f }, dys = { 140f, 137f, 23f, 26f };
                    for (int k = 0; k < 4; k++)
                    {
                        float ddx = px - dxs[k], ddy = py - dys[k];
                        dot = Mathf.Max(dot, Mathf.Clamp01(0.5f + 3.1f - Mathf.Sqrt(ddx * ddx + ddy * ddy)));
                    }
                    c = Color.Lerp(c, CreamWhite, dot * 0.55f);
                    // 底部略压深，保证星星/文字对比。
                    c = Color.Lerp(c, H("#E2526A"), Mathf.SmoothStep(0.70f, 1f, t) * 0.35f);
                }
                else
                {
                    // 奶油白卡纸：奶油白 → 暖奶油，顶部星色轻染与细纸纹。
                    Color top = H("#FFFEFC"), mid = H("#FFFBF5"), bottom = H("#FFF2E9");
                    c = t < 0.45f ? Color.Lerp(top, mid, Mathf.SmoothStep(0f, 1f, t / 0.45f))
                                  : Color.Lerp(mid, bottom, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f));
                    c = Color.Lerp(c, accent, (1f - Mathf.Clamp01(t * 2.2f)) * 0.10f);
                    float grain = ValueNoise(u * 22f, t * 34f) - 0.5f;
                    float shade = 1f + grain * 0.025f;
                    c = new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(t, 1f - t));
                    c = Color.Lerp(c, H("#FFE9DF"), Mathf.SmoothStep(0.09f, 0f, edge) * 0.30f);
                }
                float dx = x + 0.5f - w * 0.5f, dy = y + 0.5f - h * 0.5f;
                float qx = Mathf.Abs(dx) - (w * 0.5f - radius);
                float qy = Mathf.Abs(dy) - (h * 0.5f - radius);
                float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                float sd = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                c.a = Mathf.Clamp01(0.5f - sd);
                pixels[y * w + x] = c;
            }
            return Finish(pixels, w, h, sealedBack ? "草莓卡背" : "奶油卡面", new Vector4(24, 24, 24, 24));
        }

        private static float Hash(float x, float y)
        {
            float v = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        private static float ValueNoise(float x, float y)
        {
            float xi = Mathf.Floor(x), yi = Mathf.Floor(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3f - 2f * xf), v = yf * yf * (3f - 2f * yf);
            float a = Hash(xi, yi), b = Hash(xi + 1f, yi), c = Hash(xi, yi + 1f), d = Hash(xi + 1f, yi + 1f);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        /// <summary>把 src 以覆盖率 cov 叠到 dst 上（直通 alpha 合成）。</summary>
        private static void Over(ref Color dst, Color src, float cov)
        {
            cov = Mathf.Clamp01(cov);
            if (cov <= 0f) return;
            float sa = src.a * cov;
            if (sa <= 0f) return;
            float outA = sa + dst.a * (1f - sa);
            if (outA <= 0.0001f) { dst = new Color(0f, 0f, 0f, 0f); return; }
            float w = 1f - sa;
            dst = new Color(
                (src.r * sa + dst.r * dst.a * w) / outA,
                (src.g * sa + dst.g * dst.a * w) / outA,
                (src.b * sa + dst.b * dst.a * w) / outA,
                outA);
        }

        private static float RoundedSd(float px, float py, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(px - cx) - (hw - r);
            float qy = Mathf.Abs(py - cy) - (hh - r);
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float CircleSd(float px, float py, float cx, float cy, float r)
        {
            float dx = px - cx, dy = py - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        /// <summary>线段胶囊 SDF（用于购物车斜把手等粗线条）。</summary>
        private static float SegmentSd(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay;
            float t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / Mathf.Max(0.0001f, dx * dx + dy * dy));
            return CircleSd(px, py, ax + t * dx, ay + t * dy, 0f);
        }

        /// <summary>圆角梯形 SDF（购物车篮：上宽下窄、四角圆润）。</summary>
        private static float TrapezoidSd(float px, float py, float cx, float yBot, float yTop, float halfBot, float halfTop, float r)
        {
            float yc = Mathf.Clamp(py, yBot + r, yTop - r);
            float t = Mathf.InverseLerp(yBot, yTop, yc);
            float hw = Mathf.Lerp(halfBot, halfTop, t) - r;
            float dx = Mathf.Abs(px - cx) - hw;
            float dy = Mathf.Max((yBot + r) - py, py - (yTop - r));
            float outside = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
            return outside + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
        }

        /// <summary>爱心隐式方程的覆盖率（1=内部，0=外部）。</summary>
        private static float HeartCov(float px, float py, float cx, float cy, float sx, float sy)
        {
            float hx = (px - cx) / sx, hy = (py - cy) / sy;
            float f = Mathf.Pow(hx * hx + hy * hy - 1f, 3f) - hx * hx * hy * hy * hy;
            return Mathf.Clamp01(-f * 18f);
        }

        /// <summary>程序化绘制「开盒」图标：奶油草莓礼盒（蜜桃盒身 + 草莓红缎带蝴蝶结 + 奶黄结心 + 奶油星屑）。</summary>
        private static Sprite CreateBoxIcon()
        {
            const int w = 96, h = 96;
            var pixels = new Color32[w * h];
            Color outline = H("#B5655E"), white = H("#FFF7EE"), spark = H("#FFF0CC");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);

                // 星屑（四角菱形）
                Over(ref dst, spark, 0.5f - (Mathf.Abs(px - 82f) + Mathf.Abs(py - 84f) - 4.6f));
                Over(ref dst, spark, 0.5f - (Mathf.Abs(px - 13f) + Mathf.Abs(py - 82f) - 3.2f));
                Over(ref dst, spark, 0.5f - (Mathf.Abs(px - 86f) + Mathf.Abs(py - 28f) - 2.6f));

                // 匣身：暖棕描边 + 蜜桃渐变
                Over(ref dst, outline, 0.5f - RoundedSd(px, py, 48f, 38f, 28.5f, 17.5f, 6.5f));
                float bodyT = Mathf.InverseLerp(20f, 56f, py);
                Over(ref dst, Color.Lerp(H("#FFB79C"), H("#FFD6C0"), bodyT), 0.5f - RoundedSd(px, py, 48f, 38f, 27f, 16f, 5.5f));
                Over(ref dst, H("#FFA98E"), 0.5f - RoundedSd(px, py, 48f, 24.5f, 25f, 3f, 2f));

                // 匣盖：暖棕描边 + 奶油蜜桃渐变 + 高光
                Over(ref dst, outline, 0.5f - RoundedSd(px, py, 48f, 57f, 32.5f, 9.5f, 5f));
                float lidT = Mathf.InverseLerp(48f, 66f, py);
                Over(ref dst, Color.Lerp(H("#FFE3D2"), H("#FFF3E8"), lidT), 0.5f - RoundedSd(px, py, 48f, 57f, 31f, 8f, 4f));
                Over(ref dst, H("#FFD9C6"), 0.5f - RoundedSd(px, py, 48f, 62.6f, 24f, 1.4f, 1.4f));

                // 草莓红竖向缎带（跨过匣盖与匣身）
                Over(ref dst, H("#B83A4B"), 0.5f - RoundedSd(px, py, 48f, 42f, 7.5f, 25f, 2.5f));
                float ribT = Mathf.InverseLerp(17f, 67f, py);
                Over(ref dst, Color.Lerp(H("#E8505F"), H("#FF8FA0"), ribT), 0.5f - RoundedSd(px, py, 48f, 42f, 6f, 24f, 2f));
                Over(ref dst, Color.Lerp(H("#F25D6E"), H("#FFB3BF"), ribT), 0.5f - RoundedSd(px, py, 48f, 42f, 1.2f, 23f, 1f));

                // 蝴蝶结：两环 + 结心
                for (int side = -1; side <= 1; side += 2)
                {
                    float cx = 48f + side * 11.5f, cy = 75f;
                    float outer = CircleSd(px, py, cx, cy, 10.2f);
                    float inner = CircleSd(px, py, cx, cy, 4.6f);
                    float ringCov = Mathf.Clamp01(0.5f - outer) * Mathf.Clamp01(0.5f + inner);
                    Over(ref dst, Color.Lerp(H("#E8505F"), H("#FF9AA8"), Mathf.Clamp01((py - 66f) / 18f)), ringCov);
                }
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 48f, 75f, 5.2f));
                Over(ref dst, H("#FFE08A"), 0.5f - CircleSd(px, py, 48f, 75f, 4.2f));

                // 锁扣：奶油圆片 + 草莓红芯
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 48f, 40f, 7.2f));
                Over(ref dst, white, 0.5f - CircleSd(px, py, 48f, 40f, 6f));
                Over(ref dst, H("#F25D6E"), 0.5f - CircleSd(px, py, 48f, 40f, 2.6f));

                pixels[y * w + x] = new Color32(
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.r) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.g) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.b) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.a) * 255f));
            }
            return Finish(pixels, w, h, "开盒图标", Vector4.zero);
        }

        /// <summary>程序化绘制「商店」图标：草莓粉购物袋 + 奶黄提手 + 奶油爱心与圆点。</summary>
        /// <summary>程序化绘制「商店」图标：薄荷购物车（斜把手+推车篮+奶油网格与爱心+两个轮子+星屑）——明确是购物车，不再像挂锁。</summary>
        private static Sprite CreateShopIcon()
        {
            const int w = 96, h = 96;
            var pixels = new Color32[w * h];
            Color outline = H("#4B3630"), rose = H("#B5655E"), cream = H("#FFFCF8"), butter = H("#FFE08A"), berry = H("#F25D6E"), spark = H("#FFE08A");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);

                // 星屑（四角菱形）
                Over(ref dst, spark, 0.5f - (Mathf.Abs(px - 86f) + Mathf.Abs(py - 80f) - 4.0f));
                Over(ref dst, spark, 0.5f - (Mathf.Abs(px - 9f) + Mathf.Abs(py - 57f) - 2.8f));

                // 斜把手 + 圆形握把（从左上伸向车篮；明确购物车特征）
                Over(ref dst, outline, 0.5f - (SegmentSd(px, py, 15f, 83f, 36f, 63f) - 4.8f));
                Over(ref dst, berry, 0.5f - (SegmentSd(px, py, 15f, 83f, 36f, 63f) - 3.1f));
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 15f, 83f, 5.4f));
                Over(ref dst, butter, 0.5f - CircleSd(px, py, 15f, 83f, 3.7f));
                Over(ref dst, cream, 0.5f - CircleSd(px, py, 13.8f, 84.4f, 1.2f));

                // 车篮：上宽下窄的圆角梯形（暖棕描边 + 薄荷渐变）
                Over(ref dst, rose, 0.5f - TrapezoidSd(px, py, 55f, 36f, 64f, 15.5f, 21.5f, 6.5f));
                float basketT = Mathf.InverseLerp(36f, 64f, py);
                float inner = 0.5f - TrapezoidSd(px, py, 55f, 38.8f, 61.4f, 13.0f, 19.0f, 4.0f);
                Over(ref dst, Color.Lerp(H("#7ED8C4"), H("#B8F2E5"), basketT), inner);
                float innerCov = Mathf.Clamp01(inner);

                // 篮身网格（奶油竖条 × 横条）与奶黄篮口
                for (int i = 0; i < 3; i++)
                {
                    float lx = 47.6f + i * 7.4f;
                    float vCov = Mathf.Clamp01(1.2f - Mathf.Abs(px - lx)) * Mathf.Clamp01(0.5f + 10.5f - Mathf.Abs(py - 49f));
                    Over(ref dst, cream, vCov * innerCov);
                }
                Over(ref dst, cream, Mathf.Clamp01(1.2f - Mathf.Abs(py - 48.5f)) * Mathf.Clamp01(12.0f - Mathf.Abs(px - 55f)) * innerCov);
                Over(ref dst, butter, Mathf.Clamp01(0.5f - RoundedSd(px, py, 55f, 59.2f, 17.0f, 2.1f, 1.8f)) * innerCov);

                // 奶油爱心（车篮中央）
                Over(ref dst, rose, Mathf.Max(0f, HeartCov(px, py, 55f, 50.5f, 6.4f, 6.0f) - HeartCov(px, py, 55f, 50.5f, 5.5f, 5.1f)));
                Over(ref dst, cream, HeartCov(px, py, 55f, 50.5f, 5.5f, 5.1f));

                // 连接杆 + 两个轮子（草莓红轮毂）
                for (int i = 0; i < 2; i++)
                {
                    float ax = i == 0 ? 42f : 68f;
                    Over(ref dst, outline, 0.5f - RoundedSd(px, py, ax, 33.5f, 3.2f, 4.8f, 2.6f));
                    Over(ref dst, berry, 0.5f - RoundedSd(px, py, ax, 33.5f, 2.0f, 3.6f, 1.8f));
                    Over(ref dst, outline, 0.5f - CircleSd(px, py, ax, 24.5f, 7.2f));
                    Over(ref dst, cream, 0.5f - CircleSd(px, py, ax, 24.5f, 5.4f));
                    Over(ref dst, berry, 0.5f - CircleSd(px, py, ax, 24.5f, 2.4f));
                }

                pixels[y * w + x] = PackColor(dst);
            }
            return Finish(pixels, w, h, "商店图标", Vector4.zero);
        }

        /// <summary>程序化绘制「大门钥匙」图标：奶黄金钥匙（空心爱心柄 + 钥匙杆 + 齿环 + 两个钥匙齿）+ 草莓小丝带蝴蝶结 + 星屑。</summary>
        private static Sprite CreateKeyIcon()
        {
            const int w = 96, h = 96;
            var pixels = new Color32[w * h];
            Color outline = H("#B5655E"), goldDeep = H("#F7C44E"), gold = H("#FFE08A"), cream = H("#FFFCF8"), berry = H("#F25D6E"), berryDeep = H("#C43A50"), spark = H("#FFF0CC"), butter = H("#FFE08A");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);

                // 星屑（四角菱形）
                Over(ref dst, spark, 0.5f - (Mathf.Abs(px - 87f) + Mathf.Abs(py - 82f) - 4.0f));
                Over(ref dst, spark, 0.5f - (Mathf.Abs(px - 10f) + Mathf.Abs(py - 44f) - 3.0f));

                // 钥匙杆 + 齿环（靠近爱心柄的一圈凸起）+ 高光
                Over(ref dst, outline, 0.5f - RoundedSd(px, py, 64f, 57f, 23.0f, 4.9f, 4.8f));
                Over(ref dst, Color.Lerp(goldDeep, gold, 0.5f), 0.5f - RoundedSd(px, py, 64f, 57f, 22.0f, 3.2f, 3.0f));
                Over(ref dst, outline, 0.5f - RoundedSd(px, py, 46.5f, 57f, 3.4f, 6.8f, 2.4f));
                Over(ref dst, H("#F2B33D"), 0.5f - RoundedSd(px, py, 46.5f, 57f, 2.1f, 5.5f, 1.6f));
                Over(ref dst, cream, 0.5f - RoundedSd(px, py, 60f, 58.6f, 8.0f, 0.9f, 0.8f));

                // 两个钥匙齿（向下）
                for (int i = 0; i < 2; i++)
                {
                    float tx = i == 0 ? 72f : 81f;
                    Over(ref dst, outline, 0.5f - RoundedSd(px, py, tx, 49.5f, 4.3f, 7.2f, 2.6f));
                    Over(ref dst, goldDeep, 0.5f - RoundedSd(px, py, tx, 49.8f, 2.7f, 5.7f, 1.8f));
                }

                // 爱心柄环：外层描边带 + 内层奶黄金带（中间空心，露出贴纸底）
                float outerO = HeartCov(px, py, 27f, 58f, 14.6f, 13.6f), innerO = HeartCov(px, py, 27f, 58f, 7.2f, 6.6f);
                float outerG = HeartCov(px, py, 27f, 58f, 12.6f, 11.8f), innerG = HeartCov(px, py, 27f, 58f, 8.8f, 8.2f);
                Over(ref dst, outline, Mathf.Max(0f, outerO - innerO));
                Over(ref dst, Color.Lerp(goldDeep, gold, 0.45f), Mathf.Max(0f, outerG - innerG));
                Over(ref dst, cream, 0.5f - RoundedSd(px, py, 20f, 65f, 3.2f, 1.1f, 1.0f));

                // 草莓小丝带蝴蝶结（爱心柄顶部：两片小爱心结耳 + 奶黄结心）
                Over(ref dst, berryDeep, HeartCov(px, py, 21.5f, 73.5f, 5.0f, 4.6f));
                Over(ref dst, berry, HeartCov(px, py, 21.5f, 73.5f, 4.2f, 3.8f));
                Over(ref dst, berryDeep, HeartCov(px, py, 33f, 73.5f, 5.0f, 4.6f));
                Over(ref dst, berry, HeartCov(px, py, 33f, 73.5f, 4.2f, 3.8f));
                Over(ref dst, berryDeep, 0.5f - CircleSd(px, py, 27.2f, 73.2f, 3.4f));
                Over(ref dst, butter, 0.5f - CircleSd(px, py, 27.2f, 73.2f, 2.1f));

                pixels[y * w + x] = PackColor(dst);
            }
            return Finish(pixels, w, h, "钥匙图标", Vector4.zero);
        }

        /// <summary>程序化绘制空态小草莓：草莓红果身（爱心形）+ 奶油籽 + 薄荷三叶 + 高光星屑。</summary>
        private static Sprite CreateStrawberryIcon()
        {
            const int w = 96, h = 96;
            var pixels = new Color32[w * h];
            Color outline = H("#B83A4B"), cream = H("#FFF7EE"), leafOutline = H("#4E9C88"), leaf = H("#86DCC8"), leafLight = H("#C4F4E8");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);

                // 星屑
                Over(ref dst, H("#FFF0CC"), 0.5f - (Mathf.Abs(px - 82f) + Mathf.Abs(py - 20f) - 4.2f));
                Over(ref dst, H("#FFE08A"), 0.5f - (Mathf.Abs(px - 14f) + Mathf.Abs(py - 26f) - 3.0f));

                // 果身：爱心隐式方程（上圆下尖），暖棕红描边 + 草莓红渐变。
                float ox = (px - 48f) / 29.0f, oy = (py - 39f) / 29.0f;
                float fo = Mathf.Pow(ox * ox + oy * oy - 1f, 3f) - ox * ox * oy * oy * oy;
                Over(ref dst, outline, Mathf.Clamp01(-fo * 16f + 0.35f));
                float hx = (px - 48f) / 26.4f, hy = (py - 39f) / 26.4f;
                float f = Mathf.Pow(hx * hx + hy * hy - 1f, 3f) - hx * hx * hy * hy * hy;
                float berryT = Mathf.InverseLerp(10f, 66f, py);
                Over(ref dst, Color.Lerp(H("#E84A60"), H("#FF8A98"), berryT), Mathf.Clamp01(-f * 16f));

                // 奶油籽（小圆点）
                Over(ref dst, cream, 0.5f - CircleSd(px, py, 38f, 44f, 2.1f));
                Over(ref dst, cream, 0.5f - CircleSd(px, py, 48f, 51f, 2.1f));
                Over(ref dst, cream, 0.5f - CircleSd(px, py, 58f, 43f, 2.1f));
                Over(ref dst, cream, 0.5f - CircleSd(px, py, 42f, 33f, 2.0f));
                Over(ref dst, cream, 0.5f - CircleSd(px, py, 54f, 32f, 2.0f));
                Over(ref dst, cream, 0.5f - CircleSd(px, py, 48f, 39f, 1.8f));

                // 高光
                Over(ref dst, Color.Lerp(cream, H("#FFB3BF"), 0.4f), 0.5f - CircleSd(px, py, 36f, 54f, 4.2f));

                // 薄荷三叶（旋转椭圆，外描边 + 叶面 + 浅色叶脉）
                LeafCoverage(px, py, 34f, 68f, 4.4f, 10.5f, 38f, leafOutline, ref dst);
                LeafCoverage(px, py, 62f, 68f, 4.4f, 10.5f, -38f, leafOutline, ref dst);
                LeafCoverage(px, py, 48f, 72f, 4.6f, 11.5f, 0f, leafOutline, ref dst);
                LeafCoverage(px, py, 34f, 68f, 3.0f, 8.8f, 38f, leaf, ref dst);
                LeafCoverage(px, py, 62f, 68f, 3.0f, 8.8f, -38f, leaf, ref dst);
                LeafCoverage(px, py, 48f, 72f, 3.2f, 9.8f, 0f, leaf, ref dst);
                // 中脉高光
                Over(ref dst, leafLight, Mathf.Clamp01(0.9f - Mathf.Abs(px - 48f) * 1.4f) * Mathf.Clamp01((py - 64f) / 3f) * Mathf.Clamp01((83f - py) / 3f) * 0.8f);

                pixels[y * w + x] = new Color32(
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.r) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.g) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.b) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.a) * 255f));
            }
            return Finish(pixels, w, h, "空态草莓图标", Vector4.zero);
        }

        /// <summary>旋转椭圆叶片的覆盖率叠加（deg 为顺时针角度）。</summary>
        private static void LeafCoverage(float px, float py, float cx, float cy, float rx, float ry, float deg, Color color, ref Color dst)
        {
            float rad = deg * Mathf.Deg2Rad;
            float dx = px - cx, dy = py - cy;
            float lx = dx * Mathf.Cos(rad) - dy * Mathf.Sin(rad);
            float ly = dx * Mathf.Sin(rad) + dy * Mathf.Cos(rad);
            float e = Mathf.Sqrt((lx / rx) * (lx / rx) + (ly / ry) * (ly / ry));
            Over(ref dst, color, Mathf.Clamp01((1f - e) * 6f));
        }

        // ===== 操作说明的鼠标/拖拽/滚轮图标（96×96，和奶油键帽同风格：奶油/蜜桃底 + 可可描边 + 草莓强调） =====

        /// <summary>图标公共键帽底：底部浅阴影 + 蜜桃键身（可可描边）+ 奶油白键面（圆角固定 17/20）。</summary>
        private static void HelpKeycapPlate(float px, float py, ref Color dst)
        {
            Color outline = H("#B5655E");
            // 底部浅阴影（向下偏移，作为贴纸投影）。
            Over(ref dst, new Color(0.294f, 0.212f, 0.188f, 0.16f), 0.5f - RoundedSd(px, py, 48f, 43f, 38f, 33f, 20f));
            // 蜜桃键身：可可描边 + 蜜桃渐变。
            Over(ref dst, outline, 0.5f - RoundedSd(px, py, 48f, 46f, 37f, 35f, 20f));
            float rimT = Mathf.InverseLerp(12f, 52f, py);
            Over(ref dst, Color.Lerp(H("#FFC4A6"), H("#FFE3D2"), rimT), 0.5f - RoundedSd(px, py, 48f, 46f, 35f, 33f, 18f));
            // 奶油白键面。
            float faceT = Mathf.InverseLerp(18f, 80f, py);
            Over(ref dst, Color.Lerp(H("#FFF4E8"), H("#FFFCF8"), faceT), 0.5f - RoundedSd(px, py, 48f, 49f, 33.5f, 30f, 16f));
            // 键面顶部柔光。
            Over(ref dst, new Color(1f, 1f, 1f, 0.34f), 0.5f - RoundedSd(px, py, 48f, 72f, 22f, 2.6f, 2.6f));
        }

        /// <summary>四向箭头覆盖率（dir：0 上 / 1 下 / 2 左 / 3 右；中心 cx,cy；baseDist 箭头底到中心距离，tipDist 箭头尖到中心距离）。</summary>
        private static float ArrowCoverage(float px, float py, float cx, float cy, int dir, float baseDist, float tipDist, float halfW)
        {
            float u, v;
            if (dir == 0) { u = py - cy; v = px - cx; }
            else if (dir == 1) { u = cy - py; v = px - cx; }
            else if (dir == 2) { u = cx - px; v = py - cy; }
            else { u = px - cx; v = py - cy; }
            if (u <= baseDist || u >= tipDist) return 0f;
            float t = (u - baseDist) / Mathf.Max(0.01f, tipDist - baseDist);
            float half = halfW * (1f - t);
            return Mathf.Clamp01(0.5f + half - Mathf.Abs(v));
        }

        private static Color32 PackColor(Color dst)
        {
            return new Color32(
                (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.r) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.g) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.b) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.a) * 255f));
        }

        /// <summary>「鼠标」图标：奶油白鼠标 + 草莓粉左右键 + 草莓红滚轮 + 掌心小爱心。</summary>
        private static Sprite CreateMouseIcon()
        {
            const int w = 96, h = 96;
            var pixels = new Color32[w * h];
            Color cocoa = H("#4B3630"), cream = H("#FFFCF8"), pink = H("#FFD3D8"), berry = H("#F25D6E");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);
                HelpKeycapPlate(px, py, ref dst);

                // 鼠标主体：竖向圆角胶囊，可可描边 + 奶油白填充。
                Over(ref dst, cocoa, 0.5f - RoundedSd(px, py, 48f, 49f, 14.2f, 21.8f, 12f));
                Over(ref dst, cream, 0.5f - RoundedSd(px, py, 48f, 49f, 11.8f, 19.4f, 9.8f));
                // 上半左右按键：浅草莓粉。
                float inBody = Mathf.Clamp01(0.5f - RoundedSd(px, py, 48f, 49f, 11.0f, 18.6f, 9.0f));
                Over(ref dst, pink, inBody * Mathf.Clamp01(py - 55.5f));
                // 按键分隔线：横线（y=55.5）+ 中间竖缝（上段）。
                float hLine = Mathf.Clamp01(1.5f - Mathf.Abs(py - 55.5f)) * Mathf.Clamp01(11.2f - Mathf.Abs(px - 48f) + 0.5f) * inBody;
                float vLine = Mathf.Clamp01(1.3f - Mathf.Abs(px - 48f)) * Mathf.Clamp01(py - 55.5f) * Mathf.Clamp01(67.5f - py);
                Over(ref dst, cocoa, Mathf.Max(hLine, vLine));
                // 滚轮：草莓红小胶囊（可可描边 + 高光）。
                Over(ref dst, cocoa, 0.5f - RoundedSd(px, py, 48f, 60.5f, 4.1f, 7.2f, 3.8f));
                Over(ref dst, berry, 0.5f - RoundedSd(px, py, 48f, 60.5f, 2.7f, 5.8f, 2.6f));
                Over(ref dst, Color.Lerp(berry, cream, 0.55f), 0.5f - RoundedSd(px, py, 47.3f, 63.6f, 0.9f, 1.5f, 0.9f));
                // 掌心小草莓爱心（强调）。
                float hx = (px - 48f) / 5.4f, hy = (py - 38.5f) / 4.9f;
                float f = Mathf.Pow(hx * hx + hy * hy - 1f, 3f) - hx * hx * hy * hy * hy;
                Over(ref dst, berry, Mathf.Clamp01(-f * 16f));

                pixels[y * w + x] = PackColor(dst);
            }
            return Finish(pixels, w, h, "鼠标图标", Vector4.zero);
        }

        /// <summary>「拖拽」图标：四向箭头（可可描边 + 草莓渐变）+ 中心奶油把手圆点，表示拖动/转动视角。</summary>
        private static Sprite CreateDragIcon()
        {
            const int w = 96, h = 96;
            var pixels = new Color32[w * h];
            Color cocoa = H("#4B3630"), cream = H("#FFFCF8"), berry = H("#F25D6E");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);
                HelpKeycapPlate(px, py, ref dst);

                // 描边层：十字箭杆 + 四向箭头。
                Over(ref dst, cocoa, 0.5f - RoundedSd(px, py, 48f, 49f, 21.5f, 4.4f, 4.4f));
                Over(ref dst, cocoa, 0.5f - RoundedSd(px, py, 48f, 49f, 4.4f, 21.5f, 4.4f));
                for (int dir = 0; dir < 4; dir++) Over(ref dst, cocoa, ArrowCoverage(px, py, 48f, 49f, dir, 15f, 31f, 8.6f));

                // 填充层：草莓红渐变，沿上下有深浅变化。
                Color fill = Color.Lerp(H("#E8505F"), H("#FF9AA8"), Mathf.InverseLerp(20f, 78f, py));
                Over(ref dst, fill, 0.5f - RoundedSd(px, py, 48f, 49f, 19.4f, 2.4f, 2.4f));
                Over(ref dst, fill, 0.5f - RoundedSd(px, py, 48f, 49f, 2.4f, 19.4f, 2.4f));
                for (int dir = 0; dir < 4; dir++) Over(ref dst, fill, ArrowCoverage(px, py, 48f, 49f, dir, 16.5f, 28.0f, 5.6f));

                // 中心奶油圆点把手（可可描边 + 草莓芯）。
                Over(ref dst, cocoa, 0.5f - CircleSd(px, py, 48f, 49f, 7.2f));
                Over(ref dst, cream, 0.5f - CircleSd(px, py, 48f, 49f, 5.8f));
                Over(ref dst, berry, 0.5f - CircleSd(px, py, 48f, 49f, 2.4f));

                pixels[y * w + x] = PackColor(dst);
            }
            return Finish(pixels, w, h, "拖拽图标", Vector4.zero);
        }

        /// <summary>「滚轮」图标：奶油白滚轮胶囊（草莓防滑纹）+ 上下箭头（可可描边 + 草莓填充）。</summary>
        private static Sprite CreateWheelIcon()
        {
            const int w = 96, h = 96;
            var pixels = new Color32[w * h];
            Color cocoa = H("#4B3630"), cream = H("#FFFCF8"), berry = H("#F25D6E"), peachLight = H("#FFE3D2");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);
                HelpKeycapPlate(px, py, ref dst);

                // 上下箭头（描边层 + 草莓渐变填充层）。
                Over(ref dst, cocoa, ArrowCoverage(px, py, 48f, 49f, 0, 17f, 30f, 7.6f));
                Over(ref dst, cocoa, ArrowCoverage(px, py, 48f, 49f, 1, 17f, 30f, 7.6f));
                Color fill = Color.Lerp(H("#E8505F"), H("#FF9AA8"), Mathf.InverseLerp(20f, 78f, py));
                Over(ref dst, fill, ArrowCoverage(px, py, 48f, 49f, 0, 18.5f, 27.5f, 4.8f));
                Over(ref dst, fill, ArrowCoverage(px, py, 48f, 49f, 1, 18.5f, 27.5f, 4.8f));

                // 滚轮本体：居中竖向胶囊（可可描边 + 蜜桃圈 + 奶油内芯 + 草莓防滑纹）。
                Over(ref dst, cocoa, 0.5f - RoundedSd(px, py, 48f, 49f, 10.8f, 14.2f, 10.4f));
                Over(ref dst, peachLight, 0.5f - RoundedSd(px, py, 48f, 49f, 8.7f, 12.1f, 8.4f));
                Over(ref dst, cream, 0.5f - RoundedSd(px, py, 48f, 49f, 6.0f, 9.8f, 5.8f));
                for (int k = -1; k <= 1; k++) Over(ref dst, berry, 0.5f - RoundedSd(px, py, 48f, 49f + k * 4.5f, 4.3f, 1.5f, 1.5f));
                Over(ref dst, H("#FFE08A"), 0.5f - CircleSd(px, py, 44.6f, 56.6f, 1.7f));

                pixels[y * w + x] = PackColor(dst);
            }
            return Finish(pixels, w, h, "滚轮图标", Vector4.zero);
        }

        /// <summary>上亮下透柔和光带：顶部强、向下淡出，左右边缘柔化（避免生硬矩形边）。</summary>
        private static Sprite CreateGlossBand()
        {
            const int w = 64, h = 32;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float vert = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((v - 0.30f) / 0.55f));
                float hz = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.20f));
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(vert * hz) * 255f));
            }
            return Finish(pixels, w, h, "糖果高光", Vector4.zero);
        }
        private static Sprite CreateShadeBand()
        {
            const int w = 64, h = 32;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float vert = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((v - 0.06f) / 0.62f));
                float hz = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.16f));
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(vert * hz) * 255f));
            }
            return Finish(pixels, w, h, "糖果底影", Vector4.zero);
        }
        private static Sprite CreateSheen()
        {
            const int w = 128, h = 128;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float c = u + (v - 0.5f) * 0.55f;
                float band = Mathf.Exp(-Mathf.Pow((c - 0.5f) / 0.17f, 2f));
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(v, 1f - v) / 0.22f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.10f));
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(band * edge) * 255f));
            }
            return Finish(pixels, w, h, "糖霜斜光", Vector4.zero);
        }
        private static Sprite CreateRays()
        {
            const int w = 512, h = 512;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = ((x + 0.5f) / w - 0.5f) * 2f, dy = ((y + 0.5f) / h - 0.5f) * 2f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float rayA = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(ang * 7f + 0.6f)), 5f);
                float rayB = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(ang * 11f + 1.7f)), 9f) * 0.6f;
                float ray = Mathf.Max(rayA, rayB);
                float radial = Mathf.SmoothStep(0f, 0.10f, r) * (1f - Mathf.SmoothStep(0.62f, 1f, r));
                float core = Mathf.Exp(-Mathf.Pow(r / 0.17f, 2f)) * 0.8f;
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(radial * ray + core) * 255f));
            }
            return Finish(pixels, w, h, "星芒射线", Vector4.zero);
        }
        private static Sprite CreateStreak()
        {
            const int w = 64, h = 16;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float a = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(u * Mathf.PI)), 1.4f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(v * Mathf.PI)), 2.2f);
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
            return Finish(pixels, w, h, "流光", Vector4.zero);
        }
        private static Sprite CreateCoin()
        {
            // 128×128（64 设计坐标 ×2 超采样，结算/飞行金币放大仍清晰）。
            const int w = 128, h = 128;
            var pixels = new Color32[w * h];
            Color rim = H("#E8A22C"), gold = H("#FFD35A"), light = H("#FFE98F"), deep = H("#F2B33D"), cream = H("#FFF8E6"), shine = H("#FFFFFF");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = (x + 0.5f) * 0.5f, py = (y + 0.5f) * 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);
                Over(ref dst, rim, 0.5f - CircleSd(px, py, 32f, 32f, 29.5f));
                Over(ref dst, gold, 0.5f - CircleSd(px, py, 32f, 32f, 26.5f));
                Over(ref dst, Color.Lerp(deep, light, Mathf.InverseLerp(12f, 54f, py)), 0.5f - CircleSd(px, py, 32f, 32f, 23.0f));
                Over(ref dst, deep, Mathf.Clamp01(1f - Mathf.Abs(CircleSd(px, py, 32f, 32f, 18.5f) + 1.0f)) * 0.85f);
                Over(ref dst, gold, 0.5f - CircleSd(px, py, 32f, 32f, 17.4f));
                // 浮雕四角星。
                float dx = Mathf.Abs(px - 32f), dy = Mathf.Abs(py - 33f);
                float d = Mathf.Min(dx * 2.3f + dy, dy * 2.3f + dx);
                Over(ref dst, cream, Mathf.Clamp01(0.5f + 10.5f - d));
                float dx2 = Mathf.Abs(px - 32f), dy2 = Mathf.Abs(py - 32.4f);
                float d2 = Mathf.Min(dx2 * 2.3f + dy2, dy2 * 2.3f + dx2);
                Over(ref dst, deep, Mathf.Clamp01(0.5f + 4.2f - d2) * 0.55f);
                // 左上弧形高光。
                Over(ref dst, shine, Mathf.Clamp01(1f - Mathf.Abs(CircleSd(px, py, 32f, 32f, 22.5f)) / 2.4f) * Mathf.Clamp01((py - 34f) / 8f) * Mathf.Clamp01((px - 22f) / 12f) * 0.55f);
                pixels[y * w + x] = PackColor(dst);
            }
            return Finish(pixels, w, h, "金币", Vector4.zero);
        }

        private static float Noise01(float x, float y)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        /// <summary>程序化纸纹：暖奶油底 + 双频颗粒 + 横向纤维（alpha 0.05–0.27，叠加在卡纸/面板上做纸感）。</summary>
        private static Sprite CreateRainbowRing()
        {
            // 512×512：透明中心、粗圆环（r 0.60–0.98），5 段颜色同时可见（粉/金/薄荷/蓝/紫），段间平滑过渡、内外柔边。
            const int w = 512, h = 512;
            var pixels = new Color32[w * h];
            Color[] seg = { H("#FF8FC8"), H("#FFD264"), H("#7FE8C6"), H("#86C8FF"), H("#C3A2FF") };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = (x + 0.5f) / w, py = (y + 0.5f) / h;
                float dx = px - 0.5f, dy = py - 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f; // 0..1（到画布边）
                float ring = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 0.70f, r)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.90f, 0.995f, r)));
                float softGlow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.44f, 0.62f, r)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.74f, r)));
                float ang = Mathf.Atan2(dy, dx) / (2f * Mathf.PI); if (ang < 0f) ang += 1f;
                float segPos = ang * 5f; int i0 = (int)Mathf.Floor(segPos); float fr = segPos - i0;
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.70f, fr));
                Color c = Color.Lerp(seg[((i0 % 5) + 5) % 5], seg[(((i0 + 1) % 5) + 5) % 5], blend);
                // 环内缘略亮（奶油高光），让彩虹环更“发光”。
                c = Color.Lerp(c, H("#FFF8E8"), Mathf.Clamp01(1f - Mathf.Abs(r - 0.72f) / 0.10f) * 0.28f);
                float a = ring * 0.96f + softGlow * 0.30f;
                if (a > 0.003f) { c.a = Mathf.Clamp01(a); pixels[y * w + x] = PackColor(c); }
            }
            return Finish(pixels, w, h, "彩虹环", Vector4.zero);
        }

        private static Sprite CreateRainbowBand()
        {
            // 256×64：横向粉→金→薄荷→蓝→紫 5 色平滑渐变，上下柔边（扫光带用）。
            const int w = 256, h = 64;
            var pixels = new Color32[w * h];
            Color[] seg = { H("#FFA6D6"), H("#FFE08A"), H("#A6F2DC"), H("#A9D8FF"), H("#D6BEFF") };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w; float v = (y + 0.5f) / h;
                float pos = u * 4f; int i0 = Mathf.Clamp((int)Mathf.Floor(pos), 0, 3); float fr = pos - i0;
                Color c = Color.Lerp(seg[i0], seg[Mathf.Min(4, i0 + 1)], Mathf.SmoothStep(0f, 1f, fr));
                float a = 1f - Mathf.Abs(v - 0.5f) * 2f; a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(a * 1.15f));
                a *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 8f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) * 8f));
                if (a > 0.003f) { c.a = Mathf.Clamp01(a * 0.96f); pixels[y * w + x] = PackColor(c); }
            }
            return Finish(pixels, w, h, "彩虹带", Vector4.zero);
        }

        private static Sprite CreatePlushDollIcon()
        {
            // 256×256（128 设计坐标 ×2 超采样）：奶油小熊/兔耳娃娃头像 + 腮红 + 草莓蝴蝶结。
            const int w = 256, h = 256;
            var pixels = new Color32[w * h];
            Color outline = H("#E8A6AE"), fur = H("#FFF3E6"), furShade = H("#F7DCC8"), earIn = H("#FFC2CE");
            Color eye = H("#4B3630"), nose = H("#E2707F"), mouth = H("#B85A66"), blush = H("#FF9EAE");
            Color bow = H("#F0526B"), bowLight = H("#FF93A6"), knot = H("#FFE89A"), white = H("#FFFFFF");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = (x + 0.5f) * 0.5f, py = (y + 0.5f) * 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);
                // 耳朵（带描边 + 粉内耳）：左右各一。
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 32f, 40f, 19f));
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 96f, 40f, 19f));
                Over(ref dst, fur, 0.5f - CircleSd(px, py, 32f, 40f, 16.2f));
                Over(ref dst, fur, 0.5f - CircleSd(px, py, 96f, 40f, 16.2f));
                Over(ref dst, earIn, 0.5f - CircleSd(px, py, 33f, 39f, 8.6f));
                Over(ref dst, earIn, 0.5f - CircleSd(px, py, 95f, 39f, 8.6f));
                // 头（描边 + 奶油毛 + 顶部高光 + 下缘暖影）。
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 64f, 72f, 43f));
                Over(ref dst, fur, 0.5f - CircleSd(px, py, 64f, 72f, 40.6f));
                Over(ref dst, furShade, Mathf.Clamp01(0.5f - CircleSd(px, py, 64f, 102f, 26f)) * 0.45f);
                Over(ref dst, white, Mathf.Clamp01(1f - Mathf.Abs(CircleSd(px, py, 48f, 52f, 18f)) / 7f) * 0.35f);
                // 腮红（柔边椭圆）。
                float bx = (px - 36f) / 8.5f, by = (py - 88f) / 5.8f; Over(ref dst, blush, Mathf.Clamp01(1.6f - Mathf.Sqrt(bx * bx + by * by)) * 0.62f);
                bx = (px - 92f) / 8.5f; Over(ref dst, blush, Mathf.Clamp01(1.6f - Mathf.Sqrt(bx * bx + by * by)) * 0.62f);
                // 眼睛（深可可 + 高光）。
                Over(ref dst, eye, 0.5f - CircleSd(px, py, 47f, 72f, 5.6f));
                Over(ref dst, eye, 0.5f - CircleSd(px, py, 81f, 72f, 5.6f));
                Over(ref dst, white, 0.5f - CircleSd(px, py, 45.2f, 70.2f, 1.9f));
                Over(ref dst, white, 0.5f - CircleSd(px, py, 79.2f, 70.2f, 1.9f));
                // 鼻子（粉红椭圆）+ 小嘴。
                float nx = (px - 64f) / 5.2f, ny = (py - 80f) / 4.0f; Over(ref dst, nose, Mathf.Clamp01(1.5f - Mathf.Sqrt(nx * nx + ny * ny)));
                float mx = (px - 64f) / 7.5f, my = (py - 90f) / 3.2f; Over(ref dst, mouth, Mathf.Clamp01(1.3f - Mathf.Sqrt(mx * mx + my * my)) * 0.9f);
                // 右上草莓蝴蝶结（两翼 + 亮面 + 奶黄结）。
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 98f, 29f, 9.4f));
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 112f, 37f, 9.4f));
                Over(ref dst, bow, 0.5f - CircleSd(px, py, 98f, 29f, 7.4f));
                Over(ref dst, bow, 0.5f - CircleSd(px, py, 112f, 37f, 7.4f));
                Over(ref dst, bowLight, 0.5f - CircleSd(px, py, 96f, 27f, 3.0f));
                Over(ref dst, knot, 0.5f - CircleSd(px, py, 105f, 33f, 4.2f));
                pixels[y * w + x] = PackColor(dst);
            }
            return Finish(pixels, w, h, "娃娃图标", Vector4.zero);
        }

        private static Sprite CreatePaper()
        {
            const int w = 128, h = 128;
            var pixels = new Color32[w * h];
            Color warm = H("#FFF2E2");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float n1 = Noise01(u * 7.3f, v * 7.9f), n2 = Noise01(u * 21.1f + 3.7f, v * 17.3f + 8.1f);
                float grain = 0.55f * n1 + 0.45f * n2;
                float fiber = Mathf.Pow(Mathf.Abs(Mathf.Sin((v * 6.0f + u * 1.2f) * Mathf.PI)), 10f) * 0.35f;
                Color c = warm; c.a = Mathf.Clamp01(0.05f + 0.16f * grain + 0.06f * fiber);
                pixels[y * w + x] = PackColor(c);
            }
            return Finish(pixels, w, h, "纸纹", Vector4.zero);
        }

        /// <summary>程序化暗角：中心透明→边缘 0.85 alpha，四角最重（用于压边/聚光）。</summary>
        private static Sprite CreateVignette()
        {
            const int w = 256, h = 256;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = ((x + 0.5f) / w - 0.5f) * 2f, dy = ((y + 0.5f) / h - 0.5f) * 2f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0.48f, 1.05f, r) * 0.85f + Mathf.SmoothStep(0.88f, 1.36f, r) * 0.15f;
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
            return Finish(pixels, w, h, "暗角", Vector4.zero);
        }

        /// <summary>程序化盲盒礼盒：奶油盒身 + 星级缎带/蝴蝶结 + 草莓心形封印 + 星光高光（400×400 超采样，四档配色）。</summary>
        private static Sprite CreateGiftBox(int index)
        {
            // 400×400（200 设计坐标 ×2 超采样，放大到拆封页 ~730px 仍保持柔和边缘）。
            const int w = 400, h = 400;
            Color[] ribbonCols = { H("#5FCDB9"), H("#9B8CE0"), H("#F2B33D"), H("#E0455B") };
            Color[] ribbonDeep = { H("#2F9E8A"), H("#6C5BC2"), H("#C98E14"), H("#B22C42") };
            Color ribbon = ribbonCols[Mathf.Clamp(index, 0, 3)], ribbonDark = ribbonDeep[Mathf.Clamp(index, 0, 3)];
            Color outline = H("#7A5A54"), bodyTop = H("#FFFDF8"), bodyBottom = H("#FFE9D8"), lidTop = H("#FFFFFF"), lidBottom = H("#FFF0E2");
            Color shade = H("#F4C9B4"), cream = H("#FFF7EE"), butter = H("#FFE08A"), berry = H("#E0455B");
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = (x + 0.5f) * 0.5f, py = (y + 0.5f) * 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);
                float bodySd = RoundedSd(px, py, 100f, 80f, 60f, 45f, 12f);
                float lidSd = RoundedSd(px, py, 100f, 126f, 69f, 15f, 9f);
                // 盒身：阴影→描边→渐变填充→底部内阴影。
                Over(ref dst, outline, 0.5f - RoundedSd(px, py, 100f, 78f, 62f, 47f, 13f));
                float bodyT = Mathf.InverseLerp(35f, 125f, py);
                Over(ref dst, Color.Lerp(bodyBottom, bodyTop, bodyT), 0.5f - RoundedSd(px, py, 100f, 80f, 60f, 45f, 12f));
                Over(ref dst, shade, Mathf.Clamp01(1f - Mathf.Abs(bodySd + 1.5f) / 3.2f) * Mathf.Clamp01((py - 44f) / 14f) * 0.35f);
                // 盒身缎带（竖带 + 横带，带高光/深边）。
                float inBody = Mathf.Clamp01(0.5f - bodySd);
                Over(ref dst, ribbonDark, inBody * Mathf.Clamp01(15.5f - Mathf.Abs(px - 100f)));
                Over(ref dst, ribbon, inBody * Mathf.Clamp01(12.5f - Mathf.Abs(px - 100f)));
                Over(ref dst, ribbonDark, inBody * Mathf.Clamp01(15.5f - Mathf.Abs(py - 88f)));
                Over(ref dst, ribbon, inBody * Mathf.Clamp01(12.5f - Mathf.Abs(py - 88f)));
                Over(ref dst, Color.Lerp(ribbon, cream, 0.55f), inBody * Mathf.Clamp01(2.6f - Mathf.Abs(px - 96f)) * Mathf.Clamp01(py - 40f) * Mathf.Clamp01(120f - py) * 0.55f);
                // 盒盖：描边 + 渐变 + 下沿阴影 + 缎带。
                Over(ref dst, outline, 0.5f - RoundedSd(px, py, 100f, 125f, 71f, 17f, 10f));
                float lidT = Mathf.InverseLerp(110f, 142f, py);
                Over(ref dst, Color.Lerp(lidBottom, lidTop, lidT), 0.5f - RoundedSd(px, py, 100f, 126f, 69f, 15f, 9f));
                float inLid = Mathf.Clamp01(0.5f - lidSd);
                Over(ref dst, ribbonDark, inLid * Mathf.Clamp01(15.5f - Mathf.Abs(px - 100f)));
                Over(ref dst, ribbon, inLid * Mathf.Clamp01(12.5f - Mathf.Abs(px - 100f)));
                Over(ref dst, ribbonDark, inLid * Mathf.Clamp01(1.8f - Mathf.Abs(py - 112.5f)) * 0.55f);
                Over(ref dst, Color.Lerp(ribbon, cream, 0.6f), inLid * Mathf.Clamp01(2.4f - Mathf.Abs(px - 95.5f)) * Mathf.Clamp01(py - 118f) * 0.6f);
                // 蝴蝶结：左右环 + 结心 + 飘带。
                float loopL = 1f - Mathf.Sqrt((px - 77f) * (px - 77f) / 676f + (py - 152f) * (py - 152f) / 256f);
                float loopR = 1f - Mathf.Sqrt((px - 123f) * (px - 123f) / 676f + (py - 152f) * (py - 152f) / 256f);
                Over(ref dst, outline, Mathf.Clamp01((loopL + 0.075f) * 30f));
                Over(ref dst, ribbon, Mathf.Clamp01((loopL + 0.02f) * 30f));
                Over(ref dst, outline, Mathf.Clamp01((loopR + 0.075f) * 30f));
                Over(ref dst, ribbon, Mathf.Clamp01((loopR + 0.02f) * 30f));
                Over(ref dst, Color.Lerp(ribbon, cream, 0.55f), Mathf.Clamp01((loopL + 0.02f) * 30f) * Mathf.Clamp01((py - 156f) / 6f) * 0.6f + Mathf.Clamp01((loopR + 0.02f) * 30f) * Mathf.Clamp01((py - 156f) / 6f) * 0.6f);
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 100f, 150f, 12.5f));
                Over(ref dst, ribbon, 0.5f - CircleSd(px, py, 100f, 150f, 10f));
                Over(ref dst, Color.Lerp(ribbon, cream, 0.55f), 0.5f - CircleSd(px, py, 97f, 153f, 3.2f));
                // 草莓心形封印（奶油描边 + 草莓红心）。
                float heartCov = HeartCov(px, py, 100f, 92f, 11.5f, 11f);
                Over(ref dst, cream, Mathf.Clamp01(HeartCov(px, py, 100f, 92f, 13.5f, 13f) * 2.4f));
                Over(ref dst, berry, heartCov);
                Over(ref dst, Color.Lerp(berry, cream, 0.6f), heartCov * Mathf.Clamp01(1f - Mathf.Abs(px - 97f) / 3.5f) * Mathf.Clamp01((py - 95f) / 5f) * 0.65f);
                // 星光：左上大星 + 右上/左下小星。
                float d1 = Mathf.Min(Mathf.Abs(px - 45f) * 2.2f + Mathf.Abs(py - 162f), Mathf.Abs(py - 162f) * 2.2f + Mathf.Abs(px - 45f));
                Over(ref dst, cream, Mathf.Clamp01(0.5f + 9.5f - d1));
                float d2 = Mathf.Min(Mathf.Abs(px - 158f) * 2.2f + Mathf.Abs(py - 168f), Mathf.Abs(py - 168f) * 2.2f + Mathf.Abs(px - 158f));
                Over(ref dst, butter, Mathf.Clamp01(0.5f + 6.5f - d2));
                float d3 = Mathf.Min(Mathf.Abs(px - 163f) * 2.2f + Mathf.Abs(py - 56f), Mathf.Abs(py - 56f) * 2.2f + Mathf.Abs(px - 163f));
                Over(ref dst, cream, Mathf.Clamp01(0.5f + 5.5f - d3));
                pixels[y * w + x] = PackColor(dst);
            }
            return Finish(pixels, w, h, "盲盒礼盒", Vector4.zero);
        }

        private static Sprite Finish(Color32[] pixels, int w, int h, string label, Vector4 border)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = label,
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = label;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
