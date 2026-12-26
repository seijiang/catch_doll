using System.Collections.Generic;
using UnityEngine;

namespace CatchDoll.Data
{
    /// <summary>晴空游园会藏品共用一张透明图集。缺图时仍可使用本地矢量画稿。</summary>
    public static class CollectibleIconFactory
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static Sprite _cardBackSprite, _plushBurstSprite, _roundedPanelSprite;
        public const int IconResolution = 384;
        public static int CachedIconCount => Cache.Count;

        // 与 tools/Fairground/Icons/draw.py 的 ART 一致，独立于配表的排列顺序。
        private static readonly string[] AtlasGlyphs =
        {
            "cassette", "cat", "bottle", "robot", "orb", "vinyl", "camera", "musicbox",
            "vase", "gem", "badge", "headset", "watch", "mecha", "perfume", "synth",
            "cube", "butterfly", "ring", "globe", "mask", "gem2", "sneaker", "scale",
            "bear", "tourbillon", "scarab", "egg", "console", "sunmask", "meteor", "pegasus",
            "scepter", "diamond", "seal", "car", "ruby", "dragon", "crown", "phoenix",
            "key", "orrery", "god_doll", "starcore", "sword", "blackcard", "chalice", "escape_key"
        };
        private static Texture2D _atlas;
        private static bool _atlasMissing;

        /// <summary>配表热重载时清空图标缓存；下次 GetIcon 按新目录/新 icon data URL 重新解码。</summary>
        public static void ClearCache()
        {
            Cache.Clear();
        }

        private static Sprite FromAtlas(CollectibleDef def)
        {
            if (_atlasMissing) return null;
            int index = System.Array.IndexOf(AtlasGlyphs, def.glyph);
            if (index < 0) return null;
            if (_atlas == null)
            {
                _atlas = Resources.Load<Texture2D>("FairgroundIcons/Treasures");
                _atlasMissing = _atlas == null;
                if (_atlasMissing) return null;
            }
            const int columns = 8, rows = 6;
            int size = _atlas.width / columns;
            if (size == 0 || size * columns != _atlas.width || size * rows != _atlas.height) return null;
            // 图稿从左上起排，Unity 的贴图坐标从左下起算。
            var rect = new Rect(index % columns * size, (rows - 1 - index / columns) * size, size, size);
            var icon = Sprite.Create(_atlas, rect, new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            if (icon != null) icon.name = "藏品_" + def.id;
            return icon;
        }

        /// <summary>可选的 deepseek-flash 自定义图标（catalog 里的 PNG data URL）：解码为 384 左右贴图；失败返回 null 回退图集/画稿。</summary>
        private static Sprite FromCustomIcon(CollectibleDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.icon)) return null;
            const string prefix = "data:image/png;base64,";
            if (!def.icon.StartsWith(prefix, System.StringComparison.Ordinal)) return null;
            try
            {
                byte[] bytes = System.Convert.FromBase64String(def.icon.Substring(prefix.Length));
                if (bytes == null || bytes.Length < 8 || bytes.Length > 540000) return null;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(bytes, false))
                {
                    Object.Destroy(tex);
                    return null;
                }
                tex.name = "CustomIcon_" + def.id;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
                if (sprite != null) sprite.name = "藏品_" + def.id;
                return sprite;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[CollectibleIconFactory] 自定义图标解码失败，回退 glyph 图集：" + def.id + " / " + e.Message);
                return null;
            }
        }

        public static Sprite GetIcon(CollectibleDef def)
        {
            if (def == null) return null;
            if (Cache.TryGetValue(def.id, out var sprite) && sprite != null) return sprite;
            sprite = FromCustomIcon(def);
            if (sprite != null) return Cache[def.id] = sprite;
            sprite = FromAtlas(def);
            if (sprite != null) return Cache[def.id] = sprite;
            var p = new Painter(IconResolution, IconResolution);
            Color a = Color.Lerp(def.accent, H("#F3EFE5"), 0.12f), b = def.sub;
            Color gold = H("#D8B985"), white = H("#F8F3E8"), dark = H("#172C3C"), silver = H("#BBCBD0");
            p.E(60, 104, 35, 3, new Color(0.02f, 0.06f, 0.09f, 0.18f));
            // 坐标沿用原项目SVG的120单位画板；各品类保留器物结构与专属纹理，而不是同形换色。
            switch (def.glyph)
            {
                case "cassette":
                    p.R(18, 31, 84, 57, 5, a, silver, 1); p.R(25, 38, 70, 25, 3, dark);
                    p.R(29, 68, 62, 12, 1, white); p.L(36, 73, 84, 73, 1, b);
                    foreach (float x in new[] { 42f, 78f }) { p.E(x, 50, 9, 9, silver); p.E(x, 50, 4, 4, dark); }
                    p.P(b, 1, silver, 32, 87, 39, 77, 81, 77, 88, 87);
                    p.R(42, 82, 36, 3, 0, gold); Screws(p, 24, 37, 96, 82, dark); break;
                case "cat":
                    p.P(a, 1.2f, silver, 32, 51, 29, 22, 47, 35, 74, 35, 91, 22, 88, 53);
                    p.E(59, 70, 29, 33, a, silver, 1); p.E(59, 51, 28, 22, a, silver, 1);
                    p.E(33, 70, 9, 19, a, silver, 1); p.E(87, 52, 8, 18, a, silver, 1);
                    p.L(43, 51, 50, 51, 2, dark); p.L(68, 51, 75, 51, 2, dark);
                    p.P(b, 0, b, 56, 58, 64, 58, 60, 63); p.L(60, 62, 60, 67, 1.2f, dark);
                    p.R(39, 71, 42, 6, 2, b); p.E(60, 86, 12, 14, gold, white, 1); p.L(60, 78, 60, 93, 2, b);
                    for (int i = 0; i < 3; i++) p.L(33, 57 + i * 4, 44, 59 + i * 3, 0.8f, white); break;
                case "bottle":
                    p.R(49, 16, 22, 12, 2, silver, white, 1); p.R(52, 27, 16, 11, 2, a);
                    p.P(a, 1.3f, white, 50, 34, 70, 34, 80, 48, 80, 94, 74, 100, 46, 100, 40, 94, 40, 48);
                    p.R(44, 63, 32, 28, 3, b); p.R(44, 51, 32, 18, 2, white); p.L(48, 56, 71, 56, 1.2f, a);
                    p.E(53, 78, 3, 3, white); p.E(66, 85, 2, 2, silver); p.E(66, 72, 3.5f, 3.5f, a);
                    p.L(45, 41, 45, 91, 2, white); break;
                case "robot":
                    p.L(60, 17, 60, 27, 2, silver); p.E(60, 15, 4, 4, gold);
                    p.R(35, 27, 50, 29, 6, a, silver, 1); p.R(43, 35, 13, 9, 2, dark); p.R(65, 35, 13, 9, 2, dark);
                    p.L(49, 50, 72, 50, 1.3f, white); p.R(32, 60, 56, 33, 5, b, silver, 1);
                    p.R(22, 61, 8, 26, 3, a); p.R(90, 61, 8, 26, 3, a);
                    p.R(39, 93, 15, 10, 2, silver); p.R(66, 93, 15, 10, 2, silver);
                    p.R(42, 67, 36, 16, 2, dark); Gear(p, 60, 75, 6, gold); p.L(88, 72, 100, 68, 2, gold); break;
                case "orb":
                    p.E(60, 59, 37, 37, a, silver, 1.5f);
                    p.Curve(30, 64, 56, 16, 66, 102, 92, 49, 10, b);
                    p.Curve(30, 49, 54, 88, 75, 20, 91, 67, 4, white);
                    p.E(46, 38, 12, 5, white); p.E(78, 78, 4, 7, silver); break;
                case "vinyl":
                    p.R(17, 23, 57, 77, 2, b, a, 1); p.P(a, 0, a, 19, 25, 71, 25, 19, 95);
                    p.E(66, 62, 38, 38, dark, silver, 1);
                    for (int r = 18; r < 37; r += 4) p.E(66, 62, r, r, Color.clear, H("#455A66"), 0.5f);
                    p.E(66, 62, 14, 14, a); p.E(66, 62, 3, 3, dark); p.L(74, 32, 91, 49, 1, silver); break;
                case "camera":
                    p.R(21, 35, 78, 57, 6, silver, white, 1); p.R(29, 26, 23, 10, 2, dark);
                    p.R(23, 63, 74, 22, 2, dark); p.E(60, 60, 23, 23, b, silver, 2);
                    p.E(60, 60, 16, 16, dark, white, 1); p.E(60, 60, 10, 10, a); p.E(55, 54, 4, 4, white);
                    p.R(79, 43, 13, 8, 1, gold); p.R(26, 43, 10, 6, 1, dark); p.R(38, 88, 43, 12, 1, white); break;
                case "musicbox":
                    p.P(b, 1, silver, 24, 73, 60, 83, 97, 72, 97, 94, 60, 105, 24, 94);
                    p.P(a, 1, white, 24, 73, 60, 63, 97, 72, 60, 83);
                    p.E(60, 54, 31, 29, new Color(a.r, a.g, a.b, 0.25f), white, 1);
                    for (int i = 0; i < 6; i++) { float t = i * Mathf.PI / 3; p.L(60, 48, 60 + Mathf.Cos(t) * 18, 48 + Mathf.Sin(t) * 18, 1.2f, silver); }
                    p.L(60, 28, 60, 68, 2, silver); p.E(60, 83, 6, 3, gold); p.L(97, 88, 105, 88, 2, gold); break;
                case "vase":
                    p.E(61, 78, 27, 21, white, a, 1); p.E(62, 55, 20, 20, white, a, 1);
                    p.P(white, 1, a, 44, 50, 35, 20, 56, 35, 74, 34, 88, 22, 83, 57);
                    p.E(79, 71, 10, 8, white, a, 1); p.L(45, 60, 54, 60, 2, b); p.L(66, 60, 74, 60, 2, b);
                    p.Curve(37, 81, 46, 69, 74, 93, 85, 77, 2, a); p.Curve(39, 89, 57, 74, 70, 103, 84, 85, 1, b);
                    for (int i = 0; i < 5; i++) p.E(46 + i * 7, 82, 2, 3, a); break;
                case "gem":
                    Gem(p, a, white, 60, 60, 36, 40, 6); p.P(silver, 0, silver, 28, 44, 42, 31, 57, 44, 43, 59);
                    p.L(24, 44, 96, 44, 1, white); break;
                case "badge":
                    p.P(a, 1, silver, 25, 32, 47, 32, 50, 78, 36, 96, 23, 78); p.L(29, 34, 31, 78, 3, white);
                    p.E(71, 60, 29, 31, silver, white, 1); p.E(71, 60, 23, 25, b, gold, 1);
                    p.E(71, 53, 10, 12, white); p.E(71, 52, 7, 6, dark); p.R(60, 67, 22, 11, 4, a);
                    p.L(71, 30, 71, 37, 1, white); p.L(88, 78, 95, 85, 2, gold); break;
                case "headset":
                    p.Curve(27, 71, 18, 9, 102, 9, 93, 71, 9, silver); p.Curve(31, 63, 31, 20, 90, 20, 89, 63, 3, dark);
                    p.R(19, 56, 19, 37, 8, a, white, 1); p.R(82, 56, 19, 37, 8, a, white, 1);
                    p.R(30, 61, 8, 26, 3, dark); p.R(82, 61, 8, 26, 3, dark); p.L(89, 92, 75, 101, 2, silver); p.E(72, 101, 6, 3, b); break;
                case "watch":
                    p.E(60, 21, 7, 8, Color.clear, gold, 2); p.R(54, 24, 12, 9, 2, gold);
                    p.E(60, 66, 34, 35, a, gold, 3); p.E(60, 66, 27, 28, dark, silver, 0.6f);
                    Dial(p, 60, 66, 23, silver); p.E(60, 52, 8, 7, b); p.E(63, 50, 7, 6, dark);
                    p.L(60, 66, 60, 45, 1.8f, white); p.L(60, 66, 77, 72, 1.5f, gold); p.E(60, 66, 2, 2, gold); break;
                case "mecha":
                    p.P(b, 1, silver, 29, 50, 17, 33, 39, 37, 60, 23, 81, 37, 103, 33, 91, 50, 83, 82, 60, 103, 37, 82);
                    p.P(a, 1, white, 60, 26, 79, 42, 75, 71, 60, 91, 45, 71, 41, 42);
                    p.P(gold, 0, gold, 28, 21, 49, 42, 43, 48); p.P(gold, 0, gold, 92, 21, 71, 42, 77, 48);
                    p.L(43, 53, 55, 57, 3, white); p.L(65, 57, 77, 53, 3, white);
                    p.P(dark, 0, dark, 60, 56, 68, 77, 60, 86, 52, 77); p.L(60, 60, 60, 78, 1, silver); break;
                case "perfume":
                    p.R(45, 16, 30, 12, 3, silver, white, 1); p.R(51, 28, 18, 9, 2, gold);
                    p.P(a, 1.5f, white, 39, 38, 81, 38, 94, 65, 77, 100, 43, 100, 26, 65);
                    p.P(b, 1, silver, 39, 39, 47, 66, 43, 99, 26, 65); p.P(silver, 0, silver, 81, 39, 73, 66, 77, 99, 94, 65);
                    p.R(45, 57, 30, 22, 1, white, gold, 1); p.L(51, 63, 69, 63, 1, b); p.L(54, 71, 66, 71, 0.7f, b); break;
                case "synth":
                    p.P(b, 1, silver, 18, 37, 102, 37, 105, 86, 15, 86); p.R(23, 44, 31, 14, 2, dark, a, 1);
                    p.L(27, 51, 33, 47, 1, a); p.L(33, 47, 40, 55, 1, a); p.L(40, 55, 48, 48, 1, a);
                    for (int i = 0; i < 4; i++) p.E(63 + i * 10, 50, 3, 3, i == 0 ? gold : silver);
                    p.R(22, 64, 76, 17, 1, white);
                    for (int i = 1; i < 10; i++) { p.L(22 + i * 7.6f, 64, 22 + i * 7.6f, 81, 0.6f, dark); if (i % 3 != 0) p.R(19 + i * 7.6f, 64, 4, 10, 0, dark); } break;
                case "cube":
                    p.P(a, 1, white, 60, 19, 96, 39, 60, 59, 24, 39);
                    p.P(b, 1, silver, 24, 39, 60, 59, 60, 101, 24, 80);
                    p.P(dark, 1, a, 60, 59, 96, 39, 96, 80, 60, 101);
                    for (int i = 1; i < 3; i++) { p.L(24 + i * 12, 39 + i * 6.7f, 24 + i * 12, 80 + i * 7, 0.8f, gold); p.L(60 + i * 12, 59 - i * 6.7f, 60 + i * 12, 101 - i * 7, 0.8f, silver); }
                    p.E(60, 59, 5, 5, gold, white, 1); break;
                case "butterfly":
                    p.R(17, 18, 86, 88, 2, gold); p.R(21, 22, 78, 80, 0, dark); p.L(26, 95, 94, 95, 0.5f, silver);
                    foreach (int sign in new[] { -1, 1 })
                    {
                        p.P(a, 1, silver, 60, 57, 60 + sign * 25, 29, 60 + sign * 37, 38, 60 + sign * 28, 65, 60, 65);
                        p.P(b, 1, a, 60, 63, 60 + sign * 29, 68, 60 + sign * 20, 89, 60 + sign * 7, 80);
                        p.E(60 + sign * 24, 48, 6, 9, dark, gold, 1); p.L(60, 60, 60 + sign * 30, 41, 0.7f, white);
                        p.L(60, 48, 60 + sign * 6, 36, 1, gold);
                    }
                    p.L(60, 45, 60, 81, 3, gold); break;
                case "ring":
                    p.E(60, 71, 34, 25, a, silver, 1); p.E(60, 68, 23, 15, dark, b, 2);
                    p.E(60, 78, 28, 16, Color.clear, silver, 0.8f); p.P(b, 1, white, 45, 48, 48, 32, 72, 32, 76, 49);
                    p.E(60, 40, 11, 9, a, gold, 2); p.L(55, 35, 65, 45, 1, white); break;
                case "globe":
                    p.E(60, 49, 29, 29, a, silver, 1); p.E(60, 49, 14, 29, Color.clear, white, 0.8f);
                    p.E(60, 49, 29, 12, Color.clear, white, 0.8f); p.L(31, 49, 89, 49, 0.8f, silver);
                    p.P(b, 0, b, 41, 31, 55, 28, 61, 37, 52, 47, 46, 62, 40, 48);
                    p.P(b, 0, b, 67, 48, 83, 46, 81, 63, 70, 70, 64, 58);
                    p.Curve(31, 27, 4, 69, 71, 107, 91, 65, 3, gold); p.L(60, 83, 60, 97, 3, gold); p.E(60, 99, 25, 4, silver); break;
                case "mask":
                    p.P(dark, 1.5f, a, 29, 31, 43, 40, 60, 31, 77, 40, 91, 31, 83, 80, 60, 102, 37, 80);
                    p.P(b, 1, silver, 33, 33, 22, 18, 42, 32); p.P(b, 1, silver, 87, 33, 98, 18, 78, 32);
                    p.P(gold, 0, gold, 38, 53, 54, 57, 43, 64); p.P(gold, 0, gold, 82, 53, 66, 57, 77, 64);
                    p.P(a, 1, silver, 60, 52, 68, 78, 60, 84, 52, 78); p.L(44, 83, 56, 90, 2, gold); p.L(64, 90, 76, 83, 2, gold); break;
                case "gem2":
                    p.E(60, 62, 34, 29, b, silver, 1.5f); p.E(60, 60, 29, 25, a);
                    for (int i = 0; i < 6; i++) { float t = i * Mathf.PI / 3; p.L(60, 60, 60 + Mathf.Cos(t) * 29, 60 + Mathf.Sin(t) * 25, 1.1f, white); }
                    p.E(53, 49, 7, 4, white); p.E(60, 62, 38, 33, Color.clear, gold, 0.7f); break;
                case "sneaker":
                    p.P(a, 1.5f, white, 20, 72, 29, 43, 42, 37, 55, 51, 70, 54, 96, 68, 100, 81, 23, 84);
                    p.R(20, 80, 80, 10, 3, white, silver, 0.8f); p.P(b, 1, white, 25, 63, 39, 45, 47, 55, 38, 71);
                    p.P(gold, 0, gold, 44, 68, 80, 59, 59, 76); for (int i = 0; i < 4; i++) p.L(44 + i * 7, 53 + i * 2, 50 + i * 7, 60 + i * 2, 1.5f, white);
                    p.L(77, 86, 96, 86, 1, dark); break;
                case "scale":
                    p.L(60, 23, 60, 96, 4, silver); p.E(60, 23, 5, 5, gold); p.L(23, 37, 97, 37, 3, gold);
                    foreach (int x in new[] { 30, 90 }) { p.L(x, 37, x - 13, 68, 1, silver); p.L(x, 37, x + 13, 68, 1, silver); p.P(a, 1, white, x - 15, 68, x + 15, 68, x + 9, 78, x - 9, 78); }
                    p.R(38, 96, 44, 7, 2, gold); p.E(60, 49, 5, 5, a, white, 1); break;
                case "bear":
                    Bear(p, a, b, gold, dark); p.R(44, 65, 32, 6, 2, dark); p.E(60, 69, 4, 4, gold);
                    p.P(gold, 1, white, 40, 25, 40, 14, 50, 20, 60, 10, 70, 20, 80, 14, 80, 25); break;
                case "tourbillon":
                    p.R(48, 12, 24, 25, 4, b, gold, 1); p.R(48, 84, 24, 24, 4, b, gold, 1);
                    for (int y = 16; y < 108; y += 6) if (y < 34 || y > 86) p.L(49, y, 71, y, 1, gold);
                    p.E(60, 61, 32, 32, gold, white, 1); p.E(60, 61, 26, 26, dark, silver, 1);
                    Gear(p, 51, 52, 9, a); Gear(p, 72, 57, 8, silver); Gear(p, 59, 74, 10, gold);
                    Dial(p, 60, 61, 24, gold); p.L(60, 61, 55, 42, 2, white); p.L(60, 61, 77, 61, 1.5f, white); p.R(92, 56, 5, 10, 1, gold); break;
                case "scarab":
                    p.P(b, 1, gold, 60, 60, 20, 38, 25, 79, 51, 89); p.P(a, 1, gold, 60, 60, 100, 38, 95, 79, 69, 89);
                    for (int i = 0; i < 6; i++) { p.L(58, 61, 23 + i * 5, 42 + i * 8, 1, gold); p.L(62, 61, 97 - i * 5, 42 + i * 8, 1, gold); }
                    p.E(60, 63, 15, 27, gold, white, 1); p.L(60, 45, 60, 89, 1, dark); p.E(60, 30, 10, 10, b, gold, 2); p.E(60, 15, 6, 6, gold); break;
                case "egg":
                    p.E(60, 94, 24, 8, gold); p.E(60, 60, 28, 39, a, gold, 2);
                    p.P(b, 1, gold, 36, 49, 60, 27, 84, 49, 60, 90); p.E(60, 61, 26, 8, Color.clear, gold, 2);
                    p.L(60, 25, 60, 94, 1, gold); p.E(60, 60, 8, 9, silver, gold, 1);
                    for (int i = 0; i < 6; i++) p.E(44 + (i % 3) * 16, 46 + (i / 3) * 30, 2, 2, white); break;
                case "console":
                    p.R(19, 34, 82, 39, 5, gold, white, 1); p.R(24, 39, 35, 12, 1, dark); p.R(65, 39, 28, 7, 1, b);
                    p.R(28, 67, 64, 5, 1, dark); for (int i = 0; i < 5; i++) p.L(68 + i * 5, 51, 68 + i * 5, 63, 1, b);
                    p.Curve(42, 72, 39, 96, 79, 60, 79, 84, 2, dark); p.R(31, 80, 60, 22, 8, a, white, 1);
                    p.L(41, 91, 55, 91, 4, dark); p.L(48, 84, 48, 98, 4, dark); p.E(75, 88, 3, 3, b); p.E(82, 94, 3, 3, b); break;
                case "sunmask":
                    for (int i = 0; i < 16; i++) { float t = i * Mathf.PI / 8; p.L(60 + Mathf.Cos(t) * 30, 59 + Mathf.Sin(t) * 34, 60 + Mathf.Cos(t) * 46, 59 + Mathf.Sin(t) * 47, 5, gold); }
                    p.P(a, 2, gold, 33, 31, 60, 26, 87, 31, 85, 78, 60, 100, 35, 78);
                    p.P(dark, 0, dark, 41, 50, 54, 54, 45, 61); p.P(dark, 0, dark, 79, 50, 66, 54, 75, 61);
                    p.P(b, 1, gold, 60, 50, 65, 76, 55, 76); p.L(48, 84, 72, 84, 3, gold); break;
                case "meteor":
                    p.P(dark, 1, silver, 35, 26, 72, 18, 96, 42, 89, 85, 61, 101, 29, 87, 21, 58);
                    p.P(b, 1, gold, 35, 26, 75, 30, 89, 60, 61, 96, 29, 77);
                    for (int i = 0; i < 7; i++) { p.L(31, 35 + i * 7, 81, 45 + i * 6, 0.8f, silver); p.L(34 + i * 7, 31, 43 + i * 6, 87, 0.7f, gold); }
                    p.E(49, 47, 7, 6, dark, silver, 0.5f); p.E(72, 74, 9, 7, dark, b, 1); break;
                case "pegasus":
                    p.P(a, 1, white, 20, 64, 39, 54, 56, 57, 64, 34, 78, 29, 89, 39, 79, 46, 76, 69, 65, 78, 42, 76, 30, 86, 27, 80);
                    p.P(gold, 1, white, 46, 57, 32, 19, 66, 32, 67, 48);
                    for (int i = 0; i < 4; i++) p.L(42 + i * 5, 48, 37 + i * 8, 26 + i * 4, 1, b);
                    p.L(43, 75, 38, 98, 4, gold); p.L(65, 75, 76, 97, 4, gold); p.R(27, 98, 58, 5, 1, b);
                    p.Curve(24, 65, 4, 41, 13, 89, 22, 88, 3, gold); p.E(79, 36, 2, 2, dark); break;
                case "scepter":
                    p.L(28, 101, 79, 42, 6, b); p.L(28, 99, 78, 41, 2, gold); p.E(29, 99, 6, 5, gold);
                    p.P(gold, 1, white, 66, 44, 61, 25, 76, 33, 81, 15, 89, 30, 103, 24, 96, 47);
                    Gem(p, a, white, 82, 42, 13, 15, 5); p.L(40, 81, 49, 88, 3, gold); break;
                case "diamond":
                    p.P(a, 1, white, 29, 34, 91, 34, 105, 54, 60, 99, 15, 54);
                    p.P(white, 0, white, 29, 34, 46, 54, 15, 54); p.P(b, 0, b, 91, 34, 74, 54, 105, 54, 60, 99);
                    p.P(silver, 0, silver, 46, 54, 60, 35, 74, 54, 60, 99); p.L(15, 54, 105, 54, 1, white); p.L(46, 54, 60, 99, 1, white); break;
                case "seal":
                    p.R(25, 69, 70, 30, 3, H("#DFE1C5"), gold, 1); p.R(28, 92, 64, 6, 1, b);
                    p.Curve(39, 65, 23, 27, 92, 27, 75, 65, 12, gold); p.Curve(43, 55, 39, 40, 73, 38, 71, 54, 3, b);
                    p.P(a, 1, white, 67, 39, 76, 24, 87, 29, 88, 39, 78, 45); p.L(78, 27, 73, 18, 2, gold);
                    p.R(39, 75, 42, 10, 0, gold); for (int i = 0; i < 4; i++) p.L(43 + i * 10, 77, 43 + i * 10, 83, 1, dark); break;
                case "car":
                    p.P(a, 1, white, 14, 70, 32, 50, 55, 41, 78, 47, 93, 61, 106, 67, 103, 83, 17, 83);
                    p.P(dark, 1, silver, 34, 54, 54, 46, 73, 51, 82, 62, 30, 62);
                    p.L(58, 47, 57, 63, 1, gold); p.L(19, 71, 99, 71, 1, b);
                    foreach (int x in new[] { 35, 85 }) { p.E(x, 81, 12, 12, dark, silver, 1); Gear(p, x, 81, 7, gold); }
                    p.R(94, 65, 9, 4, 1, white); p.R(17, 67, 7, 4, 1, b); break;
                case "ruby":
                    p.E(60, 62, 41, 34, Color.clear, gold, 1); Gem(p, a, gold, 60, 61, 32, 37, 8);
                    p.P(white, 0, white, 41, 39, 54, 31, 49, 53); p.P(b, 1, a, 49, 53, 80, 43, 60, 98);
                    p.L(29, 61, 90, 61, 1, silver); p.E(60, 18, 3, 3, gold); break;
                case "dragon":
                    p.Curve(35, 86, 104, 112, 103, 34, 63, 38, 15, b); p.Curve(35, 85, 99, 107, 96, 38, 64, 38, 8, a);
                    p.P(a, 1, gold, 62, 44, 49, 34, 40, 39, 24, 31, 35, 21, 60, 21, 73, 30);
                    p.L(48, 23, 43, 11, 3, gold); p.L(61, 24, 69, 12, 3, gold); p.E(42, 29, 2, 2, white);
                    p.L(79, 60, 63, 65, 4, gold); p.L(81, 79, 94, 88, 4, gold); p.E(29, 83, 10, 10, gold);
                    for (int i = 0; i < 7; i++) p.L(79 + Mathf.Sin(i * 0.6f) * 12, 39 + i * 8, 84 + Mathf.Sin(i * 0.6f) * 12, 36 + i * 8, 2, gold); break;
                case "crown":
                    p.E(60, 87, 42, 9, b, gold, 2); p.P(gold, 1, white, 22, 80, 19, 39, 40, 58, 60, 24, 80, 58, 101, 39, 98, 80);
                    p.P(b, 1, white, 30, 78, 31, 56, 43, 69, 60, 41, 77, 69, 89, 56, 90, 78);
                    p.R(22, 80, 76, 12, 3, gold); Gem(p, a, white, 60, 84, 7, 8, 4);
                    foreach (int x in new[] { 28, 43, 77, 92 }) p.E(x, 85, 3, 3, a, white, 0.6f); p.E(60, 22, 5, 6, a, gold, 1); break;
                case "phoenix":
                    p.R(40, 99, 40, 5, 2, gold); p.L(60, 75, 60, 99, 3, gold);
                    p.P(a, 1, gold, 60, 83, 20, 66, 17, 30, 35, 44, 39, 20, 59, 60, 81, 18, 84, 42, 104, 27, 99, 67);
                    p.P(b, 1, white, 59, 83, 35, 72, 26, 44, 46, 57, 59, 68, 76, 54, 94, 42, 87, 73);
                    p.Curve(60, 85, 46, 61, 72, 40, 74, 34, 5, gold); p.P(gold, 0, gold, 68, 39, 78, 34, 72, 31);
                    p.Curve(58, 79, 28, 109, 84, 117, 78, 86, 3, a); break;
                case "key":
                    p.R(27, 26, 46, 58, 13, dark, gold, 2); p.R(33, 31, 34, 29, 9, a, white, 1);
                    p.P(gold, 1, white, 44, 84, 55, 84, 55, 108, 45, 108, 45, 100, 39, 100, 39, 94, 44, 94);
                    p.E(50, 45, 8, 8, dark); p.P(a, 1, gold, 50, 37, 57, 45, 50, 53, 43, 45);
                    p.L(37, 68, 63, 68, 1, silver); p.E(50, 75, 3, 2, silver); break;
                case "orrery":
                    p.E(60, 101, 28, 4, gold); p.L(60, 63, 60, 100, 3, gold);
                    p.E(60, 57, 40, 17, Color.clear, gold, 2); p.E(60, 57, 22, 38, Color.clear, silver, 1.3f);
                    p.E(60, 57, 34, 29, Color.clear, b, 1); p.E(60, 57, 12, 12, a, white, 1);
                    p.E(25, 49, 7, 7, gold); p.E(80, 31, 5, 5, a, silver, 1); p.E(94, 69, 4, 4, silver); p.L(30, 29, 89, 85, 1, gold); break;
                case "god_doll":
                    p.E(60, 34, 33, 27, Color.clear, gold, 1); Bear(p, white, a, gold, dark);
                    p.P(a, 1, gold, 32, 52, 21, 40, 17, 66, 34, 77); p.P(a, 1, gold, 88, 52, 99, 40, 103, 66, 86, 77);
                    p.E(60, 78, 9, 9, a, gold, 1); p.P(gold, 0, gold, 60, 69, 64, 78, 60, 87, 56, 78);
                    p.L(45, 14, 75, 14, 2, gold); p.L(50, 10, 70, 10, 1, gold); break;
                case "starcore":
                    p.R(41, 16, 38, 11, 3, gold, white, 1); p.R(45, 27, 30, 7, 2, silver);
                    p.R(31, 34, 58, 62, 9, dark, silver, 2); p.R(37, 39, 46, 51, 5, b, a, 1);
                    p.E(60, 64, 18, 18, a, gold, 1); p.E(60, 64, 9, 9, white); p.E(60, 64, 22, 8, Color.clear, gold, 1);
                    p.L(39, 41, 39, 85, 2, white); p.R(28, 92, 64, 11, 3, gold); p.R(46, 95, 28, 4, 1, dark); break;
                case "sword":
                    p.P(silver, 1, white, 92, 14, 96, 31, 48, 82, 37, 70, 82, 21);
                    p.P(b, 0, b, 92, 14, 96, 31, 48, 82, 44, 76); p.L(87, 25, 47, 71, 1, a);
                    p.L(29, 61, 57, 87, 6, gold); p.L(41, 76, 23, 97, 7, b); p.L(41, 76, 23, 97, 2, gold);
                    p.E(21, 100, 5, 5, a, gold, 1); p.P(a, 1, white, 43, 67, 48, 73, 43, 79, 38, 73); break;
                case "blackcard":
                    p.R(15, 30, 90, 60, 5, dark, gold, 1.5f); p.R(20, 35, 80, 50, 2, H("#17242D"), H("#415158"), 0.5f);
                    p.R(26, 47, 18, 14, 2, gold); p.L(26, 54, 44, 54, 0.7f, dark); p.L(32, 47, 32, 61, 0.7f, dark); p.L(38, 47, 38, 61, 0.7f, dark);
                    Gem(p, a, gold, 82, 55, 12, 15, 4); for (int i = 0; i < 4; i++) p.L(26 + i * 16, 74, 37 + i * 16, 74, 1.5f, silver);
                    p.L(26, 81, 51, 81, 0.7f, gold); break;
                case "chalice":
                    p.Curve(37, 36, 0, 27, 20, 76, 46, 64, 4, gold); p.Curve(83, 36, 120, 27, 100, 76, 74, 64, 4, gold);
                    p.P(a, 2, gold, 33, 25, 87, 25, 79, 59, 68, 73, 52, 73, 41, 59);
                    p.E(60, 26, 27, 6, dark, gold, 2); p.L(60, 73, 60, 95, 6, gold); p.E(60, 99, 27, 6, gold);
                    p.P(b, 1, white, 60, 35, 70, 49, 60, 65, 50, 49); p.L(45, 32, 49, 57, 1.5f, white); break;
                case "escape_key":
                    p.E(44, 39, 23, 23, gold, white, 1); p.E(44, 39, 16, 16, dark, a, 2);
                    p.P(a, 1, white, 44, 25, 54, 39, 44, 53, 34, 39);
                    p.L(59, 55, 99, 99, 8, gold); p.L(62, 57, 99, 99, 2, white);
                    p.L(76, 74, 88, 64, 7, gold); p.L(88, 87, 101, 77, 7, gold);
                    p.E(44, 39, 28, 28, Color.clear, gold, 0.7f); p.E(44, 9, 3, 3, a); break;
                default:
                    // 未知新图稿明确显示为占位，不伪装成现有藏品。
                    p.R(30, 25, 60, 70, 4, dark, gold, 1); p.L(42, 40, 78, 80, 3, a); p.L(78, 40, 42, 80, 3, a); break;
            }
            sprite = p.Sprite("藏品_" + def.id);
            Cache[def.id] = sprite;
            return sprite;
        }

        public static Sprite GetRoundedPanelSprite()
        {
            if (_roundedPanelSprite != null) return _roundedPanelSprite;
            var p = new Painter(64, 64, true);
            p.R(0, 0, 120, 120, 10, Color.white);
            _roundedPanelSprite = p.Sprite("展厅圆角", new Vector4(7, 7, 7, 7));
            return _roundedPanelSprite;
        }

        public static Sprite GetCardBackSprite()
        {
            if (_cardBackSprite != null) return _cardBackSprite;
            var p = new Painter(384, 548);
            Color navy = H("#122A3B"), gold = H("#D1B380"), dim = H("#39505B");
            float h = p.Height;
            p.R(0, 0, 120, h, 5, navy, gold, 0.8f);
            p.R(4, 4, 112, h - 8, 3, Color.clear, gold, 0.5f);
            p.R(7, 7, 106, h - 14, 1, Color.clear, dim, 0.6f);
            for (int i = 12; i < 165; i += 5)
            {
                p.Curve(9, i, 39, i - 13, 81, i + 13, 111, i, 0.25f, dim);
                p.Curve(9, i, 39, i + 13, 81, i - 13, 111, i, 0.25f, dim);
            }
            foreach (float x in new[] { 13f, 107f }) foreach (float y in new[] { 14f, h - 14 })
            {
                p.E(x, y, 3, 3, Color.clear, gold, 0.6f);
                p.L(x - 5, y, x + 5, y, 0.5f, gold); p.L(x, y - 5, x, y + 5, 0.5f, gold);
            }
            float cy = h / 2;
            p.E(60, cy, 28, 34, navy, gold, 0.7f); p.E(60, cy, 24, 30, Color.clear, dim, 0.7f);
            p.P(gold, 0.7f, H("#F8EBCF"), 60, cy - 21, 73, cy, 60, cy + 21, 47, cy);
            p.P(navy, 0, navy, 60, cy - 13, 68, cy, 60, cy + 13, 52, cy);
            p.L(27, cy - 45, 93, cy - 45, 0.6f, gold); p.L(27, cy + 45, 93, cy + 45, 0.6f, gold);
            for (int i = 0; i < 5; i++) p.E(44 + i * 8, cy + 53, 1, 1, gold);
            _cardBackSprite = p.Sprite("收藏封签卡背");
            return _cardBackSprite;
        }

        public static Sprite GetPlushBurstSprite()
        {
            if (_plushBurstSprite != null) return _plushBurstSprite;
            var p = new Painter(384, 384);
            Bear(p, H("#E8DFCC"), H("#7E9EAB"), H("#CDAE7A"), H("#183144"));
            _plushBurstSprite = p.Sprite("收藏馆守护熊");
            return _plushBurstSprite;
        }

        private static Color H(string value) => CollectibleDatabase.Hex(value);
        private static void Screws(Painter p, float x0, float y0, float x1, float y1, Color c)
        {
            foreach (float x in new[] { x0, x1 }) foreach (float y in new[] { y0, y1 }) { p.E(x, y, 1.6f, 1.6f, c); p.L(x - 1, y, x + 1, y, 0.5f, Color.white); }
        }
        private static void Gear(Painter p, float x, float y, float r, Color c)
        {
            p.E(x, y, r, r, Color.clear, c, 2);
            for (int i = 0; i < 10; i++) { float t = i * Mathf.PI / 5; p.L(x + Mathf.Cos(t) * (r - 2), y + Mathf.Sin(t) * (r - 2), x + Mathf.Cos(t) * (r + 2), y + Mathf.Sin(t) * (r + 2), 2, c); }
            p.E(x, y, 2, 2, c);
        }
        private static void Dial(Painter p, float x, float y, float r, Color c)
        {
            for (int i = 0; i < 12; i++) { float t = i * Mathf.PI / 6; p.L(x + Mathf.Cos(t) * (r - 3), y + Mathf.Sin(t) * (r - 3), x + Mathf.Cos(t) * r, y + Mathf.Sin(t) * r, i % 3 == 0 ? 1.5f : 0.8f, c); }
        }
        private static void Gem(Painter p, Color a, Color rim, float x, float y, float rx, float ry, int sides)
        {
            float[] points = new float[sides * 2];
            for (int i = 0; i < sides; i++) { float t = -Mathf.PI / 2 + i * Mathf.PI * 2 / sides; points[i * 2] = x + Mathf.Cos(t) * rx; points[i * 2 + 1] = y + Mathf.Sin(t) * ry; }
            p.P(a, 1.2f, rim, points);
            for (int i = 0; i < sides; i++) p.L(x, y, points[i * 2], points[i * 2 + 1], 0.7f, rim);
            p.E(x - rx * 0.22f, y - ry * 0.2f, rx * 0.3f, ry * 0.24f, Color.Lerp(a, Color.white, 0.65f));
        }
        private static void Bear(Painter p, Color a, Color b, Color gold, Color dark)
        {
            p.E(38, 29, 12, 12, a, gold, 1); p.E(82, 29, 12, 12, a, gold, 1);
            p.E(60, 77, 23, 26, a, gold, 1); p.E(34, 77, 10, 17, a, gold, 1); p.E(86, 77, 10, 17, a, gold, 1);
            p.E(43, 98, 12, 8, b, gold, 1); p.E(77, 98, 12, 8, b, gold, 1); p.E(60, 44, 25, 24, a, gold, 1);
            p.E(60, 53, 13, 9, Color.Lerp(a, Color.white, 0.5f)); p.E(50, 42, 3, 4, dark); p.E(70, 42, 3, 4, dark);
            p.E(60, 50, 4, 2.5f, dark); p.L(60, 51, 60, 57, 1, dark); p.L(60, 72, 60, 92, 0.5f, gold);
            for (int i = 0; i < 6; i++) p.L(58, 73 + i * 3, 62, 74 + i * 3, 0.5f, gold);
        }

        /// <summary>小型CPU矢量栅格器。距离场边缘抗锯齿；金属渐变与固定细纹不使用随机数。</summary>
        private sealed class Painter
        {
            private readonly int _w, _h;
            private readonly float _scale;
            private readonly bool _flat;
            private readonly Color[] _pixels;
            public float Height => _h / _scale;
            public Painter(int w, int h, bool flat = false) { _w = w; _h = h; _flat = flat; _scale = w / 120f; _pixels = new Color[w * h]; }
            private void Put(int x, int y, Color c, float coverage)
            {
                if (x < 0 || x >= _w || y < 0 || y >= _h || c.a <= 0) return;
                int index = (_h - 1 - y) * _w + x;
                Color dst = _pixels[index];
                float alpha = c.a * Mathf.Clamp01(coverage), output = alpha + dst.a * (1 - alpha);
                if (output < 0.0001f) return;
                _pixels[index] = new Color((c.r * alpha + dst.r * dst.a * (1 - alpha)) / output,
                    (c.g * alpha + dst.g * dst.a * (1 - alpha)) / output, (c.b * alpha + dst.b * dst.a * (1 - alpha)) / output, output);
            }
            private Color Shade(Color c, float x, float y)
            {
                if (_flat) return c;
                float light = Mathf.Clamp01(0.76f - y / Height * 0.52f + x / 120f * 0.1f);
                Color result = Color.Lerp(c * 0.64f, Color.Lerp(c, Color.white, 0.42f), light);
                float grain = ((int)(x * _scale + y * _scale * 13) % 7) * 0.0014f;
                result.r += grain; result.g += grain; result.b += grain; result.a = c.a;
                return result;
            }
            public void E(float cx, float cy, float rx, float ry, Color fill, Color stroke = default(Color), float sw = 0)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((cx - rx - sw - 1) * _scale)), x1 = Mathf.Min(_w - 1, Mathf.CeilToInt((cx + rx + sw + 1) * _scale));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((cy - ry - sw - 1) * _scale)), y1 = Mathf.Min(_h - 1, Mathf.CeilToInt((cy + ry + sw + 1) * _scale));
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float ux = (x + 0.5f) / _scale, uy = (y + 0.5f) / _scale;
                    float dx = (ux - cx) / rx, dy = (uy - cy) / ry;
                    float d = (Mathf.Sqrt(dx * dx + dy * dy) - 1) * Mathf.Min(rx, ry);
                    if (sw > 0) Put(x, y, stroke, (sw - Mathf.Abs(d)) * _scale + 0.5f);
                    Put(x, y, Shade(fill, ux, uy), -d * _scale + 0.5f);
                }
            }
            public void R(float x, float y, float w, float h, float r, Color fill, Color stroke = default(Color), float sw = 0)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((x - sw - 1) * _scale)), x1 = Mathf.Min(_w - 1, Mathf.CeilToInt((x + w + sw + 1) * _scale));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((y - sw - 1) * _scale)), y1 = Mathf.Min(_h - 1, Mathf.CeilToInt((y + h + sw + 1) * _scale));
                for (int py = y0; py <= y1; py++) for (int px = x0; px <= x1; px++)
                {
                    float ux = (px + 0.5f) / _scale, uy = (py + 0.5f) / _scale;
                    float qx = Mathf.Abs(ux - x - w / 2) - w / 2 + r, qy = Mathf.Abs(uy - y - h / 2) - h / 2 + r;
                    float d = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
                    if (sw > 0) Put(px, py, stroke, (sw - Mathf.Abs(d)) * _scale + 0.5f);
                    Put(px, py, Shade(fill, ux, uy), -d * _scale + 0.5f);
                }
            }
            public void L(float x0, float y0, float x1, float y1, float width, Color c)
            {
                float dx = x1 - x0, dy = y1 - y0, len2 = dx * dx + dy * dy;
                float pad = width / 2 + 1;
                int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(x0, x1) - pad) * _scale)), maxX = Mathf.Min(_w - 1, Mathf.CeilToInt((Mathf.Max(x0, x1) + pad) * _scale));
                int minY = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(y0, y1) - pad) * _scale)), maxY = Mathf.Min(_h - 1, Mathf.CeilToInt((Mathf.Max(y0, y1) + pad) * _scale));
                for (int y = minY; y <= maxY; y++) for (int x = minX; x <= maxX; x++)
                {
                    float ux = (x + 0.5f) / _scale, uy = (y + 0.5f) / _scale;
                    float t = len2 < 0.001f ? 0 : Mathf.Clamp01(((ux - x0) * dx + (uy - y0) * dy) / len2);
                    float ex = ux - x0 - t * dx, ey = uy - y0 - t * dy;
                    Put(x, y, c, (width / 2 - Mathf.Sqrt(ex * ex + ey * ey)) * _scale + 0.5f);
                }
            }
            public void P(Color fill, float sw, Color stroke, params float[] points)
            {
                int count = points.Length / 2;
                float minX = 120, maxX = 0, minY = Height, maxY = 0;
                for (int i = 0; i < count; i++) { minX = Mathf.Min(minX, points[i * 2]); maxX = Mathf.Max(maxX, points[i * 2]); minY = Mathf.Min(minY, points[i * 2 + 1]); maxY = Mathf.Max(maxY, points[i * 2 + 1]); }
                for (int y = Mathf.Max(0, Mathf.FloorToInt(minY * _scale)); y <= Mathf.Min(_h - 1, Mathf.CeilToInt(maxY * _scale)); y++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(minX * _scale)); x <= Mathf.Min(_w - 1, Mathf.CeilToInt(maxX * _scale)); x++)
                    {
                        float ux = (x + 0.5f) / _scale, uy = (y + 0.5f) / _scale;
                        bool inside = false;
                        for (int i = 0, j = count - 1; i < count; j = i++)
                        {
                            float xi = points[i * 2], yi = points[i * 2 + 1], xj = points[j * 2], yj = points[j * 2 + 1];
                            if ((yi > uy) != (yj > uy) && ux < (xj - xi) * (uy - yi) / (yj - yi) + xi) inside = !inside;
                        }
                        if (inside) Put(x, y, Shade(fill, ux, uy), 1);
                    }
                if (sw > 0) for (int i = 0; i < count; i++) { int j = (i + 1) % count; L(points[i * 2], points[i * 2 + 1], points[j * 2], points[j * 2 + 1], sw, stroke); }
            }
            public void Curve(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, float width, Color c)
            {
                float px = x0, py = y0;
                for (int i = 1; i <= 28; i++)
                {
                    float t = i / 28f, u = 1 - t;
                    float x = u * u * u * x0 + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3;
                    float y = u * u * u * y0 + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3;
                    L(px, py, x, y, width, c); px = x; py = y;
                }
            }
            public Sprite Sprite(string name, Vector4 border = default(Vector4))
            {
                var texture = new Texture2D(_w, _h, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                texture.SetPixels(_pixels); texture.Apply(false, true);
                var sprite = UnityEngine.Sprite.Create(texture, new Rect(0, 0, _w, _h), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
                sprite.name = name; return sprite;
            }
        }
    }
}
