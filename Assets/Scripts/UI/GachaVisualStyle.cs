using UnityEngine;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>抽卡专用深色视觉与一次生成、共享复用的轻量图形。</summary>
    public static class GachaVisualStyle
    {
        public static readonly Color Backdrop = CollectibleDatabase.Hex("#090D1C");
        public static readonly Color Panel = CollectibleDatabase.Hex("#151E35");
        public static readonly Color Text = CollectibleDatabase.Hex("#F5F8FF");
        public static readonly Color Muted = CollectibleDatabase.Hex("#A7B6D1");

        private static Sprite _roundedPanel, _disc, _ring;
        public static Sprite RoundedPanel => _roundedPanel != null ? _roundedPanel : (_roundedPanel = CreateSprite(0));
        public static Sprite Disc => _disc != null ? _disc : (_disc = CreateSprite(1));
        public static Sprite Ring => _ring != null ? _ring : (_ring = CreateSprite(2));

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

        private static Sprite CreateSprite(int shape)
        {
            const int size = 64;
            string label = shape == 0 ? "抽卡圆角面板" : shape == 1 ? "抽卡柔光圆" : "抽卡中空圆环";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = label,
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f;
                float dy = y + 0.5f - size * 0.5f;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha;
                if (shape == 0)
                {
                    // 12 像素圆角与九宫格边界一致，拉伸时只扩展中间区域。
                    float qx = Mathf.Max(Mathf.Abs(dx) - 20f, 0f);
                    float qy = Mathf.Max(Mathf.Abs(dy) - 20f, 0f);
                    alpha = Mathf.Clamp01(12f - Mathf.Sqrt(qx * qx + qy * qy));
                }
                else if (shape == 1)
                {
                    float falloff = Mathf.Clamp01(1f - radius / 31f);
                    alpha = falloff * falloff;
                }
                else
                {
                    // 中心完全透明；内外缘各留一像素柔化。
                    alpha = Mathf.Clamp01(1.5f - Mathf.Abs(radius - 28.5f));
                }
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f,
                0, SpriteMeshType.FullRect, shape == 0 ? new Vector4(12, 12, 12, 12) : Vector4.zero);
            sprite.name = label;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
