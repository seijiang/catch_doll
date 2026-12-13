using System.Collections.Generic;
using UnityEngine;

namespace CatchDoll.World
{
    /// <summary>共用低面数、顶点着色的毛绒模型，每只娃娃一个渲染器，避免数万个独立部件。</summary>
    public static class PlushMeshFactory
    {
        private static readonly Dictionary<int, Mesh> Cache = new Dictionary<int, Mesh>();
        private static readonly string[] Palette = { "#DA91A0", "#91BCD5", "#95BDA1", "#B7A2CE", "#D7B67A", "#88B6BA", "#E5ADA1", "#969BC7" };

        public static Mesh Get(int theme, int tier)
        {
            int key = theme * 3 + tier;
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            ColorUtility.TryParseHtmlString(tier == 2 ? "#B96379" : tier == 1 ? "#C5A05C" : Palette[theme % 8], out Color body);
            var cream = new Color(0.96f, 0.91f, 0.82f);
            var dark = new Color(0.07f, 0.10f, 0.14f);
            var blush = Color.Lerp(body, new Color(0.9f, 0.42f, 0.47f), 0.55f);
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var colors = new List<Color>(); var triangles = new List<int>();
            AddSphere(vertices, normals, colors, triangles, new Vector3(0, -0.12f, 0), new Vector3(0.97f, 1.08f, 0.82f), body);
            AddSphere(vertices, normals, colors, triangles, new Vector3(0, -0.16f, 0.31f), new Vector3(0.64f, 0.73f, 0.27f), cream);
            AddSphere(vertices, normals, colors, triangles, new Vector3(0, 0.58f, 0.02f), new Vector3(0.86f, 0.80f, 0.78f), body);
            // 圆润的手脚让外轮廓不再像彩色小球；主体碰撞体覆盖身体和头部。
            for (int sign = -1; sign <= 1; sign += 2)
            {
                AddSphere(vertices, normals, colors, triangles, new Vector3(sign * 0.46f, -0.05f, 0.03f), new Vector3(0.30f, 0.50f, 0.35f), body);
                AddSphere(vertices, normals, colors, triangles, new Vector3(sign * 0.27f, -0.59f, 0.13f), new Vector3(0.37f, 0.31f, 0.46f), body);
                AddSphere(vertices, normals, colors, triangles, new Vector3(sign * 0.27f, -0.60f, 0.31f), new Vector3(0.21f, 0.15f, 0.10f), cream);
                bool bunny = theme == 1 || theme == 6;
                bool cat = theme == 2 || theme == 7;
                if (theme != 5)
                {
                    var ep = new Vector3(sign * (bunny ? 0.23f : 0.31f), bunny ? 1.09f : 0.94f, 0f);
                    var es = bunny ? new Vector3(0.23f, 0.79f, 0.24f) : cat ? new Vector3(0.27f, 0.40f, 0.24f) : new Vector3(0.35f, 0.35f, 0.24f);
                    AddSphere(vertices, normals, colors, triangles, ep, es, body);
                    AddSphere(vertices, normals, colors, triangles, ep + Vector3.forward * 0.08f, Vector3.Scale(es, new Vector3(0.55f, 0.65f, 0.5f)), blush);
                }
                AddSphere(vertices, normals, colors, triangles, new Vector3(sign * 0.17f, 0.63f, 0.365f), new Vector3(0.082f, 0.112f, 0.055f), dark);
                AddSphere(vertices, normals, colors, triangles, new Vector3(sign * 0.17f - 0.012f, 0.65f, 0.392f), Vector3.one * 0.025f, Color.white);
                AddSphere(vertices, normals, colors, triangles, new Vector3(sign * 0.27f, 0.51f, 0.345f), new Vector3(0.14f, 0.075f, 0.03f), blush);
            }
            AddSphere(vertices, normals, colors, triangles, new Vector3(0, 0.47f, 0.385f), new Vector3(0.28f, 0.18f, 0.16f), cream);
            AddSphere(vertices, normals, colors, triangles, new Vector3(0, 0.51f, 0.47f), new Vector3(0.085f, 0.055f, 0.045f), dark);
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * 0.025f;
                AddSphere(vertices, normals, colors, triangles, new Vector3(x, 0.44f + Mathf.Abs(x) * 0.3f, 0.46f), Vector3.one * 0.019f, dark);
            }
            // 只把渲染网格绕Y转180度：躺放90度后五官朝上，既有刚体与碰撞布局保持不变。
            for (int i = 0; i < vertices.Count; i++)
            {
                var v = vertices[i]; vertices[i] = new Vector3(-v.x, v.y, -v.z);
                var n = normals[i]; normals[i] = new Vector3(-n.x, n.y, -n.z);
            }
            var mesh = new Mesh { name = "毛绒共用网格_" + key };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            Cache[key] = mesh;
            return mesh;
        }

        private static void AddSphere(List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t, Vector3 position, Vector3 size, Color color)
        {
            const int rings = 7, segments = 12;
            int start = v.Count;
            for (int y = 0; y <= rings; y++)
            {
                float phi = Mathf.PI * y / rings;
                for (int x = 0; x <= segments; x++)
                {
                    float theta = Mathf.PI * 2 * x / segments;
                    var direction = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    v.Add(position + Vector3.Scale(direction, size) * 0.5f);
                    n.Add(new Vector3(direction.x / size.x, direction.y / size.y, direction.z / size.z).normalized);
                    c.Add(color);
                    if (y < rings && x < segments)
                    {
                        int a = start + y * (segments + 1) + x, b = a + segments + 1;
                        t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b);
                    }
                }
            }
        }
    }
}
