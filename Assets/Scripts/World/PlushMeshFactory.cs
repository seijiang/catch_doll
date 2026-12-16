using System.Collections.Generic;
using UnityEngine;

namespace CatchDoll.World
{
    /// <summary>
    /// 共用低面数、顶点着色的毛绒模型，每只娃娃一个渲染器，避免数万个独立部件。
    /// 八个主题靠几何轮廓区分（0/4 熊圆耳、1/6 兔长耳、2/7 猫尖耳、3 猪垂耳+圆鼻、5 企鹅无耳+橙喙），
    /// 色板为可爱简约·奶油草莓：低饱和奶油/草莓/薄荷/天蓝/奶黄/蜜桃/淡紫/可可；高形态 tier1/2 换柔和奶金/草莓粉主色并在同一网格内加奶油金黄小皇冠；
    /// 优质/稀有的粉金/星星光环由独立叠加网格（GetAuraMesh）提供，不改变娃娃本体网格与物理。
    /// 顶点色按 sRGB 十六进制写入，PlushFabric 着色器内用 SRGBToLinear 转线性，避免线性管线下发灰。
    /// </summary>
    public static class PlushMeshFactory
    {
        private static readonly Dictionary<int, Mesh> Cache = new Dictionary<int, Mesh>();
        private static readonly Dictionary<int, Mesh> AuraCache = new Dictionary<int, Mesh>();

        // 索引含义与 GiantDollRoom.Names 一致：0莓果小熊 1晴空长耳兔 2抹茶猫 3芋泥小猪 4蜂蜜小熊 5薄荷企鹅 6蜜桃长耳兔 7星夜猫。
        // 奶油草莓色板：草莓粉/天蓝/薄荷/淡紫/奶黄/奶油/蜜桃/可可，低饱和柔和。
        private static readonly string[] ThemeColors = { "#F59BA9", "#A6D3F0", "#9EDCC2", "#CBB5EA", "#FFDE9F", "#F6E8D2", "#FFC3A3", "#B99274" };
        private const string CreamHex = "#FFF7EC", EyeHex = "#4B3630", BlushHex = "#FF9FB2", GoldHex = "#FFD98F", CrimsonHex = "#F59DB0";
        private const string InnerEarHex = "#FFC9D2", OrangeHex = "#FFB25C", OrangeDarkHex = "#F29B45", LeafHex = "#8FD6A8", HoneyHex = "#FFD36E";
        private const string SnoutHex = "#FFC0CB", LightGoldHex = "#FFF1C6", SkyHex = "#9AD8F5";

        public static Mesh Get(int theme, int tier)
        {
            // 归一化主题/品质后再拼缓存键，既保持原先 theme*3+tier 的含义，也避免越界值串用别人的网格。
            theme = ((theme % 8) + 8) % 8;
            tier = Mathf.Clamp(tier, 0, 2);
            int key = theme * 3 + tier;
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            Color body = tier == 2 ? Hex(CrimsonHex) : tier == 1 ? Hex(GoldHex) : Hex(ThemeColors[theme]);
            var builder = new Builder(theme, tier, body);
            builder.BuildDoll();

            var vertices = builder.Vertices; var normals = builder.Normals; var colors = builder.Colors;
            // 只把渲染网格绕Y转180度：躺放90度后五官朝上，既有刚体与碰撞布局保持不变。
            for (int i = 0; i < vertices.Count; i++)
            {
                var v = vertices[i]; vertices[i] = new Vector3(-v.x, v.y, -v.z);
                var n = normals[i]; normals[i] = new Vector3(-n.x, n.y, -n.z);
            }
            var mesh = new Mesh { name = "毛绒共用网格_" + key };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors); mesh.SetTriangles(builder.Triangles, 0); mesh.RecalculateBounds();
            Cache[key] = mesh;
            return mesh;
        }

        private static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        /// <summary>
        /// 高形态叠加光环网格（供 PlushDoll 用 BoutiqueGlow 叠加材质渲染，不影响本体网格/碰撞/物理）。
        /// 可爱简约·奶油草莓：柔和的粉金细环 + 小星星，悬浮在面部上方不遮娃娃、不形成大圆环；不使用暗红/重金属色。
        /// 优质 tier1 = 一道粉金细环 + 柔光 + 4 颗小星星；稀有 tier2 = 粉金外环 + 小草莓粉内环 + 外细环 + 7 颗星星。
        /// 坐标与娃娃本体网格同空间：圆环位于局部 -Z 方向（躺放时朝上）。
        /// </summary>
        public static Mesh GetAuraMesh(int tier)
        {
            tier = Mathf.Clamp(tier, 1, 2);
            if (AuraCache.TryGetValue(tier, out var cached) && cached != null) return cached;
            var vertices = new List<Vector3>(900);
            var colors = new List<Color>(900);
            var triangles = new List<int>(3600);
            Color gold = Hex("#FFBF5E"), paleGold = Hex("#FFD79A"), rose = Hex("#FF7FAA"), starA = Hex("#FFC45E"), starB = Hex("#FF9BC0");

            AddAuraRing(vertices, colors, triangles, -0.52f, 0.44f, 0.21f, paleGold, tier == 2 ? 0.20f : 0.14f, 36);
            AddAuraRing(vertices, colors, triangles, -0.52f, 0.44f, 0.034f, gold, tier == 2 ? 0.86f : 0.66f, 36);
            if (tier == 2)
            {
                AddAuraRing(vertices, colors, triangles, -0.40f, 0.32f, 0.034f, rose, 0.92f, 28);
                AddAuraRing(vertices, colors, triangles, -0.66f, 0.60f, 0.028f, gold, 0.68f, 40);
            }
            int sparkles = tier == 2 ? 7 : 4;
            for (int i = 0; i < sparkles; i++)
            {
                float a = i * Mathf.PI * 2f / sparkles + 0.5f;
                float r = 0.55f + (i % 3) * 0.10f;
                float z = -0.58f - (i % 2) * 0.07f;
                Color c = tier == 2 && i % 3 == 0 ? rose : (i % 2 == 0 ? starA : starB);
                AddAuraSparkle(vertices, colors, triangles, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z), tier == 2 ? 0.105f : 0.075f, c, tier == 2 ? 1.0f : 0.90f);
            }
            var mesh = new Mesh { name = "高形态光环_" + tier };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            AuraCache[tier] = mesh;
            return mesh;
        }

        /// <summary>柔边圆环带：内/外缘 alpha=0、中脊 alpha=alpha，叠加混合下边缘自然消散。</summary>
        private static void AddAuraRing(List<Vector3> v, List<Color> c, List<int> t, float z, float radius, float halfWidth, Color color, float alpha, int segments)
        {
            int start = v.Count;
            Color edge = new Color(color.r, color.g, color.b, 0f);
            Color mid = new Color(color.r, color.g, color.b, alpha);
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                v.Add(new Vector3(ca * (radius - halfWidth), sa * (radius - halfWidth), z)); c.Add(edge);
                v.Add(new Vector3(ca * radius, sa * radius, z)); c.Add(mid);
                v.Add(new Vector3(ca * (radius + halfWidth), sa * (radius + halfWidth), z)); c.Add(edge);
            }
            for (int i = 0; i < segments; i++)
            {
                int a0 = start + i * 3, a1 = a0 + 1, a2 = a0 + 2;
                int b0 = a0 + 3, b1 = b0 + 1, b2 = b0 + 2;
                t.Add(a0); t.Add(a1); t.Add(b1); t.Add(a0); t.Add(b1); t.Add(b0);
                t.Add(a1); t.Add(a2); t.Add(b2); t.Add(a1); t.Add(b2); t.Add(b1);
            }
        }

        /// <summary>四角星芒：中心亮、四尖透明。</summary>
        private static void AddAuraSparkle(List<Vector3> v, List<Color> c, List<int> t, Vector3 center, float size, Color color, float alpha)
        {
            int start = v.Count;
            Color bright = new Color(color.r, color.g, color.b, alpha);
            Color clear = new Color(color.r, color.g, color.b, 0f);
            v.Add(center); c.Add(bright);
            v.Add(center + new Vector3(size, 0f, 0f)); c.Add(clear);
            v.Add(center + new Vector3(0f, size * 0.6f, 0f)); c.Add(clear);
            v.Add(center + new Vector3(-size, 0f, 0f)); c.Add(clear);
            v.Add(center + new Vector3(0f, -size * 0.6f, 0f)); c.Add(clear);
            for (int i = 0; i < 4; i++)
            {
                t.Add(start); t.Add(start + 1 + i); t.Add(start + 1 + (i + 1) % 4);
            }
        }

        /// <summary>按主题搭几何；所有部件都塞进同一组顶点/索引缓冲，最终只产出一个 Mesh。</summary>
        private sealed class Builder
        {
            private readonly int _theme, _tier;
            private readonly Color _body, _cream, _eye, _blush, _innerEar, _orange, _orangeDark, _leaf, _honey, _gold, _lightGold, _crimson, _sky, _snout, _white = Color.white;
            public readonly List<Vector3> Vertices = new List<Vector3>(2200);
            public readonly List<Vector3> Normals = new List<Vector3>(2200);
            public readonly List<Color> Colors = new List<Color>(2200);
            public readonly List<int> Triangles = new List<int>(9000);

            public Builder(int theme, int tier, Color body)
            {
                _theme = theme; _tier = tier; _body = body;
                _cream = Hex(CreamHex); _eye = Hex(EyeHex); _blush = Hex(BlushHex); _innerEar = Hex(InnerEarHex);
                _orange = Hex(OrangeHex); _orangeDark = Hex(OrangeDarkHex); _leaf = Hex(LeafHex); _honey = Hex(HoneyHex);
                _gold = Hex(GoldHex); _lightGold = Hex(LightGoldHex); _crimson = Hex(CrimsonHex); _sky = Hex(SkyHex); _snout = Hex(SnoutHex);
            }

            public void BuildDoll()
            {
                bool penguin = _theme == 5;
                // 胖乎乎比例：头大、身短、手脚短，仍落在既有胶囊 + 头部球碰撞体的范围内（碰撞体本身不在这里改）。
                Blob(new Vector3(0f, -0.12f, 0f), new Vector3(0.98f, 1.08f, 0.84f), _body, 7, 12);
                Blob(new Vector3(0f, -0.15f, 0.315f), new Vector3(0.66f, 0.74f, 0.28f), _cream, 6, 10);
                Blob(new Vector3(0f, 0.58f, 0.02f), new Vector3(0.88f, 0.82f, 0.80f), _body, 7, 12);

                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (penguin)
                    {
                        // 企鹅：扁一些的鳍状短手向外张开，橙色扁脚。
                        Blob(new Vector3(sign * 0.47f, -0.02f, 0.02f), new Vector3(0.20f, 0.52f, 0.40f), _body, 5, 8, Quaternion.Euler(0f, 0f, sign * 22f));
                        Blob(new Vector3(sign * 0.24f, -0.665f, 0.20f), new Vector3(0.36f, 0.17f, 0.48f), _orange, 4, 8, Quaternion.Euler(0f, sign * 10f, 0f));
                    }
                    else
                    {
                        Blob(new Vector3(sign * 0.47f, -0.06f, 0.05f), new Vector3(0.30f, 0.48f, 0.34f), _body, 5, 8, Quaternion.Euler(0f, 0f, sign * 12f));
                        Blob(new Vector3(sign * 0.27f, -0.59f, 0.13f), new Vector3(0.37f, 0.31f, 0.46f), _body, 5, 9);
                        Blob(new Vector3(sign * 0.27f, -0.60f, 0.31f), new Vector3(0.21f, 0.15f, 0.10f), _cream, 4, 7);
                    }
                    // 大眼 + 双点高光 + 糖果粉腮红（所有主题/品质一致，保证娃娃在堆里一眼可读）。
                    Blob(new Vector3(sign * 0.175f, 0.655f, 0.378f), new Vector3(0.118f, 0.158f, 0.075f), _eye, 5, 9);
                    Blob(new Vector3(sign * 0.175f - 0.030f, 0.698f, 0.416f), new Vector3(0.048f, 0.050f, 0.022f), _white, 3, 6);
                    Blob(new Vector3(sign * 0.175f + 0.032f, 0.617f, 0.411f), new Vector3(0.024f, 0.026f, 0.016f), _white, 2, 5);
                    Blob(new Vector3(sign * 0.295f, 0.512f, 0.324f), new Vector3(0.18f, 0.10f, 0.045f), _blush, 3, 7, Quaternion.Euler(0f, sign * 28f, 0f));
                }

                switch (_theme)
                {
                    case 4: BuildBear(true); break;   // 蜂蜜熊
                    case 6: BuildBunny(true); break;  // 蜜桃兔（单耳外翻）
                    case 7: BuildCat(true); break;    // 星夜猫（额头金星）
                    case 3: BuildPig(); break;
                    case 5: BuildPenguin(); break;
                    default: if (_theme == 1) BuildBunny(false); else if (_theme == 2) BuildCat(false); else BuildBear(false); break;
                }

                // 高罕度：金色小皇冠放在头顶中央，耳朵/呆毛在外侧，不靠换色单独表达稀有度。
                if (_tier > 0) Crown(1.015f, _tier == 2);
            }

            private void BuildBear(bool honeyBear)
            {
                // 蜂蜜熊比莓果熊耳朵更大更外张（几何差异），头顶再顶一滴蜂蜜；莓果熊则是草莓+两片叶。
                float earSize = honeyBear ? 0.40f : 0.36f;
                float earX = honeyBear ? 0.34f : 0.31f, earY = honeyBear ? 0.96f : 0.93f;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Blob(new Vector3(sign * earX, earY, 0f), new Vector3(earSize, earSize, 0.24f), _body, 5, 9);
                    Blob(new Vector3(sign * earX, earY, 0.085f), new Vector3(earSize * 0.56f, earSize * 0.56f, 0.10f), _innerEar, 4, 8);
                }
                // 圆吻部 + 深色鼻头 + 微笑嘴
                Blob(new Vector3(0f, 0.455f, 0.39f), new Vector3(honeyBear ? 0.36f : 0.34f, 0.235f, 0.20f), _cream, 5, 9);
                Blob(new Vector3(0f, 0.505f, 0.482f), new Vector3(0.105f, 0.068f, 0.06f), _eye, 4, 7);
                Blob(new Vector3(0f, 0.435f, 0.487f), new Vector3(0.03f, 0.04f, 0.022f), _eye, 2, 5);
                Blob(new Vector3(-0.05f, 0.418f, 0.482f), new Vector3(0.034f, 0.03f, 0.02f), _eye, 2, 5);
                Blob(new Vector3(0.05f, 0.418f, 0.482f), new Vector3(0.034f, 0.03f, 0.02f), _eye, 2, 5);
                Blob(new Vector3(0f, -0.24f, -0.43f), new Vector3(0.28f, 0.28f, 0.23f), _cream, 5, 9); // 奶油圆尾巴
                if (honeyBear)
                {
                    // 蜂蜜熊：左耳上一滴蜂蜜，和莓果熊的草莓区分。
                    Blob(new Vector3(-0.35f, 1.16f, 0.03f), new Vector3(0.16f, 0.19f, 0.15f), _honey, 4, 7);
                    Blob(new Vector3(-0.35f, 1.26f, 0.03f), new Vector3(0.075f, 0.095f, 0.075f), _honey, 3, 6);
                }
                else
                {
                    // 莓果熊：左耳上停着一颗草莓和两片薄荷叶。
                    Blob(new Vector3(-0.34f, 1.105f, 0.03f), new Vector3(0.16f, 0.17f, 0.15f), _crimson, 4, 7);
                    Blob(new Vector3(-0.385f, 1.20f, 0.03f), new Vector3(0.11f, 0.05f, 0.07f), _leaf, 2, 5, Quaternion.Euler(0f, 0f, 28f));
                    Blob(new Vector3(-0.295f, 1.205f, 0.03f), new Vector3(0.11f, 0.05f, 0.07f), _leaf, 2, 5, Quaternion.Euler(0f, 0f, -28f));
                }
            }

            private void BuildBunny(bool floppy)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (floppy && sign == 1)
                    {
                        // 蜜桃兔：右侧长耳外翻下垂（约 -115°），与晴空兔直立双耳形成轮廓差异。
                        var rot = Quaternion.Euler(0f, 0f, -115f);
                        var basePoint = new Vector3(0.26f, 0.98f, 0.02f);
                        var center = basePoint + rot * new Vector3(0f, 0.28f, 0f);
                        Blob(center, new Vector3(0.21f, 0.58f, 0.20f), _body, 6, 10, rot);
                        Blob(center + rot * new Vector3(0f, 0.01f, 0.075f), new Vector3(0.105f, 0.38f, 0.10f), _innerEar, 5, 8, rot);
                    }
                    else
                    {
                        var rot = Quaternion.Euler(0f, 0f, -sign * 8f);
                        var center = new Vector3(sign * 0.26f, 1.21f, 0f);
                        Blob(center, new Vector3(0.22f, 0.68f, 0.20f), _body, 6, 10, rot);
                        Blob(center + rot * new Vector3(0f, -0.03f, 0.075f), new Vector3(0.11f, 0.46f, 0.10f), _innerEar, 5, 8, rot);
                    }
                }
                Blob(new Vector3(0f, 0.452f, 0.39f), new Vector3(0.28f, 0.20f, 0.18f), _cream, 5, 9);
                Blob(new Vector3(0f, 0.50f, 0.47f), new Vector3(0.09f, 0.06f, 0.055f), _eye, 4, 7);
                Blob(new Vector3(0f, 0.43f, 0.475f), new Vector3(0.026f, 0.034f, 0.02f), _eye, 2, 5);
                Blob(new Vector3(-0.042f, 0.416f, 0.47f), new Vector3(0.03f, 0.028f, 0.02f), _eye, 2, 5);
                Blob(new Vector3(0.042f, 0.416f, 0.47f), new Vector3(0.03f, 0.028f, 0.02f), _eye, 2, 5);
                Blob(new Vector3(-0.036f, 0.396f, 0.462f), new Vector3(0.058f, 0.075f, 0.035f), _white, 2, 5); // 兔牙
                Blob(new Vector3(0.036f, 0.396f, 0.462f), new Vector3(0.058f, 0.075f, 0.035f), _white, 2, 5);
                Blob(new Vector3(0f, -0.24f, -0.43f), new Vector3(0.30f, 0.30f, 0.24f), _cream, 5, 9); // 大绒球尾巴
                if (floppy)
                {
                    // 左耳根的糖果粉蝴蝶结
                    Blob(new Vector3(-0.35f, 0.975f, 0.15f), new Vector3(0.15f, 0.10f, 0.07f), _blush, 3, 6, Quaternion.Euler(0f, 0f, -28f));
                    Blob(new Vector3(-0.21f, 0.99f, 0.15f), new Vector3(0.15f, 0.10f, 0.07f), _blush, 3, 6, Quaternion.Euler(0f, 0f, 28f));
                    Blob(new Vector3(-0.28f, 0.982f, 0.17f), new Vector3(0.075f, 0.075f, 0.06f), _cream, 2, 5);
                }
            }

            private void BuildCat(bool starry)
            {
                float tipY = starry ? 1.42f : 1.36f;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    // 尖耳：低面数圆锥，耳尖明显外倾；内耳是嵌在前侧的粉色小锥。
                    Cone(new Vector3(sign * 0.26f, 0.88f, 0.02f), new Vector3(sign * 0.40f, tipY, 0.02f), 0.17f, _body, 8, 3);
                    Cone(new Vector3(sign * 0.275f, 0.925f, 0.085f), new Vector3(sign * 0.375f, tipY - 0.10f, 0.075f), 0.095f, _innerEar, 6, 2);
                }
                Blob(new Vector3(0f, 0.45f, 0.385f), new Vector3(0.30f, 0.20f, 0.19f), _cream, 5, 9);
                Blob(new Vector3(0f, 0.495f, 0.468f), new Vector3(0.085f, 0.058f, 0.05f), _blush, 4, 7); // 粉色小鼻
                Blob(new Vector3(-0.045f, 0.405f, 0.462f), new Vector3(0.034f, 0.03f, 0.02f), _eye, 2, 5);
                Blob(new Vector3(0.045f, 0.405f, 0.462f), new Vector3(0.034f, 0.03f, 0.02f), _eye, 2, 5);
                // 胡须每侧两根，细长伸出脸侧，是猫的第二个识别点。
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Blob(new Vector3(sign * 0.47f, 0.545f, 0.36f), new Vector3(0.38f, 0.035f, 0.035f), _cream, 2, 5, Quaternion.Euler(0f, 0f, sign * 9f));
                    Blob(new Vector3(sign * 0.47f, 0.465f, 0.36f), new Vector3(0.38f, 0.035f, 0.035f), _cream, 2, 5, Quaternion.Euler(0f, 0f, -sign * 7f));
                }
                // 长尾巴从右后方绕起，尾尖奶油色。
                var tail = new[]
                {
                    new Vector3(0.32f, -0.34f, -0.34f), new Vector3(0.46f, -0.24f, -0.42f), new Vector3(0.57f, -0.10f, -0.44f),
                    new Vector3(0.64f, 0.04f, -0.42f), new Vector3(0.67f, 0.18f, -0.38f), new Vector3(0.68f, 0.31f, -0.32f)
                };
                float[] sizes = { 0.20f, 0.21f, 0.20f, 0.19f, 0.18f, 0.17f };
                for (int i = 0; i < tail.Length; i++)
                    Blob(tail[i], Vector3.one * sizes[i], i == tail.Length - 1 ? _cream : _body, 4, 7);
                if (starry)
                {
                    // 星夜猫：额头一枚金色四角星（两片薄椭球交叉）。
                    var star = new Vector3(0f, 0.86f, 0.322f);
                    Blob(star, new Vector3(0.16f, 0.045f, 0.05f), _gold, 2, 5, Quaternion.Euler(0f, 0f, 45f));
                    Blob(star, new Vector3(0.16f, 0.045f, 0.05f), _gold, 2, 5, Quaternion.Euler(0f, 0f, -45f));
                }
            }

            private void BuildPig()
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    // 垂耳：从头顶两侧向外下方耷拉，耳朵旋转约 42°。
                    var rot = Quaternion.Euler(0f, 0f, sign * 42f);
                    var basePoint = new Vector3(sign * 0.31f, 0.84f, 0.03f);
                    var center = basePoint + rot * new Vector3(0f, -0.10f, 0f);
                    Blob(center, new Vector3(0.21f, 0.38f, 0.14f), _body, 5, 8, rot);
                    Blob(center + new Vector3(0f, -0.02f, 0.062f), new Vector3(0.12f, 0.23f, 0.07f), _innerEar, 4, 6, rot);
                }
                // 圆圆的粉色猪鼻 + 两个深色鼻孔，是最醒目的正面识别点。
                Blob(new Vector3(0f, 0.475f, 0.44f), new Vector3(0.34f, 0.25f, 0.19f), _snout, 6, 10);
                Blob(new Vector3(-0.07f, 0.49f, 0.535f), new Vector3(0.06f, 0.085f, 0.035f), _eye, 3, 6);
                Blob(new Vector3(0.07f, 0.49f, 0.535f), new Vector3(0.06f, 0.085f, 0.035f), _eye, 3, 6);
                // 卷卷尾巴：右后侧一圈小绒球。
                Blob(new Vector3(0.38f, -0.12f, -0.32f), new Vector3(0.17f, 0.16f, 0.15f), _body, 3, 6);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * Mathf.PI * 2f / 7f + 0.5f;
                    var p = new Vector3(0.50f + Mathf.Cos(a) * 0.015f, -0.10f + Mathf.Cos(a) * 0.10f, -0.34f + Mathf.Sin(a) * 0.10f);
                    Blob(p, new Vector3(0.14f, 0.14f, 0.14f), _body, 3, 6);
                }
            }

            private void BuildPenguin()
            {
                // 无耳；橙色上喙更大、下喙略暗，头顶两撮呆毛。
                Cone(new Vector3(0f, 0.50f, 0.36f), new Vector3(0f, 0.455f, 0.62f), 0.135f, _orange, 8, 3);
                Cone(new Vector3(0f, 0.44f, 0.37f), new Vector3(0f, 0.42f, 0.565f), 0.085f, _orangeDark, 6, 2);
                Blob(new Vector3(-0.10f, 0.985f, 0.03f), new Vector3(0.13f, 0.15f, 0.12f), _body, 3, 6, Quaternion.Euler(0f, 0f, 18f));
                Blob(new Vector3(0.10f, 0.985f, 0.03f), new Vector3(0.13f, 0.15f, 0.12f), _body, 3, 6, Quaternion.Euler(0f, 0f, -18f));
                Blob(new Vector3(0f, -0.36f, -0.40f), new Vector3(0.18f, 0.16f, 0.14f), _body, 3, 6); // 小尾羽
            }

            /// <summary>金色小皇冠：软圆冠带 + 5 个圆锥尖 + 冠尖圆珠 + 正面宝石，全部用顶点色嵌在同一网格里。</summary>
            private void Crown(float bandCenterY, bool royal)
            {
                float r = royal ? 0.205f : 0.185f;
                Blob(new Vector3(0f, bandCenterY, 0f), new Vector3(r * 2.1f, 0.15f, r * 2.1f), _gold, 4, 10);
                for (int i = 0; i < 5; i++)
                {
                    float a = Mathf.PI * 0.5f + i * Mathf.PI * 2f / 5f; // 第一个尖朝正前（+Z），与五官同侧
                    float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                    float rr = r * 0.72f;
                    bool front = i == 0;
                    float tipY = bandCenterY + (front ? (royal ? 0.30f : 0.26f) : (royal ? 0.22f : 0.19f));
                    var basePoint = new Vector3(cx * rr, bandCenterY + 0.04f, cz * rr);
                    var tip = new Vector3(cx * rr * 1.1f, tipY, cz * rr * 1.1f);
                    Cone(basePoint, tip, 0.052f, front ? _lightGold : _gold, 5, 2);
                    Blob(tip, new Vector3(0.065f, 0.065f, 0.065f), _lightGold, 2, 5);
                }
                Blob(new Vector3(0f, bandCenterY + 0.015f, r * 1.02f + 0.035f), new Vector3(0.085f, 0.10f, 0.06f), royal ? _crimson : _sky, 3, 6);
            }

            /// <summary>椭球绒球：position 为球心，rotation 默认无；size 为直径。</summary>
            private void Blob(Vector3 position, Vector3 size, Color color, int rings, int segments, Quaternion rotation)
            {
                int start = Vertices.Count;
                for (int y = 0; y <= rings; y++)
                {
                    float phi = Mathf.PI * y / rings;
                    float sinPhi = Mathf.Sin(phi), cosPhi = Mathf.Cos(phi);
                    for (int x = 0; x <= segments; x++)
                    {
                        float theta = Mathf.PI * 2f * x / segments;
                        var direction = new Vector3(sinPhi * Mathf.Cos(theta), cosPhi, sinPhi * Mathf.Sin(theta));
                        Vertices.Add(position + rotation * (Vector3.Scale(direction, size) * 0.5f));
                        Normals.Add(rotation * new Vector3(direction.x / size.x, direction.y / size.y, direction.z / size.z).normalized);
                        Colors.Add(color);
                        if (y < rings && x < segments)
                        {
                            int a = start + y * (segments + 1) + x, b = a + segments + 1;
                            // 极点处省掉面积为 0 的三角形（顶点仍保留，绕序不变）。
                            if (y > 0) { Triangles.Add(a); Triangles.Add(a + 1); Triangles.Add(b); }
                            if (y < rings - 1) { Triangles.Add(a + 1); Triangles.Add(b + 1); Triangles.Add(b); }
                        }
                    }
                }
            }

            private void Blob(Vector3 position, Vector3 size, Color color, int rings, int segments)
            {
                Blob(position, size, color, rings, segments, Quaternion.identity);
            }

            /// <summary>尖锥（猫耳/喙/皇冠尖）：从 baseCenter 到 tip，底面嵌进主体，不封底。绕序与椭球一致，朝外可见。</summary>
            private void Cone(Vector3 baseCenter, Vector3 tip, float baseRadius, Color color, int segments, int rings)
            {
                Vector3 axis = tip - baseCenter;
                float height = axis.magnitude;
                if (height < 0.0001f) return;
                Vector3 up = axis / height;
                Vector3 reference = Mathf.Abs(up.y) > 0.95f ? Vector3.forward : Vector3.up;
                Vector3 forward = Vector3.Cross(up, reference).normalized;
                Vector3 right = Vector3.Cross(forward, up);
                int start = Vertices.Count;
                for (int y = 0; y <= rings; y++)
                {
                    float t = (float)y / rings;
                    float radius = baseRadius * (1f - t);
                    for (int x = 0; x <= segments; x++)
                    {
                        float theta = Mathf.PI * 2f * x / segments;
                        Vector3 radial = right * Mathf.Cos(theta) + forward * Mathf.Sin(theta);
                        Vertices.Add(baseCenter + axis * t + radial * radius);
                        Normals.Add(t >= 0.999f ? up : (radial * height + up * baseRadius).normalized);
                        Colors.Add(color);
                        if (y < rings && x < segments)
                        {
                            int a = start + y * (segments + 1) + x, b = a + segments + 1;
                            Triangles.Add(a); Triangles.Add(a + 1); Triangles.Add(b);
                            if (y < rings - 1) { Triangles.Add(a + 1); Triangles.Add(b + 1); Triangles.Add(b); }
                        }
                    }
                }
            }
        }
    }
}
