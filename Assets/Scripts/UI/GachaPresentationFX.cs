using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 可爱简约·奶油草莓的抽卡动效层：开启光柱（beam ~0.70s）、爆娃冲击波、出货柔光/圆环、
    /// 翻牌星屑/彩纸与花瓣雨。只负责显示，不参与结算，也不消耗抽卡随机序列。
    /// 色板：草莓红/蜜桃/薄荷/奶黄/奶油白，去掉墨绿/黄铜/酒红。
    /// </summary>
    public class GachaPresentationFX : MonoBehaviour
    {
        private sealed class Bit
        {
            public Image image;
            public Vector2 velocity;
            public Vector2 origin;
            public Color color;
            public float age, life, rotation, endSize, startSize, spin, drag, gravity, sway;
            public float delay;
            public int kind; // 0 星屑/彩纸 / 1 圆环 / 2 柔光 / 3 光柱 / 4 花瓣
        }

        /// <summary>开启光柱时长（秒，真实时间）；十连/百连在它结束后开始卡片飞入。</summary>
        public const float BeamDuration = 0.70f;

        private readonly List<Bit> _bits = new List<Bit>();
        private readonly System.Random _random = new System.Random(3917);
        private RectTransform _layer, _shakeRoot;
        private float _shakeTime, _shakeTotal, _shakeStrength;
        private float _beamTime, _beamEmitTimer;
        private Color _beamMain = Color.white, _beamAccent = Color.white;

        public void Initialize(RectTransform root)
        {
            _shakeRoot = root;
            _layer = GalleryUI.Node(root, "BurstFeedback"); GalleryUI.Stretch(_layer);
        }

        /// <summary>爆娃拆启：大冲击波 + 星屑彩纸。</summary>
        public void Burst(RarityTier rarity) { Emit(rarity, 0, 0, new Vector2(0f, 20f)); }
        public void Burst(RarityTier rarity, int dollTier) { Emit(rarity, Mathf.Clamp(dollTier, 0, 2), 0, new Vector2(0f, 20f)); }

        /// <summary>稀有出货庆祝：柔和闪光 + 圆环 + 星屑 + 花瓣雨（默认从屏幕中部散开）。</summary>
        public void Celebrate(RarityTier rarity) { Emit(rarity, 0, 2, new Vector2(0f, 20f)); }
        public void Celebrate(RarityTier rarity, int dollTier) { Emit(rarity, Mathf.Clamp(dollTier, 0, 2), 2, new Vector2(0f, 20f)); }
        /// <summary>在指定舞台坐标（卡片位置）庆祝。</summary>
        public void Celebrate(RarityTier rarity, int dollTier, Vector2 origin) { Emit(rarity, Mathf.Clamp(dollTier, 0, 2), 2, origin); }

        /// <summary>单张翻牌落定：按星级 + 形态给一小簇星屑/光环；5★/6★ 与高形态附带轻震。</summary>
        public void Reveal(RarityTier rarity, int dollTier) { Emit(rarity, Mathf.Clamp(dollTier, 0, 2), 1, new Vector2(0f, 20f)); }
        /// <summary>在指定舞台坐标（卡片位置）翻牌爆破。</summary>
        public void Reveal(RarityTier rarity, int dollTier, Vector2 origin) { Emit(rarity, Mathf.Clamp(dollTier, 0, 2), 1, origin); }

        /// <summary>十连/百连进入结果前：中心竖向光柱 + 光晕 + 星屑上升（约 0.70s），随后卡片从中心飞入。</summary>
        public void PlayBeam(RarityTier rarity, int dollTier)
        {
            if (_layer == null) return;
            float power = Mathf.Clamp01(((int)rarity - 2) / 4f); // 3★→0.25 … 6★→1
            float form = dollTier == 2 ? 1f : dollTier == 1 ? 0.45f : 0f;
            Color accent = GachaVisualStyle.Accent(rarity);
            Color formGlow = GachaVisualStyle.FormGlow(dollTier);
            _beamMain = Color.Lerp(accent, GachaVisualStyle.StrawberryLight, 0.25f);
            _beamAccent = Color.Lerp(formGlow, GachaVisualStyle.Butter, 0.35f);
            _beamTime = BeamDuration;
            _beamEmitTimer = 0f;

            float burstY = 46f;
            float colH = 760f;
            float colY = burstY - colH * 0.5f + 46f;

            // 竖向光柱（宽柔光 → 中束 → 奶油亮芯），底亮顶淡，约 0.70s 内淡出。
            var wide = Make("BeamWide", GachaVisualStyle.Beam, GachaVisualStyle.A(_beamMain, 0.30f + power * 0.06f), new Vector2(0f, colY));
            wide.kind = 3; wide.life = 0.86f; wide.startSize = 470f + power * 60f; wide.endSize = 540f + power * 80f; wide.gravity = colH;
            var mid = Make("BeamMid", GachaVisualStyle.Beam, GachaVisualStyle.A(_beamAccent, 0.42f), new Vector2(0f, colY));
            mid.kind = 3; mid.life = 0.80f; mid.startSize = 230f; mid.endSize = 280f; mid.gravity = colH;
            var core = Make("BeamCore", GachaVisualStyle.Beam, GachaVisualStyle.A(GachaVisualStyle.CreamWhite, 0.64f), new Vector2(0f, colY));
            core.kind = 3; core.life = 0.74f; core.startSize = 84f; core.endSize = 104f; core.gravity = colH;

            // 光柱落点光晕与圆环。
            var glow = Make("BeamGlow", GachaVisualStyle.Disc, GachaVisualStyle.A(_beamMain, 0.42f), new Vector2(0f, burstY));
            glow.kind = 2; glow.life = 0.80f; glow.startSize = 300f; glow.endSize = 760f + power * 120f;
            var ring = Make("BeamRing", GachaVisualStyle.Ring, GachaVisualStyle.A(_beamAccent, 0.85f), new Vector2(0f, burstY));
            ring.kind = 1; ring.life = 0.62f; ring.delay = 0.40f; ring.startSize = 60f; ring.endSize = 560f + power * 160f;

            // 初始星屑。
            for (int i = 0; i < 12 + Mathf.RoundToInt(power * 6f + form * 4f); i++)
            {
                float x = Range(-220f, 220f), y = Range(-520f, -360f);
                SpawnRisingSpark(new Vector2(x, y), false);
            }
        }

        /// <summary>把任意卡片坐标换算成动效层局部坐标（用于从卡片位置爆破/庆祝）。</summary>
        public Vector2 LocalPoint(Transform target)
        {
            if (_layer == null || target == null) return Vector2.zero;
            var rt = target as RectTransform;
            Vector3 world = rt != null ? rt.TransformPoint(rt.rect.center) : target.position;
            Vector2 local = _layer.InverseTransformPoint(world);
            float w = _layer.rect.width > 1f ? _layer.rect.width : 1920f;
            float h = _layer.rect.height > 1f ? _layer.rect.height : 1080f;
            local.x = Mathf.Clamp(local.x, -w * 0.44f, w * 0.44f);
            local.y = Mathf.Clamp(local.y, -h * 0.38f, h * 0.38f);
            return local;
        }

        private float Range(float a, float b) { return Mathf.Lerp(a, b, (float)_random.NextDouble()); }

        private void Emit(RarityTier rarity, int dollTier, int mode, Vector2 origin)
        {
            if (_layer == null) return;
            if (_bits.Count > 260) return; // 百连错峰翻牌时兜底，避免瞬间叠太多图元。
            Color accent = GachaVisualStyle.Accent(rarity);
            Color formAccent = GachaVisualStyle.FormAccent(dollTier);
            Color formGlow = GachaVisualStyle.FormGlow(dollTier);
            float power = Mathf.Clamp01(((int)rarity - 2) / 4f); // 3★→0.25 … 6★→1
            float form = dollTier == 2 ? 1f : dollTier == 1 ? 0.5f : 0f;
            bool burst = mode == 0, celebrate = mode == 2;

            float flashStart = burst ? 170f : celebrate ? 130f : 90f;
            float flashEnd = burst ? 560f + power * 160f : celebrate ? 420f + power * 120f : 250f + power * 120f + form * 60f;
            var flash = Make("Flash", GachaVisualStyle.Disc, GachaVisualStyle.A(Color.Lerp(accent, GachaVisualStyle.Butter, 0.25f), burst ? 0.34f : 0.24f), origin);
            flash.kind = 2; flash.life = burst ? 0.36f : celebrate ? 0.28f : 0.2f; flash.startSize = flashStart; flash.endSize = flashEnd;

            int rings;
            if (burst) rings = Mathf.Clamp((int)rarity - 2, 1, 4) + (dollTier == 2 ? 1 : 0);
            else if (celebrate) rings = Mathf.Clamp((int)rarity - 3, 1, 3) + (dollTier == 2 ? 1 : 0);
            else rings = (rarity >= RarityTier.Legend5 ? 2 : (dollTier >= 1 ? 1 : 0)) + (dollTier == 2 ? 1 : 0);
            for (int i = 0; i < rings; i++)
            {
                Color ringColor = i == 0 ? accent : (dollTier >= 1 ? formGlow : GachaVisualStyle.Butter);
                var bit = Make("Shockwave", GachaVisualStyle.Ring, ringColor, origin);
                bit.kind = 1; bit.life = 0.4f + i * 0.07f + form * 0.05f;
                bit.startSize = burst ? 44f : 36f;
                bit.endSize = burst ? 600f + power * 120f + i * 90f + form * 60f : celebrate ? 420f + power * 120f + i * 70f : 150f + power * 120f + form * 60f + i * 50f;
            }

            // 星屑 + 彩纸条 + 花瓣：紫/粉/奶黄/薄荷/奶油。
            int count;
            if (burst) count = 20 + Mathf.Clamp((int)rarity - 3, 0, 3) * 5 + (dollTier >= 2 ? 8 : dollTier == 1 ? 4 : 0);
            else if (celebrate) count = 36 + Mathf.Clamp((int)rarity - 3, 0, 3) * 10 + (dollTier >= 1 ? 10 : 0);
            else count = 5 + Mathf.Clamp((int)rarity - 3, 0, 3) * 3 + (dollTier >= 2 ? 5 : dollTier == 1 ? 2 : 0);
            for (int i = 0; i < count; i++)
            {
                bool star = i % 3 != 1;
                Color tint;
                switch (i % 7)
                {
                    case 0: tint = accent; break;
                    case 1: tint = GachaVisualStyle.Peach; break;
                    case 2: tint = GachaVisualStyle.Butter; break;
                    case 3: tint = dollTier >= 1 ? formGlow : GachaVisualStyle.StrawberryLight; break;
                    case 4: tint = GachaVisualStyle.CreamWhite; break;
                    case 5: tint = accent; break;
                    default: tint = dollTier >= 2 ? GachaVisualStyle.Strawberry : GachaVisualStyle.Mint; break;
                }
                var bit = Make(star ? "StarDust" : "Confetti", star ? GachaVisualStyle.Star : GachaVisualStyle.Capsule, tint, origin);
                bit.kind = 0;
                float angle = Range(0f, Mathf.PI * 2f);
                float speed = burst ? Range(150f, 520f) : celebrate ? Range(110f, 420f) : Range(60f, 260f + form * 70f);
                bit.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed + Vector2.up * (burst ? 80f : 50f);
                bit.rotation = Range(0f, 360f); bit.spin = Range(-260f, 260f);
                bit.life = burst ? Range(0.45f, 0.85f) : celebrate ? Range(0.5f, 1.0f) : Range(0.3f, 0.55f);
                bit.drag = burst ? 1.6f : 1.9f;
                bit.gravity = star ? 140f : 260f;
                float scale = burst ? 1f : celebrate ? 0.9f : 0.65f;
                if (star) { float s = Range(9f, 17f) * scale; bit.image.rectTransform.sizeDelta = new Vector2(s, s); }
                else bit.image.rectTransform.sizeDelta = new Vector2(Range(5f, 8f) * scale, Range(10f, 16f) * scale);
            }

            // 花瓣雨：高星/高形态更密；庆祝时从屏幕顶部飘落。
            if (celebrate)
            {
                int petals = 10 + Mathf.Clamp((int)rarity - 3, 0, 3) * 4 + (dollTier >= 1 ? 6 : 0);
                PetalRain(petals);
            }
            else if (burst && (rarity >= RarityTier.Legend5 || dollTier >= 1))
            {
                PetalRain(6 + (dollTier >= 2 ? 4 : 2));
            }

            // 轻震：5★/6★ 最强；高形态略加强；2★ 形态单独也有轻微震感。
            float shakeTime = 0f, shakeStrength = 0f;
            if (burst)
            {
                if (rarity == RarityTier.Mythic6) { shakeTime = 0.22f; shakeStrength = 4.2f; }
                else if (rarity == RarityTier.Legend5) { shakeTime = 0.16f; shakeStrength = 2.8f; }
                else if (dollTier == 2) { shakeTime = 0.12f; shakeStrength = 2.0f; }
                else if (dollTier == 1) { shakeTime = 0.08f; shakeStrength = 1.3f; }
            }
            else if (celebrate)
            {
                if (rarity == RarityTier.Mythic6) { shakeTime = 0.14f; shakeStrength = 2.4f; }
                else if (rarity == RarityTier.Legend5) { shakeTime = 0.10f; shakeStrength = 1.7f; }
                else if (dollTier == 2) { shakeTime = 0.10f; shakeStrength = 1.5f; }
            }
            else
            {
                if (rarity == RarityTier.Mythic6) { shakeTime = 0.16f; shakeStrength = 3.0f; }
                else if (rarity == RarityTier.Legend5) { shakeTime = 0.10f; shakeStrength = 1.9f; }
                else if (dollTier == 2) { shakeTime = 0.08f; shakeStrength = 1.4f; }
            }
            if (shakeTime > 0f)
            {
                if (dollTier == 2) { shakeTime *= 1.15f; shakeStrength *= 1.15f; }
                else if (dollTier == 1) { shakeStrength *= 1.07f; }
                StartShake(shakeTime, shakeStrength);
            }
        }

        private void PetalRain(int count)
        {
            if (_layer == null) return;
            float w = _layer.rect.width > 1f ? _layer.rect.width : 1920f;
            Color[] colors =
            {
                GachaVisualStyle.StrawberryLight, GachaVisualStyle.PeachLight, GachaVisualStyle.CreamWhite,
                GachaVisualStyle.Butter, GachaVisualStyle.PinkMid
            };
            for (int i = 0; i < count; i++)
            {
                Color c = colors[i % colors.Length];
                var bit = Make("Petal", GachaVisualStyle.Petal, GachaVisualStyle.A(c, 0.95f), new Vector2(Range(-w * 0.48f, w * 0.48f), Range(520f, 620f)));
                bit.kind = 4;
                bit.velocity = new Vector2(Range(-70f, 70f), -Range(110f, 210f));
                bit.gravity = 26f; bit.drag = 0.35f; bit.sway = Range(0f, 6.28f);
                bit.spin = Range(-170f, 170f); bit.rotation = Range(0f, 360f);
                bit.life = Range(2.3f, 3.6f);
                float s = Range(11f, 20f);
                bit.image.rectTransform.sizeDelta = new Vector2(s * 0.62f, s);
            }
        }

        private void SpawnRisingSpark(Vector2 pos, bool extra)
        {
            Color c = extra ? GachaVisualStyle.Butter : (_random.NextDouble() < 0.5 ? _beamMain : GachaVisualStyle.CreamWhite);
            var bit = Make("BeamSpark", GachaVisualStyle.Star, GachaVisualStyle.A(c, 0.95f), pos);
            bit.kind = 0;
            bit.velocity = new Vector2(Range(-34f, 34f), Range(380f, 640f));
            bit.spin = Range(-180f, 180f);
            bit.life = Range(0.45f, 0.78f);
            bit.drag = 0.4f; bit.gravity = 0f;
            float s = Range(8f, 17f);
            bit.image.rectTransform.sizeDelta = new Vector2(s, s);
        }

        private void StartShake(float time, float strength)
        {
            if (time >= _shakeTime) { _shakeTime = time; _shakeTotal = time; _shakeStrength = strength; }
        }

        private Bit Make(string name, Sprite sprite, Color color, Vector2 origin)
        {
            var image = GalleryUI.Node(_layer, name).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.type = Image.Type.Simple; image.color = color; image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f, .5f);
            image.rectTransform.anchoredPosition = origin;
            image.rectTransform.sizeDelta = Vector2.one * 40f;
            var bit = new Bit { image = image, color = color, origin = origin };
            _bits.Add(bit);
            return bit;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            // 光柱期间的上升星屑持续发射。
            if (_beamTime > 0f && _layer != null)
            {
                _beamTime = Mathf.Max(0f, _beamTime - dt);
                _beamEmitTimer -= dt;
                while (_beamEmitTimer <= 0f && _beamTime > 0.10f)
                {
                    _beamEmitTimer += 0.038f;
                    SpawnRisingSpark(new Vector2(Range(-190f, 190f), Range(-520f, -400f)), _random.NextDouble() < 0.25);
                    if (_bits.Count > 260) break;
                }
            }
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var bit = _bits[i];
                bit.age += dt;
                if (bit.image == null || (bit.age >= bit.delay + bit.life)) { if (bit.image != null) Destroy(bit.image.gameObject); _bits.RemoveAt(i); continue; }
                if (bit.age < bit.delay) { var pre = bit.color; pre.a = 0f; bit.image.color = pre; continue; }
                float t = Mathf.Clamp01((bit.age - bit.delay) / bit.life);
                if (bit.kind == 1 || bit.kind == 2)
                {
                    float size = Mathf.Lerp(bit.startSize, bit.endSize, 1f - Mathf.Pow(1f - t, 2f));
                    bit.image.rectTransform.sizeDelta = Vector2.one * size;
                }
                else if (bit.kind == 3)
                {
                    // 光柱：先快速亮起、中段保持、尾段淡出；宽度由窄到宽。
                    float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.16f));
                    float fall = 1f - Mathf.SmoothStep(0.48f, 1f, t);
                    float alpha = rise * fall;
                    float width = Mathf.Lerp(bit.startSize, bit.endSize, 1f - Mathf.Pow(1f - t, 2f));
                    bit.image.rectTransform.sizeDelta = new Vector2(width, bit.gravity);
                    Color col = bit.color; col.a *= alpha; bit.image.color = col;
                    continue;
                }
                else if (bit.kind == 4)
                {
                    // 花瓣：下落 + 左右摇曳 + 自转。
                    bit.velocity.x += Mathf.Sin(bit.age * 2.6f + bit.sway) * 52f * dt;
                    bit.velocity += Vector2.down * (bit.gravity * dt);
                    bit.velocity *= Mathf.Max(0f, 1f - bit.drag * dt);
                    bit.image.rectTransform.anchoredPosition += bit.velocity * dt;
                    bit.image.rectTransform.Rotate(0, 0, bit.spin * dt);
                }
                else
                {
                    bit.velocity += Vector2.down * (bit.gravity * dt);
                    bit.velocity *= Mathf.Max(0f, 1f - bit.drag * dt);
                    bit.image.rectTransform.anchoredPosition += bit.velocity * dt;
                    bit.image.rectTransform.Rotate(0, 0, bit.spin * dt);
                }
                Color color = bit.color;
                float fade = bit.kind == 0 ? 1f - t * t : bit.kind == 4 ? Mathf.Clamp01((1f - t) * 2.2f) : (bit.kind == 2 ? (1f - t) * (1f - t) : (1f - t) * 0.75f);
                color.a *= fade;
                bit.image.color = color;
            }
            if (_shakeTime > 0 && _shakeRoot != null)
            {
                _shakeTime = Mathf.Max(0, _shakeTime - dt);
                float k = _shakeTotal > 0 ? Mathf.Pow(_shakeTime / _shakeTotal, 1.5f) : 0f;
                _shakeRoot.anchoredPosition = new Vector2(Mathf.Sin(_shakeTime * 113f), Mathf.Cos(_shakeTime * 97f)) * (_shakeStrength * k);
                if (_shakeTime <= 0f) _shakeRoot.anchoredPosition = Vector2.zero;
            }
        }

        public void Clear()
        {
            foreach (var bit in _bits) if (bit.image != null) Destroy(bit.image.gameObject);
            _bits.Clear(); _shakeTime = 0; _shakeTotal = 0;
            _beamTime = 0f; _beamEmitTimer = 0f;
            if (_shakeRoot != null) _shakeRoot.anchoredPosition = Vector2.zero;
        }

        private void OnDisable() { Clear(); }
    }
}
