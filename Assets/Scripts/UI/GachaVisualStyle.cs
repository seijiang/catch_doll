using UnityEngine;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>糖果霓虹视觉：色板、圆角/胶囊/圆形图形与品质渐变，一次生成、全工程共享复用。</summary>
    public static class GachaVisualStyle
    {
        public static readonly Color Backdrop = CollectibleDatabase.Hex("#090D1C");
        public static readonly Color Panel = CollectibleDatabase.Hex("#161B36");
        public static readonly Color Text = CollectibleDatabase.Hex("#FFF6E6");
        public static readonly Color Muted = CollectibleDatabase.Hex("#B8C1E0");
        public static readonly Color Gold = CollectibleDatabase.Hex("#FFD166");

        private static Sprite _roundedPanel, _pill, _capsule, _circle, _disc, _ring, _innerGlow;
        private static readonly Sprite[] _cardGradients = new Sprite[4];
        private static readonly Sprite[] _sealedGradients = new Sprite[4];
        private static readonly float[] StopPositions = { 0f, 0.26f, 0.52f, 0.78f, 1f };

        // 品质色是唯一来源：3★ 天蓝 / 4★ 紫 / 5★ 金 / 6★ 绯红。渐变在品质色上向深处压暗，保证名称与售价可读。
        private static readonly Color[][] FrontStops =
        {
            new[] { H("#7FE3FF"), H("#38BDF8"), H("#1C7BE0"), H("#13408F"), H("#0B1F49") },
            new[] { H("#E2B8FF"), H("#C084FC"), H("#8B46E8"), H("#4A2596"), H("#1D0F3D") },
            new[] { H("#FFE28F"), H("#FBBF24"), H("#E08A0A"), H("#7E4307"), H("#2C1806") },
            new[] { H("#FF9DB1"), H("#FF3B5C"), H("#D8143F"), H("#7A0E29"), H("#2E0814") }
        };

        public static Sprite RoundedPanel { get { if (_roundedPanel == null) _roundedPanel = CreateShape(0); return _roundedPanel; } }
        public static Sprite Pill { get { if (_pill == null) _pill = CreateShape(3); return _pill; } }
        public static Sprite Capsule { get { if (_capsule == null) _capsule = CreateShape(6); return _capsule; } }
        public static Sprite Circle { get { if (_circle == null) _circle = CreateShape(4); return _circle; } }
        public static Sprite Disc { get { if (_disc == null) _disc = CreateShape(1); return _disc; } }
        public static Sprite Ring { get { if (_ring == null) _ring = CreateShape(2); return _ring; } }
        public static Sprite InnerGlow { get { if (_innerGlow == null) _innerGlow = CreateShape(5); return _innerGlow; } }

        public static Color Accent(RarityTier rarity)
        {
            switch (rarity)
            {
                case RarityTier.Epic4: return new Color32(0xC0, 0x84, 0xFC, 0xFF);
                case RarityTier.Legend5: return new Color32(0xFB, 0xBF, 0x24, 0xFF);
                case RarityTier.Mythic6: return new Color32(0xFF, 0x3B, 0x5C, 0xFF);
                default: return new Color32(0x38, 0xBD, 0xF8, 0xFF);
            }
        }

        /// <summary>卡面竖向品质渐变（9 宫格，圆角 16）：上部饱和品质色、下部压暗给文字留对比。</summary>
        public static Sprite CardGradient(RarityTier rarity)
        {
            int index = RarityIndex(rarity);
            if (_cardGradients[index] == null) _cardGradients[index] = CreateGradient(index, false);
            return _cardGradients[index];
        }

        /// <summary>未翻开卡背的深色品质渐变（9 宫格，圆角 16）。</summary>
        public static Sprite SealedGradient(RarityTier rarity)
        {
            int index = RarityIndex(rarity);
            if (_sealedGradients[index] == null) _sealedGradients[index] = CreateGradient(index, true);
            return _sealedGradients[index];
        }

        private static int RarityIndex(RarityTier rarity) { return Mathf.Clamp((int)rarity - 3, 0, 3); }
        private static Color H(string hex) { return CollectibleDatabase.Hex(hex); }

        private static Sprite CreateShape(int kind)
        {
            int w = 64, h = 64;
            if (kind == 6) h = 20;
            string label;
            float radius = 18f, glow = 0f;
            Vector4 border = Vector4.zero;
            switch (kind)
            {
                case 1: label = "糖果柔光圆"; break;
                case 2: label = "糖果圆环"; break;
                case 3: label = "糖果胶囊按钮"; radius = 28f; border = new Vector4(30, 30, 30, 30); break;
                case 4: label = "糖果实心圆"; radius = 30f; break;
                case 5: label = "糖果内发光"; radius = 18f; glow = 10f; border = new Vector4(20, 20, 20, 20); break;
                case 6: label = "糖果圆角条"; radius = 10f; border = new Vector4(10, 0, 10, 0); break;
                default: label = "糖果圆角面板"; radius = 18f; border = new Vector4(20, 20, 20, 20); break;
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
                    alpha = Mathf.Clamp01(0.5f - sd);
                    if (glow > 0f) alpha *= Mathf.Clamp01(1f + sd / glow);
                }
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
            }
            return Finish(pixels, w, h, label, border);
        }

        private static Sprite CreateGradient(int index, bool sealedBack)
        {
            const int w = 96, h = 160;
            const float radius = 16f;
            Color accent = Accent((RarityTier)(index + 3));
            var pixels = new Color32[w * h];
            Color[] stops = FrontStops[index];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float t = 1f - (y + 0.5f) / h; // 0 顶部，1 底部
                Color c;
                if (sealedBack)
                {
                    Color top = Color.Lerp(new Color(0.16f, 0.18f, 0.40f), accent, 0.38f);
                    Color mid = new Color(0.085f, 0.105f, 0.24f);
                    Color bottom = new Color(0.035f, 0.045f, 0.10f);
                    c = t < 0.45f ? Color.Lerp(top, mid, Mathf.SmoothStep(0f, 1f, t / 0.45f))
                                  : Color.Lerp(mid, bottom, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f));
                    float glow = Mathf.Exp(-((u - 0.5f) * (u - 0.5f) * 10f + (t - 0.40f) * (t - 0.40f) * 10f));
                    c = Color.Lerp(c, accent, glow * 0.35f);
                    c = Color.Lerp(c, Color.white, glow * glow * 0.08f);
                }
                else
                {
                    c = SampleStops(stops, t);
                    // 顶部暖白高光：模拟灯牌打在糖果包装上的反光。
                    float hi = Mathf.Pow(Mathf.Clamp01(1f - t * 1.35f), 2f);
                    hi *= 0.55f + 0.45f * (1f - Mathf.Abs(u - 0.5f) * 2f);
                    c = Color.Lerp(c, new Color(1f, 0.97f, 0.90f), hi * 0.30f);
                    // 图稿窗后的中心柔光。
                    float halo = Mathf.Exp(-((u - 0.5f) * (u - 0.5f) * 7f + (t - 0.40f) * (t - 0.40f) * 14f));
                    c = Color.Lerp(c, Color.white, halo * 0.14f);
                    // 下部压暗，名称/品相/售价直接压在深色品质底上，不靠描边硬撑。
                    float dark = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 0.98f, t));
                    c = Color.Lerp(c, new Color(0.035f, 0.045f, 0.095f), dark * 0.62f);
                }
                float dx = x + 0.5f - w * 0.5f, dy = y + 0.5f - h * 0.5f;
                float qx = Mathf.Abs(dx) - (w * 0.5f - radius);
                float qy = Mathf.Abs(dy) - (h * 0.5f - radius);
                float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                float sd = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                c.a = Mathf.Clamp01(0.5f - sd);
                pixels[y * w + x] = c;
            }
            return Finish(pixels, w, h, sealedBack ? "卡背品质渐变" : "卡面品质渐变", new Vector4(20, 24, 20, 24));
        }

        private static Color SampleStops(Color[] stops, float t)
        {
            for (int i = 1; i < StopPositions.Length; i++)
            {
                if (t <= StopPositions[i])
                    return Color.Lerp(stops[i - 1], stops[i], Mathf.InverseLerp(StopPositions[i - 1], StopPositions[i], t));
            }
            return stops[stops.Length - 1];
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
