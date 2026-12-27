using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatchDoll.World
{
    /// <summary>晴空游园会。只替换展示层，柜体碰撞、操纵部件和门扇仍由原场景管理。</summary>
    public static class FairgroundRoom
    {
        const string Label = "晴空绒绒游园会";

        public static void Dress(GiantDollRoom room)
        {
            if (!room || room.transform.Find(Label) || !room.transform.Find("Console")) return;
            new Set(room.transform).Build();
        }

        sealed class Set
        {
            readonly Transform root, stage;
            readonly Material cream, sky, mint, teal, red, gold, pearl;
            readonly Dictionary<Material, List<CombineInstance>> shapes = new();
            readonly Dictionary<string, Material> art = new();
            readonly Mesh cube, ball, tube, card;

            public Set(Transform parent)
            {
                root = parent;
                stage = new GameObject(Label).transform;
                stage.SetParent(root, false);
                cube = root.Find("展厅后墙").GetComponent<MeshFilter>().sharedMesh;
                ball = root.Find("Console/摇杆/摇杆球头").GetComponent<MeshFilter>().sharedMesh;
                tube = root.Find("Console/摇杆底座").GetComponent<MeshFilter>().sharedMesh;
                card = new Mesh { name = "单面彩绘", vertices = new[] { new Vector3(-.5f,-.5f), new Vector3(-.5f,.5f), new Vector3(.5f,.5f), new Vector3(.5f,-.5f) },
                    uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] {0,1,2,0,2,3} };
                card.RecalculateNormals();
                cream = Coat("FFF4D7", .35f);
                sky = Coat("70C8F0", .49f);
                teal = Coat("338EAC", .46f);
                mint = Coat("87E6CC", .35f);
                red = Coat("F95968", .54f);
                gold = Coat("FFBF4A", .59f, .26f);
                pearl = Coat("FFF2BF", .4f, 0, .75f);
            }

            static Color Tint(string rgb) { ColorUtility.TryParseHtmlString("#" + rgb, out Color c); return c; }

            static Material Coat(string rgb, float gloss, float metal = 0, float glow = .065f)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = Label + rgb };
                m.SetColor("_BaseColor", Tint(rgb));
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", gloss);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Tint(rgb).linear * glow);
                return m;
            }

            void Add(Mesh mesh, Material m, Vector3 p, Vector3 scale, float yaw = 0, float pitch = 0, float roll = 0)
            {
                if (!shapes.TryGetValue(m, out var group)) shapes[m] = group = new List<CombineInstance>();
                group.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(p, Quaternion.Euler(pitch, yaw, roll), scale) });
            }

            void Print(string file, Vector3 p, float width, float height, float yaw = 0, float pitch = 0)
            {
                if (!art.TryGetValue(file, out var m))
                {
                    var image = Resources.Load<Texture2D>("FairgroundRoom/" + file);
                    if (!image) return;
                    image.wrapMode = TextureWrapMode.Clamp;
                    image.anisoLevel = 4;
                    bool mural = file == "Panorama" || file == "Meadow";
                    var backlight = mural ? Resources.Load<Shader>("FairgroundRoom/Mural") : null;
                    art[file] = m = backlight ? new Material(backlight) : Coat("FFFFFF", .1f, 0, 0);
                    m.name = Label + file;
                    m.SetTexture("_BaseMap", image);
                    if (backlight) m.SetFloat("_Gain", file == "Panorama" ? .86f : .68f);
                    else
                    {
                        m.SetFloat("_SpecularHighlights", 0);
                        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                    }
                }
                Add(card, m, p, new Vector3(width,height,1), yaw, pitch);
            }

            static void Hide(Transform parent, params string[] prefixes)
            {
                foreach (Transform t in parent)
                    foreach (string prefix in prefixes)
                        if (t.name.StartsWith(prefix, System.StringComparison.Ordinal))
                        {
                            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                            break;
                        }
            }

            static void Paint(Transform parent, Material m, params string[] prefixes)
            {
                foreach (Transform t in parent)
                    foreach (string prefix in prefixes)
                        if (t.name.StartsWith(prefix, System.StringComparison.Ordinal) && t.TryGetComponent(out MeshRenderer r)) r.sharedMaterial = m;
            }

            public void Build()
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = Tint("A7C9E5");
                RenderSettings.ambientEquatorColor = Tint("B1BAC4");
                RenderSettings.ambientGroundColor = Tint("B69783");
                foreach (var light in Object.FindObjectsOfType<Light>())
                    if (light.name == "暖色主光") { light.intensity = .88f; light.color = Tint("FFF6E9"); light.shadowStrength = .54f; }
                foreach (var cam in Object.FindObjectsOfType<Camera>(true))
                    if (cam.name == "PlayerCamera" || cam.name == "Main Camera") cam.backgroundColor = Tint("9BDAFA");
                Hall();
                Foyer();
                Console();
                Chute();
                // 同材质的固定部件一次合并，不创建额外碰撞体或逐帧脚本。
                foreach (var pair in shapes)
                {
                    var go = new GameObject(pair.Key.name);
                    go.transform.SetParent(stage, false);
                    var mesh = new Mesh { name = pair.Key.name, indexFormat = IndexFormat.UInt32 };
                    mesh.CombineMeshes(pair.Value.ToArray());
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = pair.Key;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    mesh.UploadMeshData(true);
                }
                Object.Destroy(card);
            }

            void Hall()
            {
                Hide(root, "后墙", "圆点灯牌", "侧墙", "幕布", "悬挂星点", "星点吊线");
                Paint(root, cream, "结构柱", "展厅后墙", "左侧围墙", "右侧围墙", "前侧观察");
                Paint(root, teal, "龙门侧轨");
                Paint(root, sky, "前侧细铜边");
                Paint(root, gold, "柱头镶边", "立柱铜饰条");
                // 目标金库（滑门/锁轮/招牌/目标金额/暖光）已整体移除：老场景若仍带子树，运行时兜底清掉，后墙只保留全景壁画。
                var legacyVault = root.Find("目标金库");
                if (legacyVault != null) Object.Destroy(legacyVault.gameObject);
                Print("Panorama", new(0,12.95f,16.965f), 42, 17.8f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Print("Meadow", new(s*20.975f,11.35f,0), 34.2f, 18.4f, s*90);
                    Add(cube, cream, new(s*21.25f,16.25f,0), new(.5f,8.55f,34.3f));
                    Add(cube, mint, new(s*20.90f,2.16f,0), new(.18f,.32f,34));
                    Add(cube, gold, new(s*20.80f,19.16f,0), new(.23f,.14f,34));
                    for (int i = -1; i <= 1; i++)
                        Add(tube, cream, new(s*20.83f,10.7f,i*10.8f), new(.32f,8.56f,.32f));
                    Add(tube, cream, new(s*19.92f,11,16.65f), new(.63f,10.8f,.63f));
                }
                Add(cube, teal, new(0,21.93f,16.78f), new(43,.46f,.85f));
                for (int i = -10; i <= 10; i++)
                {
                    var m = (i&1)==0 ? cream : red;
                    Add(cube, m, new(i*2,21.25f,16.50f), new(2,.95f,.58f));
                    Add(ball, m, new(i*2,20.85f,16.50f), new(2,.95f,.58f));
                }
            }

            void Foyer()
            {
                var foyer = root.Find("FreeArea");
                Hide(foyer, "地毯", "门厅地毯", "入口墙丝绒", "入口墙壁板", "入口墙云朵", "门厅丝绒", "门厅壁板", "门厅侧墙云朵", "吊灯_");
                Paint(foyer, cream, "门厅左墙", "门厅右墙", "入口墙段");
                Paint(foyer, mint, "入口墙护墙板", "门厅护墙板");
                Paint(foyer, sky, "入口墙顶", "门厅墙顶");
                Paint(root.Find("GlassPavilion"), sky, "幕墙底槛铜线", "竖梃柱");
                Print("Carpet", new(0,.025f,-24.6f), 5.4f,9.8f,0,90);
                for (int s = -1; s <= 1; s += 2)
                {
                    Print(s<0 ? "Panorama":"Meadow", new(12*s,4.28f,-29.75f),16.4f,5.83f,180);
                    Print("Meadow", new(21.465f*s,4.28f,-24.1f),11.9f,5.82f,s*90);
                    for (int j = 0; j < 4; j++)
                        Add(tube, cream, new(s*(3.77f+5.48f*j),4.3f,-29.7f), new(.23f,3,.23f));
                }
            }

            // 带圆角的水平层板，厚度受操纵杆和按键原落点约束。
            void Slab(Material m, Vector3 p, float w, float h, float d, float radius)
            {
                Add(cube, m, p, new(w-2*radius,h,d));
                Add(cube, m, p, new(w,h-.001f,d-2*radius));
                for (int x = -1; x <= 1; x+=2)
                    for (int z = -1; z <= 1; z+=2)
                        Add(tube, m, p + new Vector3(x*(w*.5f-radius),0,z*(d*.5f-radius)), new(radius*2,h*.499f,radius*2));
            }

            void Console()
            {
                var t = root.Find("Console");
                Hide(t, "操控台主体", "操控台底座", "操控台铜沿", "操控台丝绒", "操控台草莓", "面板铜框", "铜包角", "操控台铭牌", "斜面操作台");
                Paint(t, gold, "摇杆底座", "按钮外圈", "台面圆表");
                Paint(t, cream, "摇杆防尘套", "按钮底座");
                Paint(t, teal, "台面表盘");
                Paint(t.Find("摇杆"), red, "摇杆球头");
                Paint(t.Find("摇杆"), gold, "摇杆杆身");
                Vector3 p = t.localPosition;
                Slab(teal, p+Vector3.up*.075f,3.66f,.15f,1,.19f);
                Slab(sky,p+Vector3.up*.60f,3.6f,.92f,.95f,.19f);
                Slab(gold,p+Vector3.up*.205f,3.615f,.045f,.97f,.19f);
                Slab(red,p+Vector3.up*1.065f,3.78f,.09f,1.08f,.19f);
                Slab(cream,p+Vector3.up*1.145f,3.80f,.081f,1.10f,.19f);
                Print("Deck",p+new Vector3(0,1.187f,0),3.35f,.92f,0,90);
                Print("Badge",p+new Vector3(0,.628f,-.483f),3.16f,.78f);
                var sign = t.Find("铭牌文字");
                sign.localPosition = new Vector3(0,.627f,-.503f);
                sign.localScale *= 1.18f;
                for (int s=-1; s<=1; s+=2)
                    for (int i = 0; i < 3; i++)
                        Add(ball, pearl, p + new Vector3(1.675f*s,.39f+i*.226f,-.461f), new(.108f,.108f,.07f));
            }

            void Chute()
            {
                var t = root.Find("实际收货口");
                Paint(t, teal, "挡板");
                Paint(t, gold, "铜框");
                var p = GiantDollRoom.ChuteCenter;
                Print("Prize",p+new Vector3(0,1.58f,-3.913f),7.36f,1.80f);
                Hide(t.Find("入仓灯牌"), "入仓牌");
                var sign = p+new Vector3(0,4.25f,4.02f);
                Add(cube, cream, sign, new(4,1.5f,.21f));
                for (int s=-1; s<=1; s+=2)
                {
                    Add(tube,cream,sign+Vector3.right*(s*2),new(1.5f,.105f,1.5f),0,90);
                    Add(ball,gold,sign+new Vector3(2.22f*s,0,-.13f),Vector3.one*.34f);
                    Add(ball,sky,sign+new Vector3(1.51f*s,.92f,.02f),new(.5f,1.22f,.21f),0,0,-s*17);
                    Add(ball,red,sign+new Vector3(1.51f*s,.96f,-.033f),new(.24f,.8f,.16f),0,0,-s*17);
                }
            }
        }
    }
}
