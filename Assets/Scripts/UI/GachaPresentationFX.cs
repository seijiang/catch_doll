using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>短促的糖果霓虹爆娃冲击波、柔光和彩屑。只显示，不参与结算，也不消耗抽卡随机序列。</summary>
    public class GachaPresentationFX : MonoBehaviour
    {
        private sealed class Bit
        {
            public Image image;
            public Vector2 velocity;
            public Color color;
            public float age, life, rotation, endSize, startSize, spin, drag;
            public int kind; // 0 彩屑 / 1 圆环 / 2 柔光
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
        public void Burst(RarityTier rarity) { Emit(rarity, true); }
        public void Celebrate(RarityTier rarity) { Emit(rarity, false); }
        private float Range(float a, float b) { return Mathf.Lerp(a, b, (float)_random.NextDouble()); }

        private void Emit(RarityTier rarity, bool burst)
        {
            if (_layer == null) return;
            Color accent = GachaVisualStyle.Accent(rarity);
            float power = Mathf.Clamp01(((int)rarity - 2) / 4f); // 3★→0.25 … 6★→1
            // 柔光先铺底，圆环随后扩散，彩屑最上层飞出。
            var flash = Make("Flash", GachaVisualStyle.Disc, new Color(accent.r, accent.g, accent.b, 0.42f));
            flash.kind = 2; flash.life = burst ? 0.36f : 0.24f; flash.startSize = burst ? 180f : 120f; flash.endSize = (burst ? 560f : 360f) + power * 160f;
            int rings = burst ? Mathf.Clamp((int)rarity - 3, 1, 3) : 1;
            for (int i = 0; i < rings; i++)
            {
                var bit = Make("Shockwave", GachaVisualStyle.Ring, accent);
                bit.kind = 1; bit.life = 0.46f + i * 0.08f; bit.startSize = 40f; bit.endSize = (burst ? 700f : 460f) + i * 110f;
            }
            int count = burst ? ((int)rarity >= 5 ? 40 : 24) : 16;
            for (int i = 0; i < count; i++)
            {
                Color tint;
                switch (i % 6)
                {
                    case 0: tint = accent; break;
                    case 1: tint = GachaVisualStyle.Gold; break;
                    case 2: tint = GalleryUI.Pink; break;
                    case 3: tint = GalleryUI.Cyan; break;
                    case 4: tint = accent; break;
                    default: tint = new Color(1f, 0.98f, 0.92f, 1f); break;
                }
                if (i < count / 2) tint = accent;
                var bit = Make("Confetti", GachaVisualStyle.Capsule, tint);
                bit.kind = 0;
                float angle = Range(0f, Mathf.PI * 2f), speed = Range(170f, burst ? 640f : 330f);
                bit.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed + Vector2.up * 80f;
                bit.rotation = Range(-300f, 300f); bit.spin = Range(-460f, 460f); bit.life = Range(0.45f, 0.9f);
                bit.drag = 1.6f;
                bit.image.rectTransform.sizeDelta = new Vector2(Range(4f, 7f), Range(9f, 16f));
            }
            if (burst && rarity >= RarityTier.Legend5) { StartShake(rarity == RarityTier.Mythic6 ? 0.22f : 0.16f, rarity == RarityTier.Mythic6 ? 4.5f : 3f); }
            else if (!burst && rarity >= RarityTier.Legend5) { StartShake(rarity == RarityTier.Mythic6 ? 0.14f : 0.10f, rarity == RarityTier.Mythic6 ? 2.6f : 1.8f); }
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
                if (bit.kind == 1)
                {
                    float size = Mathf.Lerp(bit.startSize, bit.endSize, 1f - Mathf.Pow(1f - t, 2f));
                    bit.image.rectTransform.sizeDelta = Vector2.one * size;
                }
                else if (bit.kind == 2)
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
