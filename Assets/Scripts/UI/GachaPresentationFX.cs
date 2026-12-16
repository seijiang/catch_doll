using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 短促的暖光/黄铜粒子反馈：爆娃冲击波、出货柔光、翻牌星屑。只显示，不参与结算，也不消耗抽卡随机序列。
    /// 色板收敛为星级色 + 黄铜/奶油/酒红，去掉糖果霓虹彩虹。
    /// </summary>
    public class GachaPresentationFX : MonoBehaviour
    {
        private sealed class Bit
        {
            public Image image;
            public Vector2 velocity;
            public Color color;
            public float age, life, rotation, endSize, startSize, spin, drag;
            public int kind; // 0 粒子 / 1 圆环 / 2 柔光
        }
        private readonly List<Bit> _bits = new List<Bit>();
        private readonly System.Random _random = new System.Random(3917);
        private RectTransform _layer, _shakeRoot;
        private float _shakeTime, _shakeTotal, _shakeStrength;

        public void Initialize(RectTransform root)
        {
            _shakeRoot = root;
            _layer = GalleryUI.Node(root, "BurstFeedback"); GalleryUI.Stretch(_layer);
        }

        /// <summary>爆娃拆启：大冲击波 + 黄铜粒子。</summary>
        public void Burst(RarityTier rarity) { Emit(rarity, 0, 0); }
        public void Burst(RarityTier rarity, int dollTier) { Emit(rarity, Mathf.Clamp(dollTier, 0, 2), 0); }
        /// <summary>5★/6★ 或稀有形态出货横幅：中等柔光与轻震。</summary>
        public void Celebrate(RarityTier rarity) { Emit(rarity, 0, 2); }
        public void Celebrate(RarityTier rarity, int dollTier) { Emit(rarity, Mathf.Clamp(dollTier, 0, 2), 2); }
        /// <summary>单张翻牌落定：按星级 + 形态给一小簇星屑/光环；5★/6★ 与高形态附带轻震。</summary>
        public void Reveal(RarityTier rarity, int dollTier) { Emit(rarity, Mathf.Clamp(dollTier, 0, 2), 1); }

        private float Range(float a, float b) { return Mathf.Lerp(a, b, (float)_random.NextDouble()); }

        private void Emit(RarityTier rarity, int dollTier, int mode)
        {
            if (_layer == null) return;
            if (_bits.Count > 160) return; // 百连错峰翻牌时兜底，避免瞬间叠太多图元。
            Color accent = GachaVisualStyle.Accent(rarity);
            Color formAccent = GachaVisualStyle.FormAccent(dollTier);
            float power = Mathf.Clamp01(((int)rarity - 2) / 4f); // 3★→0.25 … 6★→1
            float form = dollTier == 2 ? 1f : dollTier == 1 ? 0.5f : 0f;
            bool burst = mode == 0, celebrate = mode == 2;

            // 柔光先铺底，圆环随后扩散，粒子最上层飞出。
            float flashStart = burst ? 180f : celebrate ? 140f : 100f;
            float flashEnd = burst ? 560f + power * 160f : celebrate ? 400f + power * 120f : 260f + power * 120f + form * 60f;
            var flash = Make("Flash", GachaVisualStyle.Disc, new Color(accent.r, accent.g, accent.b, burst ? 0.36f : 0.26f));
            flash.kind = 2; flash.life = burst ? 0.36f : celebrate ? 0.26f : 0.2f; flash.startSize = flashStart; flash.endSize = flashEnd;

            int rings;
            if (burst) rings = Mathf.Clamp((int)rarity - 2, 1, 4) + (dollTier == 2 ? 1 : 0);
            else if (celebrate) rings = Mathf.Clamp((int)rarity - 3, 1, 3) + (dollTier == 2 ? 1 : 0);
            else rings = (rarity >= RarityTier.Legend5 ? 2 : (dollTier >= 1 ? 1 : 0)) + (dollTier == 2 ? 1 : 0);
            for (int i = 0; i < rings; i++)
            {
                Color ringColor = i == 0 ? accent : (dollTier >= 1 ? GachaVisualStyle.FormGlow(dollTier) : GachaVisualStyle.BrassBright);
                var bit = Make("Shockwave", GachaVisualStyle.Ring, ringColor);
                bit.kind = 1; bit.life = 0.4f + i * 0.07f + form * 0.05f;
                bit.startSize = burst ? 44f : 36f;
                bit.endSize = burst ? 640f + power * 120f + i * 90f + form * 60f : celebrate ? 420f + power * 120f + i * 70f : 150f + power * 120f + form * 60f + i * 50f;
            }

            int count;
            if (burst) count = 24 + Mathf.Clamp((int)rarity - 3, 0, 3) * 6 + (dollTier >= 2 ? 8 : dollTier == 1 ? 4 : 0);
            else if (celebrate) count = 14 + Mathf.Clamp((int)rarity - 3, 0, 3) * 3 + (dollTier >= 1 ? 4 : 0);
            else count = 6 + Mathf.Clamp((int)rarity - 3, 0, 3) * 3 + (dollTier >= 2 ? 5 : dollTier == 1 ? 2 : 0);
            for (int i = 0; i < count; i++)
            {
                Color tint;
                switch (i % 6)
                {
                    case 0: tint = accent; break;
                    case 1: tint = GachaVisualStyle.BrassBright; break;
                    case 2: tint = GachaVisualStyle.Cream; break;
                    case 3: tint = dollTier >= 1 ? formAccent : GachaVisualStyle.BloodRed; break;
                    case 4: tint = accent; break;
                    default: tint = dollTier >= 2 ? GachaVisualStyle.Wine : GachaVisualStyle.Brass; break;
                }
                if (i < count / 2) tint = i % 2 == 0 ? accent : (dollTier >= 1 ? GachaVisualStyle.FormGlow(dollTier) : GachaVisualStyle.BrassBright);
                var bit = Make("Confetti", GachaVisualStyle.Capsule, tint);
                bit.kind = 0;
                float angle = Range(0f, Mathf.PI * 2f);
                float speed = burst ? Range(180f, 620f) : celebrate ? Range(130f, 400f) : Range(70f, 300f + form * 80f);
                bit.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed + Vector2.up * (burst ? 90f : 50f);
                bit.rotation = Range(-300f, 300f); bit.spin = Range(-420f, 420f);
                bit.life = burst ? Range(0.45f, 0.9f) : celebrate ? Range(0.4f, 0.75f) : Range(0.3f, 0.55f);
                bit.drag = burst ? 1.6f : 1.9f;
                float scale = burst ? 1f : celebrate ? 0.8f : 0.62f;
                bit.image.rectTransform.sizeDelta = new Vector2(Range(4f, 7f) * scale, Range(9f, 16f) * scale);
            }

            // 轻震：5★/6★ 翻牌带轻震，6★ 最强；高形态略加强；2★ 形态单独也有轻微震感。
            float shakeTime = 0f, shakeStrength = 0f;
            if (burst)
            {
                if (rarity == RarityTier.Mythic6) { shakeTime = 0.22f; shakeStrength = 4.4f; }
                else if (rarity == RarityTier.Legend5) { shakeTime = 0.16f; shakeStrength = 3.0f; }
                else if (dollTier == 2) { shakeTime = 0.12f; shakeStrength = 2.2f; }
                else if (dollTier == 1) { shakeTime = 0.08f; shakeStrength = 1.4f; }
            }
            else if (celebrate)
            {
                if (rarity == RarityTier.Mythic6) { shakeTime = 0.14f; shakeStrength = 2.6f; }
                else if (rarity == RarityTier.Legend5) { shakeTime = 0.10f; shakeStrength = 1.8f; }
                else if (dollTier == 2) { shakeTime = 0.10f; shakeStrength = 1.6f; }
            }
            else
            {
                if (rarity == RarityTier.Mythic6) { shakeTime = 0.18f; shakeStrength = 3.4f; }
                else if (rarity == RarityTier.Legend5) { shakeTime = 0.11f; shakeStrength = 2.1f; }
                else if (dollTier == 2) { shakeTime = 0.09f; shakeStrength = 1.6f; }
            }
            if (shakeTime > 0f)
            {
                if (dollTier == 2) { shakeTime *= 1.15f; shakeStrength *= 1.15f; }
                else if (dollTier == 1) { shakeStrength *= 1.07f; }
                StartShake(shakeTime, shakeStrength);
            }
        }

        private void StartShake(float time, float strength)
        {
            if (time >= _shakeTime) { _shakeTime = time; _shakeTotal = time; _shakeStrength = strength; }
        }

        private Bit Make(string name, Sprite sprite, Color color)
        {
            var image = GalleryUI.Node(_layer, name).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.type = Image.Type.Simple; image.color = color; image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f, .5f);
            image.rectTransform.anchoredPosition = new Vector2(0, 20);
            image.rectTransform.sizeDelta = Vector2.one * 40f;
            var bit = new Bit { image = image, color = color };
            _bits.Add(bit);
            return bit;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var bit = _bits[i]; bit.age += dt;
                if (bit.image == null || bit.age >= bit.life) { if (bit.image != null) Destroy(bit.image.gameObject); _bits.RemoveAt(i); continue; }
                float t = Mathf.Clamp01(bit.age / bit.life);
                if (bit.kind == 1 || bit.kind == 2)
                {
                    float size = Mathf.Lerp(bit.startSize, bit.endSize, 1f - Mathf.Pow(1f - t, 2f));
                    bit.image.rectTransform.sizeDelta = Vector2.one * size;
                }
                else
                {
                    bit.velocity += Vector2.down * (430f * dt);
                    bit.velocity *= Mathf.Max(0f, 1f - bit.drag * dt);
                    bit.image.rectTransform.anchoredPosition += bit.velocity * dt;
                    bit.image.rectTransform.Rotate(0, 0, bit.spin * dt);
                }
                Color color = bit.color;
                float fade = bit.kind == 0 ? 1f - t * t : (bit.kind == 2 ? (1f - t) * (1f - t) : (1f - t) * 0.75f);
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
            if (_shakeRoot != null) _shakeRoot.anchoredPosition = Vector2.zero;
        }
        private void OnDisable() { Clear(); }
    }
}
