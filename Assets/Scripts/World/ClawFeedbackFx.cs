using UnityEngine;
using UnityEngine.Rendering;

namespace CatchDoll.World
{
    /// <summary>
    /// 抓取 3D 反馈（轻量、池化、无碰撞、不投影、不参与物理/计分）：夹紧瞬间的小星屑、松爪/入仓的柔光星尘。
    /// 一个世界空间粒子池按事件选取星芒、泡泡和五角星三种手绘形状。
    /// 复用 Resources/AimLine 的 Sprites/Default 材质实例（不新增着色器依赖、不新增灯光、不产生持久资源）。
    /// 随机数用私有 System.Random（固定种子），不触碰 UnityEngine.Random 全局流，避免影响任何玩法随机。
    /// </summary>
    public class ClawFeedbackFx : MonoBehaviour
    {
        private const int MaxParticles = 72;
        private ParticleSystem _ps;
        private Material _material;
        private Texture2D _starTexture;
        private System.Random _rng;

        public bool IsReady => _ps != null;

        /// <summary>惰性创建粒子系统与星形贴图（只建一次）。</summary>
        public void EnsureReady()
        {
            if (_ps != null) return;
            if (_rng == null) _rng = new System.Random(20261219);
            _starTexture = BuildStarTexture();
            Material baseMat = Resources.Load<Material>("AimLine");
            if (baseMat != null) _material = new Material(baseMat);
            else
            {
                Shader shader = Shader.Find("Sprites/Default");
                _material = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit"));
            }
            _material.name = "抓取星屑材质";
            _material.mainTexture = _starTexture;
            if (_material.HasProperty("_Color")) _material.SetColor("_Color", Color.white);

            var go = new GameObject("抓取星屑池");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = MaxParticles;
            main.startLifetime = 0.7f;
            main.startSpeed = 0f;
            main.startSize = 0.22f;
            main.startRotation = 0f;
            main.gravityModifier = 0.16f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = _ps.emission;
            emission.enabled = false;
            var shape = _ps.shape;
            shape.enabled = false;

            var col = _ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.92f, 0.22f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(gradient);

            var size = _ps.sizeOverLifetime;
            size.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.22f, 1.15f), new Keyframe(1f, 0.22f));
            size.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var sheet = _ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 3;
            sheet.numTilesY = 1;
            sheet.timeMode = ParticleSystemAnimationTimeMode.Speed;
            sheet.speedRange = new Vector2(0f, 6f);
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f,0f,1f,.999f));

            var pr = _ps.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.alignment = ParticleSystemRenderSpace.View;
            pr.material = _material;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.minParticleSize = 0f;
            pr.maxParticleSize = .042f;
            pr.sortingFudge = -20f;
            _ps.Play();
        }

        /// <summary>夹紧时星芒从指关节内收，在娃娃上方消失。</summary>
        public void EmitGrip(Vector3 clawPos, float scale)
        {
            EnsureReady();
            float s = Mathf.Clamp(scale, 1f, 1.9f);
            int count = 10;
            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)count) * Mathf.PI * 2f + Rand(0f, 0.6f);
                float r = Rand(1.04f, 1.4f) * s;
                Vector3 pos = clawPos + new Vector3(Mathf.Cos(a) * r, Rand(-0.35f, 0.25f) * s, Mathf.Sin(a) * r);
                Vector3 vel = new Vector3(-Mathf.Cos(a) * 1.56f, Rand(.35f, .87f), -Mathf.Sin(a) * 1.56f);
                Color c = i % 3 == 0 ? Col(1f, 0.88f, 0.56f) : i % 3 == 1 ? Col(1f, 0.97f, 0.90f) : Col(1f, 0.66f, 0.73f);
                Emit(pos, vel, c, Rand(.25f,.43f)*s, Rand(.39f,.58f), 1f);
            }
        }

        /// <summary>松爪：出口上方薄荷/奶黄/粉的柔光星尘（缓慢上浮散开，配合绿色下落光束与扩散环）。</summary>
        public void EmitRelease(Vector3 chuteMouth)
        {
            EnsureReady();
            int count = 12;
            for (int i = 0; i < count; i++)
            {
                float a = Rand(0f, Mathf.PI * 2f);
                float r = Rand(0.5f, 2.6f);
                Vector3 pos = chuteMouth + new Vector3(Mathf.Cos(a) * r, Rand(0.05f, 0.9f), Mathf.Sin(a) * r);
                Vector3 vel = new Vector3(Mathf.Cos(a) * .58f, Rand(3.1f, 3.68f), Mathf.Sin(a) * .58f);
                Color c = i % 4 == 0 ? Col(0.62f, 1f, 0.86f) : i % 4 == 1 ? Col(1f, 0.88f, 0.56f) : i % 4 == 2 ? Col(1f, 0.97f, 0.90f) : Col(1f, 0.68f, 0.76f);
                Emit(pos, vel, c, Rand(.24f, .45f), Rand(.48f,.70f), .83f);
            }
        }

        /// <summary>入仓：奶黄/金/草莓粉星屑从出口口沿轻轻升起（数量随入仓只数略增，最多 18 颗）。</summary>
        public void EmitCollect(Vector3 chuteMouth, int collected)
        {
            EnsureReady();
            int count = Mathf.Clamp(8 + collected * 2, 8, 18);
            for (int i = 0; i < count; i++)
            {
                float a = Rand(0f, Mathf.PI * 2f);
                float r = Rand(0.3f, 2.0f);
                Vector3 pos = chuteMouth + new Vector3(Mathf.Cos(a) * r, Rand(0.0f, 1.1f), Mathf.Sin(a) * r);
                Vector3 vel = new Vector3(Mathf.Cos(a) * 1.56f, Rand(5.35f, 5.72f), Mathf.Sin(a) * 1.56f);
                Color c = i % 3 == 0 ? Col(1f, 0.86f, 0.48f) : i % 3 == 1 ? Col(1f, 0.74f, 0.80f) : Col(1f, 0.97f, 0.90f);
                Emit(pos, vel, c, Rand(.35f,.61f), Rand(.63f,.97f), 1f);
            }
        }

        private void Emit(Vector3 pos, Vector3 vel, Color color, float size, float life, float alpha)
        {
            if (_ps == null) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startColor = new Color(color.r, color.g, color.b, alpha),
                startSize = size,
                startLifetime = life,
                rotation = Rand(0f, 360f),
                angularVelocity = Rand(-70f, 70f)
            };
            _ps.Emit(ep, 1);
        }

        private float Rand(float min, float max)
        {
            if (_rng == null) _rng = new System.Random(20261219);
            return min + (float)_rng.NextDouble() * (max - min);
        }

        private static Color Col(float r, float g, float b)
        {
            return new Color(r, g, b, 1f);
        }

        /// <summary>横排图集，第一格为菱形星芒，第二格为带高光的泡泡，第三格为金边五角星。</summary>
        private static Texture2D BuildStarTexture()
        {
            const int size = 64;
            var tex = new Texture2D(3 * size, size, TextureFormat.RGBA32, false);
            tex.name = "抓取星屑星形";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[3 * size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    float v = ((y + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    int at = y * 3 * size + x;
                    float ray = Mathf.Pow(Mathf.Abs(u), .65f) + Mathf.Pow(Mathf.Abs(v), .65f);
                    pixels[at] = new Color(1,1,1,Mathf.Clamp01((.96f-ray)*16f));
                    float rim = Mathf.Clamp01((.096f - Mathf.Abs(r-.736f))*24f);
                    float shine = Mathf.Clamp01((.148f - new Vector2(u+.3f,v-.33f).magnitude)*24f);
                    pixels[at + size] = new Color(1,1,1,Mathf.Clamp01(rim+shine+(r < .74f ? .15f : 0)));
                    float sector = Mathf.PI / 5;
                    float angle = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(u,v)+sector, sector*2)-sector);
                    float edge = .907f - r * (Mathf.Cos(angle) + 1.56f * Mathf.Sin(angle));
                    var star = Color.Lerp(new Color(1f,.68f,.19f), Color.white, Mathf.Clamp01((edge-.08f)*14f));
                    star.a = Mathf.Clamp01(edge * 21f);
                    pixels[at + 2 * size] = star;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
            if (_starTexture != null) Destroy(_starTexture);
        }
    }
}
