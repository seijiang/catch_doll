using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>短促的网页式爆娃冲击波和彩屑。只显示，不参与结算，也不消耗抽卡随机序列。</summary>
    public class GachaPresentationFX : MonoBehaviour
    {
        private sealed class Bit
        {
            public Image image;
            public Vector2 velocity;
            public Color color;
            public float age, life, rotation, endSize;
            public bool ring;
        }
        private readonly List<Bit> _bits = new List<Bit>();
        private readonly System.Random _random = new System.Random(3917);
        private RectTransform _layer, _shakeRoot;
        private float _shakeTime, _shakeStrength;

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
            int rings = burst ? Mathf.Clamp((int)rarity - 3, 1, 3) : 1;
            for (int i = 0; i < rings; i++)
            {
                var bit = Make("Shockwave", GachaVisualStyle.Ring, accent);
                bit.ring = true; bit.life = .55f + i * .09f; bit.endSize = (burst ? 720 : 470) + i * 100;
                bit.image.rectTransform.sizeDelta = Vector2.one * 40;
            }
            int count = burst ? ((int)rarity >= 5 ? 36 : 22) : 10;
            for (int i = 0; i < count; i++)
            {
                var bit = Make("Confetti", null, i % 4 == 0 ? Color.white : accent);
                float angle = Range(0, Mathf.PI * 2), speed = Range(160, burst ? 610 : 320);
                bit.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed + Vector2.up * 70;
                bit.rotation = Range(-270, 270); bit.life = Range(.45f, .9f);
                bit.image.rectTransform.sizeDelta = new Vector2(Range(3, 7), Range(8, 15));
            }
            if (burst && rarity >= RarityTier.Legend5) { _shakeTime = .22f; _shakeStrength = rarity == RarityTier.Mythic6 ? 4 : 2; }
        }
        private Bit Make(string name, Sprite sprite, Color color)
        {
            var image = GalleryUI.Panel(_layer, name, color); image.sprite = sprite; image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f, .5f);
            image.rectTransform.anchoredPosition = new Vector2(0, 35);
            var bit = new Bit { image = image, color = color }; _bits.Add(bit); return bit;
        }
        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var bit = _bits[i]; bit.age += dt;
                if (bit.image == null || bit.age >= bit.life) { if (bit.image != null) Destroy(bit.image.gameObject); _bits.RemoveAt(i); continue; }
                float t = bit.age / bit.life;
                if (bit.ring) bit.image.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(40, bit.endSize, 1 - Mathf.Pow(1 - t, 2));
                else
                {
                    bit.velocity += Vector2.down * (420 * dt);
                    bit.image.rectTransform.anchoredPosition += bit.velocity * dt;
                    bit.image.rectTransform.Rotate(0, 0, bit.rotation * dt);
                }
                Color color = bit.color; color.a *= (1 - t) * (bit.ring ? .6f : 1); bit.image.color = color;
            }
            if (_shakeTime > 0 && _shakeRoot != null)
            {
                _shakeTime = Mathf.Max(0, _shakeTime - dt);
                _shakeRoot.anchoredPosition = new Vector2(Mathf.Sin(_shakeTime * 113), Mathf.Cos(_shakeTime * 97)) * (_shakeStrength * _shakeTime / .22f);
                if (_shakeTime == 0) _shakeRoot.anchoredPosition = Vector2.zero;
            }
        }
        public void Clear()
        {
            foreach (var bit in _bits) if (bit.image != null) Destroy(bit.image.gameObject);
            _bits.Clear(); _shakeTime = 0;
            if (_shakeRoot != null) _shakeRoot.anchoredPosition = Vector2.zero;
        }
        private void OnDisable() { Clear(); }
    }
}
