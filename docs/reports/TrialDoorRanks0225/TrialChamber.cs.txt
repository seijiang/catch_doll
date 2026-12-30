using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using CatchDoll.Data;
using CatchDoll.UI;

namespace CatchDoll.World
{
    /// <summary>结尾镜头的封闭试炼室。门墙各一批，顶棚与地坪共一批。</summary>
    public sealed class TrialChamber : MonoBehaviour
    {
        const int Black = 0x20282F, Iron = 0x44535A, Steel = 0x829499;
        const int Red = 0xFF2715, Ice = 0xCEF6FF, Hazard = 0xEBA141, Deck = 0x576770;
        static readonly int Seconds = Shader.PropertyToID("_Seconds");
        readonly List<Mesh> meshes = new List<Mesh>(5);
        Material material;

        /// <summary>四面墙的门号（TrialDoor_0..3）：3/4/5/6 对应 3★/4★/5★/6★。 </summary>
        public static readonly int[] DoorRanks = { 3, 4, 5, 6 };

        /// <summary>门牌数字用对应星级的主色（薄荷 / 葡萄紫 / 奶黄金 / 草莓红）。</summary>
        public static int DoorTint(int index)
        {
            Color c = GachaVisualStyle.Accent((RarityTier)DoorRanks[index]);
            return (Mathf.RoundToInt(c.r * 255f) << 16) | (Mathf.RoundToInt(c.g * 255f) << 8) | Mathf.RoundToInt(c.b * 255f);
        }

        public static int DigitMask(int digit)
        {
            // 七段式钢印，从上横开始顺时针，最后为中横；含 5、6 的遮罩。
            return digit == 0 ? 63 : digit == 1 ? 6 : digit == 2 ? 91 : digit == 3 ? 79 : digit == 4 ? 102 : digit == 5 ? 109 : digit == 6 ? 125 : 0;
        }

        public void Build()
        {
            if (material) return;
            material = new Material(Resources.Load<Shader>("TrialChamber")) { name = "试炼室 · 冷轧钢" };
            var batch = new Batch();
            for (int i = 0; i < DoorRanks.Length; i++)
            {
                BuildWall(batch, DoorRanks[i], DoorTint(i));
                Quaternion yaw = Quaternion.Euler(0, i * 90, 0);
                Mount(batch, "TrialDoor_" + i, yaw * Vector3.forward * 5f, yaw);
            }
            batch.IsWall = false;
            BuildShell(batch);
            Mount(batch, "试炼室 · 地坪与天井", Vector3.zero, Quaternion.identity);
        }

        public void Sample(float seconds)
        {
            if (material) material.SetFloat(Seconds, seconds);
        }

        void Mount(Batch batch, string label, Vector3 position, Quaternion rotation)
        {
            var node = new GameObject(label) { layer = gameObject.layer };
            node.transform.SetParent(transform, false);
            node.transform.SetLocalPositionAndRotation(position, rotation);
            var mesh = batch.Bake(label);
            meshes.Add(mesh);
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void OnDestroy()
        {
            foreach (Mesh mesh in meshes) Destroy(mesh);
            if (material) Destroy(material);
        }

        // 门墙以墙面中点为原点，负 Z 指向室内。所有门号从室内看均为正向。
        static void BuildWall(Batch b, int number, int tint)
        {
            b.Box(0, 2.3f, .09f, 10, 4.6f, .18f, Black);
            b.Box(0, 4.19f, -.18f, 9.7f, .49f, .38f, Iron);
            b.Box(0, 4.01f, -.39f, 9.3f, .042f, .06f, Steel);
            b.Box(0, 1.7f, -.04f, 3.75f, 3.4f, .08f, Black);
            for (int side = -1; side <= 1; side += 2)
            {
                // 两扇装甲，错层压条和独立锁舌。
                b.Box(.755f * side, 1.59f, -.112f, 1.47f, 3.14f, .12f, Iron);
                b.Box(.76f * side, 1.86f, -.195f, 1.415f, 1.63f, .078f, 0x75858A);
                for (int i = 0; i < 3; i++)
                {
                    float y = i == 2 ? 2.91f : .295f + i * .495f;
                    b.Box(.758f * side, y, -.2f, 1.405f, .455f, .084f, 0x57686F);
                    b.Box(.827f * side, y, -.253f, .97f, .065f, .025f, Iron);
                }
                b.Box(.073f * side, 1.59f, -.247f, .084f, 3.03f, .056f, Black);
                b.Box(.13f * side, 1.59f, -.25f, .018f, 3.03f, .04f, Steel);
                b.Box(1.237f * side, 1.86f, -.245f, .15f, 1.42f, .042f, Iron);
                for (int i = 0; i < 7; i++)
                    b.Box(1.237f * side, 1.36f + .165f * i, -.273f, .105f, .043f, .024f, Black);
                for (int i = 0; i < 2; i++)
                {
                    float y = .59f + i * 1.88f;
                    b.Box(1.38f * side, y, -.33f, .55f, .285f, .15f, Black);
                    b.Box(1.43f * side, y, -.441f, .56f, .166f, .094f, Steel);
                    b.Box(1.37f * side, y, -.5f, .25f, .072f, .035f, Iron);
                }
                BuildBay(b, side);
            }
            Digit(b, -.565f, 0, tint);
            Digit(b, .565f, number, tint);
            b.Box(0, 1.026f, -.324f, .98f, .26f, .14f, Black);
            b.Box(0, 1.026f, -.406f, .75f, .15f, .053f, Iron);
            b.Box(0, 1.026f, -.442f, .34f, .048f, .021f, Red);

            // 由门扇向墙体逐层扫掠，形成深门洞、亮倒角和内凹橡胶密封圈。
            var lip = Gate(0, -.23f);
            void Step(float width, float z, int surface)
            {
                var next = Gate(width, z);
                for (int i = 0; i < lip.Length - 1; i++) b.Quad(lip[i], next[i], next[i + 1], lip[i + 1], surface);
                lip = next;
            }
            Step(0, -.45f, Iron);
            Step(.055f, -.52f, Steel);
            Step(.13f, -.52f, Black);
            Step(.21f, -.64f, Iron);
            Step(.27f, -.66f, Steel);
            Step(.53f, -.66f, 0x596973);
            Step(.6f, -.57f, Steel);
            Step(.655f, -.57f, Black);
            Step(.71f, -.5f, Iron);
            Step(.71f, -.015f, Black);
            b.Box(0, 3.535f, -.679f, 1.72f, .296f, .137f, Black);
            b.Box(0, 3.535f, -.76f, 1.4f, .106f, .055f, Red);
            for (int i = -2; i <= 2; i++) b.Box(i * .318f, 3.535f, -.8f, .035f, .19f, .042f, Iron);
            b.Box(0, .028f, -.51f, 3.22f, .056f, .64f, Iron);
            b.Box(0, .061f, -.69f, 2.86f, .011f, .128f, Hazard);
        }

        static Vector3[] Gate(float width, float z)
        {
            float x = 1.46f + width, top = 3.12f + width, cut = .39f + width * .586f;
            return new[] { new Vector3(-x, 0, z), new Vector3(-x, top - cut, z), new Vector3(cut - x, top, z),
                new Vector3(x - cut, top, z), new Vector3(x, top - cut, z), new Vector3(x, 0, z) };
        }

        static void Digit(Batch b, float x, int digit, int tint)
        {
            int mask = DigitMask(digit);
            if (digit == 1) x -= .224f;
            for (int i = 0; i < 7; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                bool horizontal = i % 3 == 0;
                float dx = horizontal ? 0 : i < 3 ? .224f : -.224f;
                float dy = horizontal ? (i == 0 ? .46f : i == 3 ? -.46f : 0) : i == 1 || i == 5 ? .23f : -.23f;
                b.Box(x + dx, 1.912f + dy, -.24f, horizontal ? .436f : .107f, horizontal ? .107f : .429f, .009f, tint);
            }
        }

        static void BuildBay(Batch b, int side)
        {
            float s = side;
            b.Box(1.85f * s, 1.55f, -.682f, .18f, 1.44f, .066f, Black);
            b.Box(1.85f * s, 1.753f, -.729f, .055f, .74f, .037f, Red);
            b.Box(1.85f * s, .535f, -.671f, .24f, .784f, .022f, Hazard);
            for (int i = 0; i < 4; i++)
                b.Box(1.85f * s, .21f + .788f * i, -.719f, .31f, .078f, .075f, Iron);

            // 分舱墙板、散热鳍片、检修立柱及成组立管。
            for (int i = 0; i < 2; i++)
            {
                float x = s * (2.655f + .93f * i);
                b.Box(x, 2, -.095f, .902f, 3.85f, .184f, i == 0 ? Iron : 0x53636A);
                b.Box(x, .65f, -.203f, .865f, .93f, .093f, 0x304149);
                b.Box(x, 2.51f, -.197f, .813f, 2.67f, .043f, 0x59676A);
                for (int k = 0; k < 4; k++)
                    b.Box(x + (k % 2 == 0 ? -.345f : .345f), k < 2 ? 1.24f : 3.784f, -.23f, .05f, .05f, .04f, Steel);
            }
            b.Box(2.66f * s, 2.53f, -.24f, .71f, .98f, .104f, Black);
            for (int i = 0; i < 9; i++) b.Box(2.66f * s, 2.11f + .104f * i, -.318f, .62f, .046f, .127f, Iron);
            b.Box(3.59f * s, 3.62f, -.35f, .79f, .185f, .39f, Black);
            b.Box(3.59f * s, 3.544f, -.543f, .666f, .058f, .061f, Ice);
            b.Box(3.11f * s, 2.03f, -.313f, .137f, 3.91f, .281f, Iron);
            b.Box(3.11f * s, 2.03f, -.46f, .093f, 3.84f, .04f, Steel);
            b.Box(3.09f * s, .163f, -.285f, 1.94f, .28f, .369f, Black);
            b.Box(3.09f * s, .326f, -.391f, 1.94f, .068f, .18f, Steel);
            b.Box(4.035f * s, 2.04f, -.36f, .251f, 3.98f, .701f, Iron);
            for (int i = 0; i < 3; i++)
            {
                var foot = new Vector3((4.24f + .173f * i) * s, 0, -.205f);
                b.Tube(foot, foot + Vector3.up * 4.4f, i == 0 ? .091f : .067f, i == 1 ? 0xA44831 : Steel);
                for (int k = 0; k < 3; k++)
                    b.Box(foot.x, .45f + k * 1.55f, foot.z, .17f, .126f, .244f, Black);
            }
        }

        static void BuildShell(Batch b)
        {
            b.Box(0, -.08f, 0, 10, .16f, 10, Deck);
            b.Box(0, 4.66f, 0, 10, .12f, 10, Black);
            for (int i = -3; i <= 3; i++)
            {
                b.Box(i * 1.375f, 4.513f, 0, .13f, .15f, 9.48f, Iron);
                b.Box(0, 4.4f, i * 1.375f, 9.5f, .169f, .176f, Iron);
            }
            for (int i = 0; i < 4; i++)
            {
                var yaw = Quaternion.Euler(0, 90 * i, 0);
                b.Tube(yaw * new Vector3(-4.42f, 4.175f, 4.39f), yaw * new Vector3(4.42f, 4.175f, 4.39f), .113f, Steel);
                b.Tube(yaw * new Vector3(0, 3.89f, 1.04f), yaw * new Vector3(0, 4.53f, 1.04f), .06f, Steel);
                b.Tube(yaw * new Vector3(.44f, 4.41f, .44f), yaw * new Vector3(4.23f, 4.41f, 4.23f), .146f, Iron);
            }
            // 悬吊的环形无影灯。留出暗心，和地面的危险环呼应。
            for (int i = 0; i < 48; i++)
            {
                var a = Quaternion.Euler(0, i * 7.5f, 0) * Vector3.forward;
                var c = Quaternion.Euler(0, (i + 1) * 7.5f, 0) * Vector3.forward;
                Vector3 At(Vector3 radial, float radius, float y) => radial * radius + Vector3.up * y;
                void Band(float r1, float h1, float r2, float h2, int color) =>
                    b.Quad(At(a, r1, h1), At(c, r1, h1), At(c, r2, h2), At(a, r2, h2), color);
                Band(.4f, 3.97f, .56f, 3.79f, Iron);
                Band(.56f, 3.79f, .72f, 3.79f, Black);
                Band(.72f, 3.79f, 1.06f, 3.79f, i % 6 == 0 ? Iron : Ice);
                Band(1.06f, 3.79f, 1.18f, 3.81f, Steel);
                Band(1.18f, 3.81f, 1.26f, 3.88f, Iron);
                Band(1.26f, 3.88f, 1.26f, 4.08f, Black);
            }
        }

        sealed class Batch
        {
            public bool IsWall = true;
            readonly List<Vector3> vertices = new List<Vector3>(8192);
            readonly List<Color32> colors = new List<Color32>(8192);
            readonly List<Vector4> faceUV = new List<Vector4>(8192);
            readonly List<int> indices = new List<int>(12288);

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int rgb)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                // 顶点色为原始颜料，透明通道只存表面类型，整个房间共用一个不透明材质。
                int kind = rgb == Red ? 1 : rgb == Ice ? 2 : rgb == Deck ? 3 : rgb == Hazard ? 4 : 0;
                var color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)(kind + (IsWall ? 8 : 0)));
                for (int i = 0; i < 4; i++) colors.Add(color);
                float w = (b - a).magnitude, h = (d - a).magnitude;
                faceUV.Add(new Vector4(0, 0, w, h)); faceUV.Add(new Vector4(w, 0, w, h));
                faceUV.Add(new Vector4(w, h, w, h)); faceUV.Add(new Vector4(0, h, w, h));
                indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
                indices.Add(start); indices.Add(start + 2); indices.Add(start + 3);
            }

            public void Box(float x, float y, float z, float width, float height, float depth, int rgb)
            {
                var p = new Vector3(x, y, z);
                var u = Vector3.right * (.5f * width);
                var v = Vector3.up * (.5f * height);
                var w = Vector3.forward * (.5f * depth);
                void Face(Vector3 center, Vector3 a, Vector3 b) => Quad(center - a - b, center + a - b, center + a + b, center - a + b, rgb);
                Face(p + u, v, w); Face(p - u, w, v);
                Face(p + v, w, u); Face(p - v, u, w);
                Face(p + w, u, v); Face(p - w, v, u);
            }

            public void Tube(Vector3 a, Vector3 b, float radius, int rgb)
            {
                var axis = (b - a).normalized;
                var v = Vector3.Cross(axis, Mathf.Abs(axis.y) > .99f ? Vector3.right : Vector3.up).normalized * radius;
                var turn = Quaternion.AngleAxis(30, axis);
                for (int i = 0; i < 12; i++)
                {
                    var next = turn * v;
                    Quad(a + v, a + next, b + next, b + v, rgb);
                    v = next;
                }
            }

            public Mesh Bake(string label)
            {
                var mesh = new Mesh { name = label };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0, faceUV);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                vertices.Clear(); colors.Clear(); faceUV.Clear(); indices.Clear();
                return mesh;
            }
        }
    }
}
