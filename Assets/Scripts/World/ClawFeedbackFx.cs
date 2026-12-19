using UnityEngine;
using UnityEngine.Rendering;

namespace CatchDoll.World
{
    /// <summary>
    /// 抓取 3D 反馈（轻量、池化、无碰撞、不投影、不参与物理/计分）：夹紧瞬间的小星屑、松爪/入仓的柔光星尘。
    /// 只用一个 ParticleSystem（world 模拟、最大 72 粒、禁用自动发射、由 Emit 手动喷发）＋运行时生成的 32×32 四角星贴图，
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

            var rot = _ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-50f, 50f);

            var pr = _ps.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.alignment = ParticleSystemRenderSpace.View;
            pr.material = _material;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.minParticleSize = 0f;
            pr.maxParticleSize = 2.5f;
            pr.sortingFudge = -20f;
            _ps.Play();
        }

        /// <summary>夹紧瞬间：爪指收拢处一小圈暖白/奶黄/草莓粉星屑（向上外侧轻散）。</summary>
        public void EmitGrip(Vector3 clawPos, float scale)
        {
            EnsureReady();
            float s = Mathf.Clamp(scale, 1f, 1.9f);
            int count = 10;
            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)count) * Mathf.PI * 2f + Rand(0f, 0.6f);
                float r = Rand(0.25f, 0.85f) * s;
                Vector3 pos = clawPos + new Vector3(Mathf.Cos(a) * r, Rand(-0.35f, 0.25f) * s, Mathf.Sin(a) * r);
                Vector3 vel = new Vector3(Mathf.Cos(a) * Rand(0.5f, 1.5f), Rand(0.9f, 2.2f), Mathf.Sin(a) * Rand(0.5f, 1.5f)) * (0.75f + 0.15f * s);
                Color c = i % 3 == 0 ? Col(1f, 0.88f, 0.56f) : i % 3 == 1 ? Col(1f, 0.97f, 0.90f) : Col(1f, 0.66f, 0.73f);
                Emit(pos, vel, c, Rand(0.16f, 0.28f) * (0.9f + 0.12f * s), Rand(0.45f, 0.75f), 1f);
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
                Vector3 vel = new Vector3(Mathf.Cos(a) * Rand(0.25f, 0.9f), Rand(0.9f, 2.0f), Mathf.Sin(a) * Rand(0.25f, 0.9f));
                Color c = i % 4 == 0 ? Col(0.62f, 1f, 0.86f) : i % 4 == 1 ? Col(1f, 0.88f, 0.56f) : i % 4 == 2 ? Col(1f, 0.97f, 0.90f) : Col(1f, 0.68f, 0.76f);
                Emit(pos, vel, c, Rand(0.20f, 0.34f), Rand(0.60f, 1.00f), 0.9f);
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
                Vector3 vel = new Vector3(Mathf.Cos(a) * Rand(0.2f, 0.8f), Rand(1.2f, 2.6f), Mathf.Sin(a) * Rand(0.2f, 0.8f));
                Color c = i % 3 == 0 ? Col(1f, 0.86f, 0.48f) : i % 3 == 1 ? Col(1f, 0.74f, 0.80f) : Col(1f, 0.97f, 0.90f);
                Emit(pos, vel, c, Rand(0.20f, 0.36f), Rand(0.70f, 1.10f), 1f);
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

        /// <summary>运行时生成 32×32 四角星（中心亮核 + 十字星芒，柔和衰减）；白底透明，粒子色由 startColor 着色。</summary>
        private static Texture2D BuildStarTexture()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "抓取星屑星形";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    float v = ((y + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float core = Mathf.Clamp01(1f - r / 0.34f);
                    core = core * core * (3f - 2f * core);
                    float rayH = Mathf.Clamp01(1f - Mathf.Abs(v) / 0.085f) * Mathf.Clamp01(1f - Mathf.Abs(u) / 0.96f);
                    float rayV = Mathf.Clamp01(1f - Mathf.Abs(u) / 0.085f) * Mathf.Clamp01(1f - Mathf.Abs(v) / 0.96f);
                    float rays = Mathf.Max(rayH, rayV);
                    rays = rays * rays;
                    float a = Mathf.Clamp01(core + rays * 0.85f);
                    if (r > 0.99f) a = 0f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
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
