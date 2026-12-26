using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CatchDoll.UI
{
    /// <summary>标题、仓库与卡片共用的游园会插画。</summary>
    internal static class FairgroundArt
    {
        static readonly Dictionary<string, Sprite> art = new();
        static readonly string[] goods = { "Upgrade_clawSize", "Upgrade_valueMult", "Upgrade_clawGrip", "Upgrade_luck",
            "Upgrade_clawSpeed", "Upgrade_critSell", "Consumable_fever_charm", "Consumable_gold_bless" };

        public static Sprite Load(string id)
        {
            if (!art.TryGetValue(id, out var sprite) || !sprite)
                art[id] = sprite = Resources.Load<Sprite>("FairgroundUI/" + id);
            return sprite;
        }

        public static Sprite Goods(string id)
        {
            if (art.TryGetValue(id, out var sprite) && sprite) return sprite;
            var sheet = Resources.Load<Texture2D>("FairgroundUI/Shop");
            int i = System.Array.IndexOf(goods, id);
            if (!sheet || i < 0) return GachaVisualStyle.BoxIcon;
            var cell = new Rect(i % 4 * 256, (1 - i / 4) * 256, 256, 256);
            sprite = Sprite.Create(sheet, cell, Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
            sprite.name = id;
            return art[id] = sprite;
        }

        public static Image Sky(Transform parent, float opacity)
        {
            var sky = GalleryUI.ArtLayer(parent, "Sky", Load("Sky"), GalleryUI.A(Color.white, opacity), 0, 0, 1, 1);
            var aspect = sky.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = 16f / 9f;
            return sky;
        }

        public static void Crest(Transform parent)
        {
            var pin = GalleryUI.ArtLayer(parent,"RabbitPin",GachaVisualStyle.PlushDollIcon,Color.white,.435f,.882f,.565f,1.058f);
            pin.preserveAspect=true;
            pin.rectTransform.localRotation = Quaternion.Euler(0,0,9);
        }
    }

    /// <summary>吊绳锚在画面上缘，摆角只作用于插画。暂停物理时按真实时间播放。</summary>
    internal sealed class FairgroundSway : MonoBehaviour
    {
        RectTransform hook;
        void Awake() { hook = (RectTransform) transform; }
        void Update()
        {
            float beat = CandyMotion.Reduced ? 0 : Time.unscaledTime * 1.46f;
            hook.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(beat) * 2.7f);
            hook.anchoredPosition = new Vector2(0, -12f + Mathf.Sin(2f * beat) * 9f);
        }
    }
}
