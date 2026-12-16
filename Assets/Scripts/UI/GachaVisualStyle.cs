using UnityEngine;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 「午夜玻璃珍品店」视觉底层：墨绿/酒红/黄铜/奶油色板、档案卡纸与墨绿漆面渐变、黄铜线框，
    /// 一次生成、全工程共享复用。去霓虹渐变与糖果圆角。
    /// </summary>
    public static class GachaVisualStyle
    {
        // 色板唯一来源：docs/superpowers/specs/2026-12-16-midnight-glass-boutique-design.md 第一节 7 审美与字体。
        public static readonly Color EmeraldBlack = H("#0B1412"); // 墨绿黑
        public static readonly Color Pine = H("#12211D");          // 松绿
        public static readonly Color Raised = H("#1B302A");        // 抬升
        public static readonly Color Wine = H("#4C2028");          // 酒红
        public static readonly Color Brass = H("#C9A35B");         // 黄铜
        public static readonly Color BrassBright = H("#E4C47E");   // 亮铜
        public static readonly Color Cream = H("#F2E7D3");         // 奶油
        public static readonly Color WarmGray = H("#A99E8A");      // 暖灰
        public static readonly Color Verdigris = H("#4F9C88");     // 铜绿
        public static readonly Color BloodRed = H("#8E3A44");      // 血红
        public static readonly Color Hairline = H("#3A4A42");      // 线
        // 奶油档案卡上的墨色（保证小字/售价在纸面上的对比度）。
        public static readonly Color CardInk = H("#15231E");
        public static readonly Color CardInkSoft = H("#5F5644");
        public static readonly Color CardPrice = H("#5A2229");

        // 旧字段保留给既有调用方（GameBootstrap 等），含义映射到新色板。
        public static readonly Color Backdrop = EmeraldBlack;
        public static readonly Color Panel = Pine;
        public static readonly Color Text = Cream;
        public static readonly Color Muted = WarmGray;
        public static readonly Color Gold = Brass;

        private static Sprite _roundedPanel, _pill, _capsule, _circle, _disc, _ring, _innerGlow, _frame, _boxIcon;
        private static readonly Sprite[] _cardGradients = new Sprite[4];
        private static readonly Sprite[] _sealedGradients = new Sprite[4];

        // 星级色：3★ 玉青 / 4★ 暮紫 / 5★ 黄铜 / 6★ 绛红。
        private static readonly Color[] StarColors =
        {
            H("#6FA8A0"), H("#9A82B8"), H("#D8B25C"), H("#C24C58")
        };

        public static Sprite RoundedPanel { get { if (_roundedPanel == null) _roundedPanel = CreateShape(0); return _roundedPanel; } }
        public static Sprite Pill { get { if (_pill == null) _pill = CreateShape(3); return _pill; } }
        public static Sprite Capsule { get { if (_capsule == null) _capsule = CreateShape(6); return _capsule; } }
        public static Sprite Circle { get { if (_circle == null) _circle = CreateShape(4); return _circle; } }
        public static Sprite Disc { get { if (_disc == null) _disc = CreateShape(1); return _disc; } }
        public static Sprite Ring { get { if (_ring == null) _ring = CreateShape(2); return _ring; } }
        public static Sprite InnerGlow { get { if (_innerGlow == null) _innerGlow = CreateShape(5); return _innerGlow; } }
        /// <summary>黄铜细线框（9 宫格，透明中心 + 2px 圆角描边），用于面板/按钮/卡片描边。</summary>
        public static Sprite Frame { get { if (_frame == null) _frame = CreateShape(7); return _frame; } }
        /// <summary>右下角「开盒/商店」入口图标：酒红缎带 + 黄铜珍品匣 + 星屑（96×96 透明底）。</summary>
        public static Sprite BoxIcon { get { if (_boxIcon == null) _boxIcon = CreateBoxIcon(); return _boxIcon; } }

        /// <summary>星级主色：3★ 玉青、4★ 暮紫、5★ 黄铜、6★ 绛红。</summary>
        public static Color Accent(RarityTier rarity)
        {
            return StarColors[Mathf.Clamp((int)rarity - 3, 0, 3)];
        }

        /// <summary>压在深色底/药丸上的星级文字色：主色向奶油提亮，保证可读。</summary>
        public static Color AccentText(RarityTier rarity)
        {
            return Color.Lerp(Accent(rarity), Cream, 0.42f);
        }

        /// <summary>药丸/标签底：墨绿黑与星级色混合，奶油字在上面可读。</summary>
        public static Color DeepAccent(RarityTier rarity)
        {
            return Color.Lerp(EmeraldBlack, Accent(rarity), 0.42f);
        }

        /// <summary>形态主色（数据契约：普通暖灰 / 优质黄铜 / 稀有绛红）。</summary>
        public static Color FormAccent(int dollTier)
        {
            int tier = Mathf.Clamp(dollTier, 0, 2);
            return CollectibleDatabase.GetFormAccent(tier);
        }

        /// <summary>形态光晕色（数据契约：普通铜绿 / 优质亮铜 / 稀有亮铜）。</summary>
        public static Color FormGlow(int dollTier)
        {
            int tier = Mathf.Clamp(dollTier, 0, 2);
            return CollectibleDatabase.GetFormGlow(tier);
        }

        /// <summary>形态标签文案：如「普通形态」「优质形态」「稀有形态」。</summary>
        public static string FormLabel(int dollTier)
        {
            string name = CollectibleDatabase.GetFormName(dollTier);
            if (string.IsNullOrEmpty(name)) name = dollTier >= 2 ? "稀有" : dollTier == 1 ? "优质" : "普通";
            return name.EndsWith("形态", System.StringComparison.Ordinal) ? name : name + "形态";
        }

        /// <summary>卡面（奶油档案卡纸 + 星色微染 + 纸纤维）竖向渐变，9 宫格圆角 12。</summary>
        public static Sprite CardGradient(RarityTier rarity)
        {
            int index = RarityIndex(rarity);
            if (_cardGradients[index] == null) _cardGradients[index] = CreateGradient(index, false);
            return _cardGradients[index];
        }

        /// <summary>未翻开卡背（墨绿漆面 + 星色/形态光晕 + 黄铜菱格暗纹），9 宫格圆角 12。</summary>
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
            string label;
            float radius = 12f, glow = 0f, thickness = 2.2f;
            Vector4 border = Vector4.zero;
            switch (kind)
            {
                case 1: label = "暖光柔光圆"; break;
                case 2: label = "黄铜圆环"; break;
                case 3: label = "黄铜圆角按钮"; border = new Vector4(16, 16, 16, 16); break;
                case 4: label = "实心圆"; radius = 30f; break;
                case 5: label = "内发光"; glow = 10f; border = new Vector4(18, 18, 18, 18); break;
                case 6: label = "圆角细条"; radius = 10f; border = new Vector4(10, 0, 10, 0); break;
                case 7: label = "黄铜线框"; border = new Vector4(16, 16, 16, 16); break;
                default: label = "墨绿圆角面板"; border = new Vector4(16, 16, 16, 16); break;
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
                else
                {
                    // 圆角矩形有向距离场：内部为负，边缘 0，外部为正。
                    float qx = Mathf.Abs(px - hw) - (hw - radius);
                    float qy = Mathf.Abs(py - hh) - (hh - radius);
                    float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float sd = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    if (kind == 7)
                    {
                        // 只在边缘内侧 thickness 像素处保留描边。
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
            const float radius = 12f;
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
                    // 墨绿漆面卡背：上深松绿、下墨绿黑，顶部偏中一束星色暖光。
                    Color top = H("#1A322B"), mid = H("#0F1F1B"), bottom = H("#081210");
                    c = t < 0.45f ? Color.Lerp(top, mid, Mathf.SmoothStep(0f, 1f, t / 0.45f))
                                  : Color.Lerp(mid, bottom, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f));
                    float halo = Mathf.Exp(-((u - 0.5f) * (u - 0.5f) * 7f + (t - 0.36f) * (t - 0.36f) * 9f));
                    c = Color.Lerp(c, accent, halo * 0.24f);
                    c = Color.Lerp(c, BrassBright, halo * halo * 0.08f);
                    // 黄铜菱格暗纹：斜向细线交织，弱到不影响文字。
                    float l1 = Mathf.Abs(Mathf.Repeat((u + t * 0.62f) * 5f, 1f) - 0.5f);
                    float l2 = Mathf.Abs(Mathf.Repeat((u - t * 0.62f) * 5f, 1f) - 0.5f);
                    float lattice = 1f - Mathf.SmoothStep(0f, 0.055f, Mathf.Min(l1, l2));
                    float fade = Mathf.SmoothStep(0f, 0.22f, t) * (1f - Mathf.SmoothStep(0.72f, 0.98f, t));
                    c = Color.Lerp(c, Brass, lattice * fade * 0.16f);
                    // 底边压暗，给星星/文字留对比。
                    c = Color.Lerp(c, H("#050B09"), Mathf.SmoothStep(0.72f, 1f, t) * 0.35f);
                }
                else
                {
                    // 奶油档案卡纸：微暖纸色、顶部星色轻染、纸纤维与旧边。
                    Color top = H("#F8F0E1"), mid = H("#F1E6D1"), bottom = H("#E5D6BA");
                    c = t < 0.45f ? Color.Lerp(top, mid, Mathf.SmoothStep(0f, 1f, t / 0.45f))
                                  : Color.Lerp(mid, bottom, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f));
                    c = Color.Lerp(c, accent, (1f - Mathf.Clamp01(t * 2.2f)) * 0.10f);
                    float grain = ValueNoise(u * 22f, t * 34f) - 0.5f;
                    float fiber = Mathf.Sin((u * 30f + t * 5f) * 6.2831f) - 0.5f;
                    float shade = 1f + grain * 0.045f + fiber * 0.012f;
                    c = new Color(c.r * shade, c.g * shade, c.b * shade * 0.992f, 1f);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(t, 1f - t));
                    c = Color.Lerp(c, H("#D6C3A0"), Mathf.SmoothStep(0.09f, 0f, edge) * 0.42f);
                }
                float dx = x + 0.5f - w * 0.5f, dy = y + 0.5f - h * 0.5f;
                float qx = Mathf.Abs(dx) - (w * 0.5f - radius);
                float qy = Mathf.Abs(dy) - (h * 0.5f - radius);
                float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                float sd = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                c.a = Mathf.Clamp01(0.5f - sd);
                pixels[y * w + x] = c;
            }
            return Finish(pixels, w, h, sealedBack ? "墨绿卡背" : "奶油卡面", new Vector4(20, 24, 20, 24));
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

        /// <summary>程序化绘制「珍品匣」入口图标：黄铜匣身/匣盖 + 酒红缎带蝴蝶结 + 奶油锁扣 + 星屑。</summary>
        private static Sprite CreateBoxIcon()
        {
            const int w = 96, h = 96;
            var pixels = new Color32[w * h];
            Color outline = H("#4E381A"), white = H("#FFF4DC"), spark = H("#FFF0CC");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                Color dst = new Color(0f, 0f, 0f, 0f);

                // 星屑（四角菱形）
                Over(ref dst, spark, 0.5f - (Mathf.Abs(px - 82f) + Mathf.Abs(py - 84f) - 4.6f));
                Over(ref dst, spark, 0.5f - (Mathf.Abs(px - 13f) + Mathf.Abs(py - 82f) - 3.2f));
                Over(ref dst, spark, 0.5f - (Mathf.Abs(px - 86f) + Mathf.Abs(py - 28f) - 2.6f));

                // 匣身：深铜描边 + 铜面竖向渐变
                Over(ref dst, outline, 0.5f - RoundedSd(px, py, 48f, 38f, 28.5f, 17.5f, 6.5f));
                float bodyT = Mathf.InverseLerp(20f, 56f, py);
                Over(ref dst, Color.Lerp(H("#A07C42"), H("#D9B46C"), bodyT), 0.5f - RoundedSd(px, py, 48f, 38f, 27f, 16f, 5.5f));
                // 匣身底部压暗
                Over(ref dst, H("#8A6838"), 0.5f - RoundedSd(px, py, 48f, 24.5f, 25f, 3f, 2f));

                // 匣盖：深铜描边 + 亮铜渐变
                Over(ref dst, outline, 0.5f - RoundedSd(px, py, 48f, 57f, 32.5f, 9.5f, 5f));
                float lidT = Mathf.InverseLerp(48f, 66f, py);
                Over(ref dst, Color.Lerp(H("#C9A35B"), H("#E8CA88"), lidT), 0.5f - RoundedSd(px, py, 48f, 57f, 31f, 8f, 4f));
                Over(ref dst, Color.Lerp(white, H("#E4C47E"), 0.5f), 0.5f - RoundedSd(px, py, 48f, 62.6f, 24f, 1.4f, 1.4f));

                // 酒红竖向缎带（跨过匣盖与匣身）
                Over(ref dst, H("#3A161D"), 0.5f - RoundedSd(px, py, 48f, 42f, 7.5f, 25f, 2.5f));
                float ribT = Mathf.InverseLerp(17f, 67f, py);
                Over(ref dst, Color.Lerp(H("#5E252E"), H("#A84552"), ribT), 0.5f - RoundedSd(px, py, 48f, 42f, 6f, 24f, 2f));
                Over(ref dst, Color.Lerp(H("#8E3A44"), H("#C86772"), ribT), 0.5f - RoundedSd(px, py, 48f, 42f, 1.2f, 23f, 1f));

                // 蝴蝶结：两环 + 结心
                for (int side = -1; side <= 1; side += 2)
                {
                    float cx = 48f + side * 11.5f, cy = 75f;
                    float outer = CircleSd(px, py, cx, cy, 10.2f);
                    float inner = CircleSd(px, py, cx, cy, 4.6f);
                    float ringCov = Mathf.Clamp01(0.5f - outer) * Mathf.Clamp01(0.5f + inner);
                    Over(ref dst, Color.Lerp(H("#5E252E"), H("#B04955"), Mathf.Clamp01((py - 66f) / 18f)), ringCov);
                }
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 48f, 75f, 5.2f));
                Over(ref dst, H("#E4C47E"), 0.5f - CircleSd(px, py, 48f, 75f, 4.2f));

                // 锁扣：奶油圆片 + 酒红芯
                Over(ref dst, outline, 0.5f - CircleSd(px, py, 48f, 40f, 7.2f));
                Over(ref dst, white, 0.5f - CircleSd(px, py, 48f, 40f, 6f));
                Over(ref dst, H("#4C2028"), 0.5f - CircleSd(px, py, 48f, 40f, 2.6f));

                pixels[y * w + x] = new Color32(
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.r) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.g) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.b) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(dst.a) * 255f));
            }
            return Finish(pixels, w, h, "珍品匣图标", Vector4.zero);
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
