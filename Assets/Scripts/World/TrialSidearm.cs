using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatchDoll.World
{
    /// <summary>结尾特写。相机局部空间中的原创道具和手套，由演出时间直接采样。</summary>
    public sealed class TrialSidearm : MonoBehaviour
    {
        Transform wrist;
        Mesh mesh;
        Material[] finishes;

        public void Build()
        {
            if (wrist) return;
            var model = new Model();
            model.SculptSidearm();
            model.SculptHand();
            mesh = model.Bake();
            finishes = model.paints.ToArray();

            var go = new GameObject(mesh.name) { layer = gameObject.layer };
            wrist = go.transform;
            wrist.SetParent(transform, false);
            wrist.localScale = Vector3.one * .001f;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = finishes;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Sample(0);
        }

        public void Sample(float seconds)
        {
            // 先抬臂，再翻腕看一眼侧面。回正前略沉，停稳后只保留很轻的呼吸。
            float lift = Mathf.SmoothStep(0, 1, seconds / .71f);
            float turn = Mathf.SmoothStep(0, 1, (seconds - .24f) / .61f);
            float settle = Mathf.SmoothStep(0, 1, (seconds - .86f) / .64f);
            float look = turn - settle;
            float breath = Mathf.Sin(seconds * 2.1f) * settle;
            wrist.localPosition = new Vector3(.116f + .089f * (1 - lift) - .016f * look,
                -.084f - .342f * (1 - lift) + .020f * look + .0018f * breath,
                .389f - .031f * look);
            wrist.localRotation = Quaternion.Euler(26 * (1 - lift) - 9 * look - 2 + .23f * breath,
                -36 - 21 * look + 16 * (1 - lift), 8 + 21 * (lift - turn) - 18 * look + .44f * breath);
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (finishes != null)
                foreach (var mat in finishes) Destroy(mat);
        }

        // 所有造型在同一坐标系中放样，+Z 向前。建好只保留一个渲染器，按涂装分子网格。
        sealed class Model
        {
            public readonly List<Material> paints = new();
            readonly List<Vector3> vertices = new();
            readonly List<List<int>> faces = new();
            readonly Shader shader = Shader.Find("Universal Render Pipeline/Lit");

            int Paint(int rgb, float gloss, float metal = 0, float glow = .14f)
            {
                Color tint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                var mat = new Material(shader) { name = "特写_" + rgb.ToString("X6") };
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Smoothness", gloss);
                mat.SetFloat("_Metallic", metal);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", tint.linear * glow);
                mat.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                paints.Add(mat);
                faces.Add(new List<int>());
                return paints.Count - 1;
            }

            public void SculptSidearm()
            {
                int ink = Paint(0x121B2A, .30f, .12f);
                int blue = Paint(0x28394D, .43f, .30f);
                int steel = Paint(0x516A81, .53f, .42f);
                int edge = Paint(0xA1C3D4, .60f, .48f, .21f);
                int amber = Paint(0xFF971B, .41f, .12f, .58f);
                int ice = Paint(0x60FFFA, .36f, 0, 2.1f);

                // 狭长的切角上盖、悬挑的尾部和分层的下沿，留出护圈的负形。
                Block(ink, 0, -13, 68, 39, 20, 209, 4);
                Block(blue, 0, -21, 18, 43, 17, 107, 5);
                Block(ink, 0, -72, -4, 38, 115, 58, 9, 13);
                Block(steel, 0, -126, -17, 44, 14, 67, 5, 13);
                Block(blue, 0, -21, 135, 33, 18, 89, 4);
                Block(ink, 0, -40, 86, 15, 39, 10, 3, 15);
                Block(blue, 0, -57, 51, 16, 10, 64, 3, -4);
                Block(ink, 0, -39, 46, 10, 24, 9, 3, -21);
                Block(steel, 0, 6, 81, 42, 32, 246, 7);
                Block(blue, 0, 7, 80, 44, 29, 241, 6);
                Block(ink, 0, 5, 191, 45, 35, 32, 6);
                Block(amber, 0, 5, 178, 46, 36, 9, 2);
                Block(blue, 0, 5, 193, 46, 36, 22, 5);

                // 折线饰带、平行刻纹和顶面嵌片，刻意把高亮留给棱线和三个瞄点。
                Block(ink, 0, 22, 85, 25, 3, 173, 1);
                Block(steel, 0, 23, 72, 19, 3, 85, 1);
                Block(blue, 0, 24, 71, 15, 3, 70, 1);
                Block(amber, 0, 24, 135, 5, 2, 33, .8f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Block(edge, side * 17, 20.5f, 78, 2, 2, 185, .6f, 0, -45 * side);
                    Block(steel, side * 22, 5, 108, 3, 18, 118, 1);
                    Block(ink, side * 23, 4, 112, 3, 13, 96, 1);
                    Block(amber, side * 24, 7, 124, 3, 5, 68, 1);
                    for (int i = 0; i < 3; ++i)
                        Block(amber, side * 24, 5, 74 + i * 6, 3, 11, 3, .8f, 29);
                    for (int i = 0; i < 6; ++i)
                        Block(ink, side * 22, 6, -27 + i * 9, 4, 21, 5, 1, 23);
                    Block(steel, side * 20, -15, 29, 5, 8, 35, 2);
                    Block(ink, side * 10, 28, -26, 12, 13, 18, 3);
                    Block(ice, side * 10, 29, -35, 6, 5, 2, .7f);
                }
                Block(ink, 0, 27, 186, 11, 13, 17, 3);
                Block(ice, 0, 30, 177, 5, 7, 3, 1);
                Block(ink, 0, 4, -42, 28, 24, 6, 2);
                Block(steel, 0, 5, -45, 20, 17, 4, 1);
                Block(amber, 0, 5, -47, 8, 8, 2, .8f, 0, 45);
            }

            public void SculptHand()
            {
                int cream = Paint(0xFFEDE1, .24f);
                int seam = Paint(0xE6B6AA, .20f);
                int pink = Paint(0xFF8FA0, .26f);
                int berry = Paint(0xDF506E, .28f);
                // 手掌从右侧包住握柄。各指沿自己的折线连续放样，拇指在镜头可见的一面。
                Tube(cream, 16, new Vector4(8,-72,-75,32), new Vector4(12,-69,-48,40),
                    new Vector4(19,-67,-25,40), new Vector4(28,-65,6,32), new Vector4(29,-64,19,19));
                Tube(cream, 12, new Vector4(28,-43,-8,15), new Vector4(33,-37,17,14),
                    new Vector4(28,-31,48,12), new Vector4(22,-29,70,10), new Vector4(20,-29,76,6));
                for (int i = 0; i < 3; ++i)
                {
                    float y = -68 - 20 * i, z = 28 - 6 * i, r = 12 - .85f * i;
                    Tube(cream, 12, new Vector4(23,y,z-38,r), new Vector4(26,y,z-9,r),
                        new Vector4(17,y,z+7,r), new Vector4(-5,y,z+9,r), new Vector4(-22,y,z+2,r*.92f),
                        new Vector4(-25,y,z-10,r*.78f), new Vector4(-24,y,z-15,r*.44f));
                }
                Tube(cream, 16, new Vector4(7,-73,-60,26), new Vector4(-12,-61,-44,25),
                    new Vector4(-26,-48,-22,19), new Vector4(-29,-41,1,16),
                    new Vector4(-27,-37,23,13), new Vector4(-26,-37,30,9), new Vector4(-26,-37,33,4));

                // 奶油卷边、草莓粉罗纹和宽松泡泡袖，袖管一直延伸到画外。
                Vector3 axis = new Vector3(.16f, -.32f, -1).normalized;
                Vector3 origin = new Vector3(9, -72, -57);
                Vector4 Ring(float t, float r)
                {
                    Vector3 p = origin + axis * t;
                    return new Vector4(p.x, p.y, p.z, r);
                }
                Tube(cream, 24, Ring(42, 41), Ring(57, 52), Ring(74, 60), Ring(100, 63), Ring(215, 68));
                Tube(seam, 24, Ring(-4, 36), Ring(2, 41), Ring(8, 42));
                Tube(cream, 24, Ring(0, 39), Ring(4, 44), Ring(10, 45), Ring(15, 42));
                Tube(berry, 24, Ring(11, 40), Ring(15, 46), Ring(46, 49), Ring(51, 45));
                Tube(pink, 24, Ring(16, 46), Ring(20, 49), Ring(40, 51), Ring(45, 49));
                for (int i = 0; i < 24; ++i)
                {
                    Vector3 radial = Quaternion.AngleAxis(i * 15, axis) * Vector3.Cross(axis, Vector3.right).normalized;
                    Tube(pink, 7, Ring(19, 3) + (Vector4)(radial * 47), Ring(24, 4) + (Vector4)(radial * 48),
                        Ring(39, 4) + (Vector4)(radial * 50), Ring(43, 3) + (Vector4)(radial * 48));
                }
            }

            // 切角矩形沿纵向放样。每个面独立顶点，保留低多边形的清晰折光。
            void Block(int paint, float x, float y, float z, float w, float h, float d, float cut,
                float pitch = 0, float roll = 0)
            {
                Vector3 center = new Vector3(x, y, z);
                Quaternion q = Quaternion.Euler(pitch, 0, roll);
                float a = w * .5f, b = h * .5f, c = d * .5f;
                Vector2[] corners = { new(a-cut,b), new(-a+cut,b), new(-a,b-cut), new(-a,-b+cut),
                    new(-a+cut,-b), new(a-cut,-b), new(a,-b+cut), new(a,b-cut) };
                var indices = faces[paint];
                int start = vertices.Count;
                for (int i = 0; i < 8; ++i)
                {
                    Vector2 p = corners[i], next = corners[(i + 1) % 8];
                    Vector3 near = center + q * new Vector3(p.x, p.y, -c);
                    Vector3 far = center + q * new Vector3(p.x, p.y, c);
                    int n = vertices.Count;
                    vertices.Add(near);
                    vertices.Add(center + q * new Vector3(next.x, next.y, -c));
                    vertices.Add(center + q * new Vector3(next.x, next.y, c));
                    vertices.Add(far);
                    Quad(indices, n, n + 1, n + 2, n + 3);
                    vertices.Add(near);
                    vertices.Add(far);
                    if (i < 2) continue;
                    indices.Add(start + 4); indices.Add(n + 4); indices.Add(n - 2);
                    indices.Add(start + 5); indices.Add(n - 1); indices.Add(n + 5);
                }
            }

            // 各截面沿折线连续传递朝向，圆滑的手套和织物共用这套放样。
            void Tube(int paint, int steps, params Vector4[] rings)
            {
                var indices = faces[paint];
                int start = vertices.Count;
                Vector3 across = Vector3.up;
                for (int j = 0; j < rings.Length; ++j)
                {
                    Vector3 p = rings[j];
                    Vector3 tangent = ((Vector3)rings[Mathf.Min(j + 1, rings.Length - 1)] -
                        (Vector3)rings[Mathf.Max(j - 1, 0)]).normalized;
                    Vector3 other = Vector3.Cross(tangent, across).normalized;
                    across = Vector3.Cross(other, tangent);
                    int row = vertices.Count;
                    for (int i = 0; i < steps; ++i)
                    {
                        float a = i * (2 * Mathf.PI / steps);
                        vertices.Add(p + (Mathf.Cos(a) * across + Mathf.Sin(a) * other) * rings[j].w);
                        if (j == 0) continue;
                        int n = row + i, next = row + (i + 1) % steps;
                        Quad(indices, n - steps, next - steps, next, n);
                    }
                }
                int end = vertices.Count - steps;
                for (int i = 2; i < steps; ++i)
                {
                    indices.Add(start); indices.Add(start + i); indices.Add(start + i - 1);
                    indices.Add(end); indices.Add(end + i - 1); indices.Add(end + i);
                }
            }

            static void Quad(List<int> indices, int a, int b, int c, int d)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(a); indices.Add(c); indices.Add(d);
            }

            public Mesh Bake()
            {
                var result = new Mesh { name = "裁决 · 右手近景" };
                result.SetVertices(vertices);
                result.subMeshCount = faces.Count;
                for (int i = 0; i < faces.Count; ++i) result.SetTriangles(faces[i], i, false);
                result.RecalculateNormals();
                result.RecalculateBounds();
                result.UploadMeshData(true);
                return result;
            }
        }
    }
}
