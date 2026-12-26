using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatchDoll.World
{
    /// <summary>晴空兔卷扬机。所有造型均由本地截面生成，网格按材质合批，升级只复用网格。</summary>
    internal sealed class FairgroundClaw
    {
        private readonly Material sky, milk, ink, peach, red, gold, steel, lamp, mint;
        private readonly List<Material> finishes = new List<Material>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly Dictionary<Material, List<int>> faces = new Dictionary<Material, List<int>>();
        private readonly Mesh head, arm, car;
        private readonly Material[] headMats, armMats, carMats;
        private Transform mascot;

        public FairgroundClaw(Transform trolley, Transform cable)
        {
            sky = Paint("晴空烤漆", 0x42B2FA, .12f, .48f);
            milk = Paint("奶霜瓷白", 0xFFF6DC, .03f, .36f);
            ink = Paint("蓝紫软胶", 0x343354, .02f, .25f);
            peach = Paint("蜜桃耳芯", 0xFF9187, 0, .28f);
            red = Paint("草莓缎带", 0xF43851, .08f, .48f);
            gold = Paint("香槟铜", 0xFFBB32, .42f, .52f);
            steel = Paint("冰蓝拉丝钢", 0x93C4E1, .52f, .57f);
            mint = Paint("薄荷硅胶", 0x65E5CD, .02f, .31f);
            lamp = Paint("环形工作指示", 0x9EFFF4, 0, .5f);
            lamp.EnableKeyword("_EMISSION");
            BuildHead();
            head = Bake("晴空兔机芯", out headMats);
            BuildArm();
            arm = Bake("星扣液压臂", out armMats);
            BuildCar();
            car = Bake("云朵绞盘", out carMats);
            if (trolley != null)
            {
                foreach (var r in trolley.GetComponentsInChildren<Renderer>()) r.enabled = false;
                Mount(trolley, car, carMats, 1);
            }
            if (cable != null && cable.TryGetComponent<Renderer>(out var rope)) rope.sharedMaterial = ink;
        }

        public void Attach(PhysicalClawRig rig)
        {
            mascot = Mount(rig.hubBody.transform, head, headMats, rig.RigScale);
            // 轨道净空固定，升级时限制机芯高度，耳尖始终低于小车底沿。
            mascot.localScale = new Vector3(rig.RigScale, Mathf.Min(1.18f, rig.RigScale), rig.RigScale);
            foreach (var finger in rig.fingers)
            {
                // 胶囊和承托垫保留原网格、缩放及碰撞，新增轴套只跟随铰链。
                for (int i = 0; i < 5; i++)
                {
                    var link = finger.transform.GetChild(i);
                    link.GetComponent<Renderer>().sharedMaterial = i < 2 ? steel : i == 4 ? ink : milk;
                }
                Mount(finger.transform, arm, armMats, rig.RigScale);
            }
        }

        public void Signal(CraneState state, bool blocked, float elapsed)
        {
            Color color = state == CraneState.Closing ? new Color(1f,.57f,.08f) :
                state == CraneState.Descending ? new Color(.22f,.75f,1f) :
                state == CraneState.Idle && blocked ? new Color(1f,.19f,.28f) :
                state == CraneState.Releasing ? new Color(1f,.87f,.32f) : new Color(.18f,1f,.78f);
            float pulse = .5f + .5f * Mathf.Sin(Time.time * (state == CraneState.Idle ? 3f : 8f));
            lamp.SetColor("_BaseColor", color);
            lamp.SetColor("_EmissionColor", color.linear * (.45f + .48f * pulse));
            if (mascot != null)
            {
                float nod = state == CraneState.Closing || state == CraneState.Releasing
                    ? 8f * Mathf.Sin(17f * elapsed) * Mathf.Exp(-5f * elapsed) : 0f;
                mascot.localRotation = Quaternion.Euler(nod, 0, 0);
            }
        }

        private void BuildHead()
        {
            // 前脸朝向展厅入口（-Z），双耳外撇，在正面与俯视之间留出钢索通道。
            Drum(ink, 0,-.205f,0, 1.32f,.27f,1.32f);
            Drum(lamp, 0,-.20f,0, 1.35f,.095f,1.35f);
            Drum(gold, 0,-.08f,0, 1.39f,.09f,1.39f);
            Drum(steel, 0,.69f,0, .42f,.42f,.42f);
            Drum(gold, 0,.83f,0, .47f,.14f,.47f);
            Drum(ink, 0,.95f,0, .24f,.17f,.24f);
            Ball(sky, 0,.324f,0, 1.70f,1.16f,1.40f,0,32);
            Ball(milk, 0,.302f,-.427f, 1.42f,.934f,.666f,0,32);
            foreach (int s in new[] { -1, 1 })
            {
                Ball(sky,s*.465f,1.05f,-.12f,.408f,1.11f,.375f,-s*17,20);
                Ball(peach,s*.479f,1.102f,-.241f,.251f,.823f,.174f,-s*17,20);
                Ball(ink,s*.279f,.36f,-.726f,.147f,.203f,.086f);
                Ball(milk,s*.279f-.021f,.403f,-.764f,.047f,.055f,.025f);
                Ball(peach,s*.434f,.217f,-.683f,.21f,.103f,.055f,-s*9);
                Ball(red,s*.172f,-.101f,-.659f,.405f,.275f,.22f,s*20);
                Ball(gold,s*.795f,.31f,0,.237f,.532f,.532f);
                Ball(ink,s*.848f,.31f,0,.18f,.412f,.412f);
                Ball(lamp,s*.898f,.31f,0,.142f,.273f,.273f);
                Ball(ink,s*.048f,.223f,-.756f,.132f,.046f,.038f,s*28);
            }
            Ball(ink,0,.269f,-.758f,.111f,.078f,.052f);
            Ball(gold,0,-.103f,-.774f,.193f,.191f,.129f);
            Star(.572f,.681f,-.505f,.193f);
            // 低视角也能看见的底部照明透镜。
            Drum(steel,0,-.354f,0,.785f,.119f,.785f);
            Ball(lamp,0,-.402f,0,.544f,.14f,.544f);
        }

        private void BuildCar()
        {
            Drum(ink,0,-.208f,0,2.12f,.26f,1.45f,0,.36f);
            Drum(sky,0,.043f,0,2.24f,.552f,1.53f,0,.34f);
            Drum(milk,0,.234f,0,2.27f,.244f,1.56f,0,.34f);
            Drum(gold,0,.133f,0,2.272f,.059f,1.57f,0,.34f);
            Drum(steel,0,-.351f,0,.85f,.246f,.85f);
            Drum(gold,0,-.461f,0,.60f,.134f,.60f);
            for (int i = -2; i <= 2; i++)
                Ball(ink,i*.128f,-.02f,-.758f,.062f,.174f,.052f,-18);
            foreach (int s in new[] { -1, 1 })
            {
                Ball(ink,s*.817f,-.024f,-.716f,.325f,.33f,.193f);
                Ball(lamp,s*.817f,-.024f,-.781f,.219f,.219f,.123f);
                Ball(red,s*.874f,.33f,0,.271f,.19f,.814f);
            }
        }

        private void BuildArm()
        {
            Ball(ink,0,0,0,.394f,.394f,.444f);
            Drum(sky,.235f,-.378f,0,.301f,.795f,.301f,31.89f);
            Drum(gold,.426f,-.685f,0,.311f,.119f,.311f,31.89f);
            Drum(ink,.56f,-.9f,0,.303f,.178f,.303f,23f);
            Drum(milk,.602f,-1.07f,0,.249f,.232f,.249f,14f);
            Ball(sky,.76f,-1.7f,0,.398f,.398f,.357f);
            foreach (int s in new[] { -1,1 })
            {
                Ball(gold,0,0,s*.205f,.275f,.275f,.085f);
                Ball(ink,.76f,-1.7f,s*.155f,.291f,.291f,.104f);
                Ball(gold,.76f,-1.7f,s*.195f,.172f,.172f,.085f);
            }
            Drum(mint,.557f,-2.114f,0,.301f,.241f,.301f,-26f);
            Drum(gold,.629f,-1.966f,0,.293f,.064f,.293f,-26f);
        }

        private Material Paint(string name, int rgb, float metallic, float gloss)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor("_BaseColor", new Color32((byte)(rgb >> 16),(byte)(rgb >> 8),(byte)rgb,255));
            mat.SetFloat("_Smoothness", gloss);
            mat.SetFloat("_Metallic", metallic);
            finishes.Add(mat);
            return mat;
        }

        private static Transform Mount(Transform parent, Mesh mesh, Material[] materials, float scale)
        {
            var go = new GameObject(mesh.name) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        private List<int> Surface(Material mat)
        {
            if (!faces.TryGetValue(mat, out var indices)) faces[mat] = indices = new List<int>();
            return indices;
        }

        private void Ball(Material mat,float x,float y,float z,float w,float h,float d,float tilt = 0,int steps = 12)
            => Loft(mat,new Vector3(x,y,z),new Vector3(w,h,d)*.5f,tilt,steps,1f,false);

        private void Drum(Material mat,float x,float y,float z,float w,float h,float d,float tilt = 0,float power = 1f)
            => Loft(mat,new Vector3(x,y,z),new Vector3(w,h,d)*.5f,tilt,24,power,true);

        private static float Power(float a,float p) => Mathf.Sign(a)*Mathf.Pow(Mathf.Abs(a),p);

        // 逐圈放样；圆柱使用倒角截面，小车对横截面取超椭圆。
        private void Loft(Material mat, Vector3 center, Vector3 size, float tilt, int steps, float power, bool flat)
        {
            var indices = Surface(mat);
            Quaternion rotation = Quaternion.Euler(0,0,tilt);
            int rows = flat ? 7 : steps / 2;
            for (int j = 0; j <= rows; j++)
            {
                float angle = (j / (float)rows - .5f) * Mathf.PI;
                float y = Mathf.Sin(angle), r = Mathf.Cos(angle);
                if (flat)
                {
                    int k = Mathf.Min(j,rows-j);
                    y = (j < 4 ? -1f : 1f) * (k <= 1 ? 1f : k == 2 ? .937f : .77f);
                    r = k == 0 ? 0f : k == 1 ? .864f : k == 2 ? .962f : 1f;
                }
                int start = vertices.Count;
                for (int i = 0; i < steps; i++)
                {
                    float a = 2 * Mathf.PI * i / steps;
                    var p = new Vector3(Power(Mathf.Cos(a),power)*r,y,Power(Mathf.Sin(a),power)*r);
                    vertices.Add(center + rotation * Vector3.Scale(p,size));
                    if (j == 0) continue;
                    int b = start+i, c = start+(i+1)%steps;
                    if (j != rows) { indices.Add(b-steps); indices.Add(b); indices.Add(c); }
                    if (j != 1) { indices.Add(b-steps); indices.Add(c); indices.Add(c-steps); }
                }
            }
        }

        private void Star(float x,float y,float z,float radius)
        {
            int start = vertices.Count;
            var indices = Surface(gold);
            vertices.Add(new Vector3(x,y,z-.096f));
            vertices.Add(new Vector3(x,y,z+.109f));
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI / 5f, r = radius * (i%2 == 0 ? 1f : .54f);
                vertices.Add(new Vector3(x+Mathf.Sin(a)*r, y+Mathf.Cos(a)*r, z));
                int b = start+2+i, c = start+2+(i+1)%10;
                indices.Add(start); indices.Add(b); indices.Add(c);
                indices.Add(start+1); indices.Add(c); indices.Add(b);
            }
        }

        private Mesh Bake(string name, out Material[] materials)
        {
            var mesh = new Mesh { name = name, subMeshCount = faces.Count };
            mesh.SetVertices(vertices);
            materials = new Material[faces.Count];
            int i = 0;
            foreach (var pair in faces)
            {
                materials[i] = pair.Key;
                mesh.SetTriangles(pair.Value, i++);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            faces.Clear(); vertices.Clear();
            return mesh;
        }

        public void Dispose()
        {
            Object.Destroy(head); Object.Destroy(arm); Object.Destroy(car);
            foreach (var mat in finishes) Object.Destroy(mat);
        }
    }
}
