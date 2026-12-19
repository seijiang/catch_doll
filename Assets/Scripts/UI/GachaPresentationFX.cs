using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 可爱简约·奶油草莓的抽卡动效层（v2 美术升级）：开启光柱（beam ~0.70s）、爆娃冲击波与星芒、
    /// 出货大时刻（放射星芒/星徽/多圈光环/金币/星屑雨/花瓣雨/流光速度线）、翻牌星屑/光环与轻震；
    /// 结算金额旁的星辉金币。只负责显示，不参与结算，也不消耗抽卡随机序列。
    /// 所有强度/颜色/圆环/粒子/花瓣/轻震只按星级（3★–6★）决定；dollTier 参数仅为兼容保留并忽略。
    /// 性能：Image 对象池复用（不逐粒子 Destroy），活动图元上限 320，超限直接跳过新粒子；全部 unscaled 时间。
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
            public int kind; // 0 星屑/彩纸 / 1 圆环 / 2 柔光 / 3 光柱 / 4 花瓣 / 5 星芒 / 6 流光 / 7 金币 / 8 星徽
        }

        /// <summary>开启光柱时长（秒，真实时间）；十连/百连在它结束后开始卡片飞入。</summary>
        public const float BeamDuration = 0.70f;
        /// <summary>活动粒子硬上限：任何时刻最多 320 个活动图元（池化复用，超出不生成）。</summary>
        public const int MaxBits = 320;

        private readonly List<Bit> _bits = new List<Bit>();
        private readonly Stack<Image> _pool = new Stack<Image>();
        private readonly System.Random _random = new System.Random(3917);
        private RectTransform _layer, _shakeRoot;
        private float _shakeTime, _shakeTotal, _shakeStrength;
        private float _beamTime, _beamEmitTimer;
        private Color _beamMain = Color.white, _beamAccent = Color.white;
        /// <summary>单抽短光柱（0.36s，由 GachaStageUI 按批大小设置）；false=十连/百连 0.70s。</summary>
        public bool ShortBeam;

        /// <summary>当前活动图元数（诊断/验收用）。</summary>
        public int ActiveBitCount { get { return _bits.Count; } }
        /// <summary>池中待复用图元数（诊断/验收用）。</summary>
        public int PooledBitCount { get { return _pool.Count; } }

        public void Initialize(RectTransform root)
        {
            _shakeRoot = root;
            _layer = GalleryUI.Node(root, "BurstFeedback"); GalleryUI.Stretch(_layer);
        }

        /// <summary>爆娃拆启：大冲击波 + 星芒 + 星屑彩纸（只按星级；dollTier 兼容保留、忽略）。</summary>
        public void Burst(RarityTier rarity) { Emit(rarity, 0, new Vector2(0f, 20f)); }
        public void Burst(RarityTier rarity, int dollTier) { Emit(rarity, 0, new Vector2(0f, 20f)); }

        /// <summary>稀有出货大时刻（5★/6★）：放射星芒 + 星徽 + 多圈光环 + 金币 + 星屑雨/花瓣雨 + 速度线 + 轻震（默认从屏幕中部散开）。</summary>
        public void Celebrate(RarityTier rarity) { Emit(rarity, 2, new Vector2(0f, 20f)); }
        public void Celebrate(RarityTier rarity, int dollTier) { Emit(rarity, 2, new Vector2(0f, 20f)); }
        /// <summary>在指定舞台坐标（卡片位置）庆祝。</summary>
        public void Celebrate(RarityTier rarity, int dollTier, Vector2 origin) { Emit(rarity, 2, origin); }

        /// <summary>单张翻牌落定：只按星级给星屑/光环/星芒；5★/6★ 附带轻震与星徽（形态不再加成）。</summary>
        public void Reveal(RarityTier rarity, int dollTier) { Emit(rarity, 1, new Vector2(0f, 20f)); }
        /// <summary>在指定舞台坐标（卡片位置）翻牌爆破。</summary>
        public void Reveal(RarityTier rarity, int dollTier, Vector2 origin) { Emit(rarity, 1, origin); }

        /// <summary>结算金额出现时的星辉/金币喷涌（从金额位置向上散开；crit 时金币更多更亮）。</summary>
        public void MoneyBurst(Vector2 origin, int count, bool crit)
        {
            if (_layer == null) return;
            int n = Mathf.Clamp(count, 2, 18);
            for (int i = 0; i < n; i++)
            {
                if (i % 3 == 0)
                {
                    var star = Make("MoneyStar", GachaVisualStyle.Star, GachaVisualStyle.A(i % 2 == 0 ? GachaVisualStyle.Butter : GachaVisualStyle.StrawberryLight, 0.95f), origin + new Vector2(Range(-36f, 36f), Range(-8f, 12f)));
                    if (star == null) break;
                    star.kind = 0;
                    star.velocity = new Vector2(Range(-90f, 90f), Range(150f, 300f) * (crit ? 1.15f : 1f));
                    star.spin = Range(-220f, 220f); star.rotation = Range(0f, 360f);
                    star.life = Range(0.45f, 0.75f); star.drag = 1.4f; star.gravity = 190f;
                    float s = Range(10f, 18f); star.image.rectTransform.sizeDelta = new Vector2(s, s);
                }
                else
                {
                    var coin = Make("MoneyCoin", GachaVisualStyle.Coin, Color.white, origin + new Vector2(Range(-28f, 28f), Range(-6f, 10f)));
                    if (coin == null) break;
                    coin.kind = 7;
                    coin.velocity = new Vector2(Range(-110f, 110f), Range(170f, 340f) * (crit ? 1.12f : 1f));
                    coin.spin = Range(-320f, 320f); coin.rotation = Range(-20f, 20f);
                    coin.life = Range(0.50f, 0.85f); coin.drag = 1.2f; coin.gravity = 330f;
                    float s = Range(22f, 34f) * (crit ? 1.12f : 1f); coin.image.rectTransform.sizeDelta = new Vector2(s, s);
                }
            }
        }

        /// <summary>结算金币飞向顶栏资金：从结算金额出发沿弧线飞向 to（屏幕位置），到达前缩小淡出。</summary>
        public void MoneyFly(Vector2 from, Vector2 to, int count, bool crit)
        {
            if (_layer == null) return;
            int n = Mathf.Clamp(count, 1, 10);
            for (int i = 0; i < n; i++)
            {
                var coin = Make("FlyCoin", GachaVisualStyle.Coin, Color.white, from + new Vector2(Range(-22f, 22f), Range(-8f, 10f)));
                if (coin == null) break;
                coin.kind = 9;
                coin.velocity = new Vector2(to.x - coin.origin.x + Range(-26f, 26f), to.y - coin.origin.y + Range(-14f, 14f));
                coin.life = Range(0.50f, 0.76f);
                coin.rotation = Range(-20f, 20f); coin.spin = Range(-280f, 280f);
                coin.sway = Range(0f, 6.28f);
                float s = Range(20f, 30f) * (crit ? 1.12f : 1f);
                coin.image.rectTransform.sizeDelta = new Vector2(s, s);
            }
        }

        /// <summary>十连/百连进入结果前：中心竖向光柱 + 光晕 + 星芒 + 星徽 + 上升星屑（约 0.70s），随后卡片从中心飞入；只按星级。</summary>
        /// <summary>拆封→翻牌前的光柱/爆发时长：按本批最高星级分层（N 最短、R 略长、SSR 金更长、UR 彩虹最久）；单抽再快一档。</summary>
        public static float OpenDuration(RarityTier rarity, bool shortBeam)
        {
            float d;
            switch (rarity)
            {
                case RarityTier.Mythic6: d = 0.90f; break;
                case RarityTier.Legend5: d = 0.72f; break;
                case RarityTier.Epic4: d = 0.54f; break;
                default: d = 0.36f; break;
            }
            return shortBeam ? d * 0.62f : d;
        }
        public void PlayBeam(RarityTier rarity, int dollTier)
        {
            if (_layer == null) return;
            // 光柱时长/强度按最高品质分档（参考 ani.linxy.dev：N 无光环快闪、R 轻紫、SSR 金+rays、UR 彩虹+金）：3★ .36s / 4★ .54s / 5★ .72s / 6★ .90s（单抽 ×0.62）。
            float dur = OpenDuration(rarity, ShortBeam);
            float k = dur / BeamDuration;
            float power = Mathf.Clamp01(((int)rarity - 2) / 4f); // 3★→0.25 … 6★→1
            int tier = (int)rarity;
            Color accent = GachaVisualStyle.Accent(rarity);
            Color gold = new Color(1f, 0.82f, 0.42f, 1f);
            bool three = rarity == RarityTier.Rare3, four = rarity == RarityTier.Epic4, five = rarity == RarityTier.Legend5, six = rarity == RarityTier.Mythic6;
            // 配色：5★ 金 / 6★ 红金+彩虹 / 4★ 紫 / 3★ 星色淡；浅粉底上靠「分层强度 + 层数」区分档位。
            Color main = six ? Color.Lerp(GachaVisualStyle.Strawberry, gold, 0.55f) : (five ? gold : Color.Lerp(accent, GachaVisualStyle.StrawberryDeep, four ? 0.30f : 0.16f));
            Color band = six ? Color.Lerp(GachaVisualStyle.StrawberryLight, gold, 0.50f) : (five ? GachaVisualStyle.Butter : (four ? GachaVisualStyle.StrawberryLight : Color.Lerp(GachaVisualStyle.StrawberryLight, accent, 0.45f)));
            Color pink = new Color(1f, 0.62f, 0.83f, 1f), mint = new Color(0.48f, 0.94f, 0.80f, 1f), sky = new Color(0.52f, 0.78f, 1f, 1f);
            _beamMain = main; _beamAccent = band;
            _beamTime = dur; _beamEmitTimer = 0f;

            float burstY = 46f;
            float colH = 990f; // ≥ 屏高 90%（1080*0.917），竖向贯通
            float colY = burstY - colH * 0.5f + 40f;

            // 1) 局部径向压暗：3★ 不压（轻快白光）；4★ 极轻紫；5★ 金 0.30；6★ 0.34。
            float dimA = six ? 0.34f : (five ? 0.30f : (four ? 0.12f : 0f));
            if (dimA > 0f)
            {
                var dim = Make("BeamDim", GachaVisualStyle.Disc, GachaVisualStyle.A(GachaVisualStyle.MaskWarm, dimA), Vector2.zero);
                if (dim != null)
                {
                    dim.kind = 10; dim.life = 0.94f * k; dim.gravity = 0.62f;
                    float side = Mathf.Max(_layer.rect.width > 1f ? _layer.rect.width : 1920f, _layer.rect.height > 1f ? _layer.rect.height : 1080f) * 1.85f;
                    dim.image.rectTransform.sizeDelta = new Vector2(side, side);
                    dim.image.transform.SetAsFirstSibling();
                }
            }

            // 2) 竖向光柱：N 细光束 3 层；R 4 层窄；SSR 4 层金；UR 4 层更宽 + 2 层彩虹。
            if (three)
            {
                SpawnBeamLayer("BeamMid", GachaVisualStyle.A(band, 0.78f), 250f, 290f, colH, 0.66f * k, colY);
                SpawnBeamLayer("BeamCore", Color.white, 110f, 130f, colH, 0.62f * k, colY);
                SpawnBeamLayer("BeamCore2", Color.white, 40f, 52f, colH, 0.58f * k, colY);
            }
            else
            {
                float wMul = six ? 1.08f : (four ? 0.72f : 1f);
                SpawnBeamLayer("BeamWide", GachaVisualStyle.A(main, six ? 0.82f : (four ? 0.55f : 0.74f)), 900f * wMul, 1000f * wMul, colH, 0.86f * k, colY);
                SpawnBeamLayer("BeamMid", GachaVisualStyle.A(band, four ? 0.90f : 0.97f), 460f * wMul, 520f * wMul, colH, 0.84f * k, colY);
                SpawnBeamLayer("BeamCore", Color.white, 176f * wMul, 206f * wMul, colH, 0.80f * k, colY);
                if (!four) SpawnBeamLayer("BeamCore2", Color.white, 64f * wMul, 78f * wMul, colH, 0.76f * k, colY);
                if (six)
                {
                    SpawnBeamLayer("BeamRainbow", GachaVisualStyle.A(pink, 0.58f), 700f, 860f, colH, 0.82f * k, colY);
                    SpawnBeamLayer("BeamRainbow2", GachaVisualStyle.A(mint, 0.46f), 300f, 420f, colH, 0.78f * k, colY);
                }
            }

            // 3) 旋转光带：N 无；R 1 条紫；SSR 2 条金/奶油；UR 3 条金+粉+薄荷。
            if (four) SpawnBand(new Vector2(0f, burstY), GachaVisualStyle.A(accent, 0.62f), 150f, 760f, 16f, 28f, 0.66f * k);
            else if (five)
            {
                SpawnBand(new Vector2(0f, burstY), GachaVisualStyle.A(band, 0.78f), 210f, 1120f, 16f, 34f, 0.82f * k);
                SpawnBand(new Vector2(0f, burstY), GachaVisualStyle.A(main, 0.72f), 180f, 1080f, -18f, -42f, 0.78f * k);
            }
            else if (six)
            {
                SpawnBand(new Vector2(0f, burstY), GachaVisualStyle.A(gold, 0.80f), 230f, 1180f, 16f, 34f, 0.84f * k);
                SpawnBand(new Vector2(0f, burstY), GachaVisualStyle.A(pink, 0.72f), 200f, 1120f, -18f, -42f, 0.80f * k);
                SpawnBand(new Vector2(0f, burstY), GachaVisualStyle.A(mint, 0.60f), 170f, 1040f, 40f, 30f, 0.74f * k);
            }

            // 4) 放射星芒：N 无；R 1 道紫；SSR 2 道金；UR 4 道（金/粉/薄荷/蓝）→ 一眼区分。
            if (four) SpawnRay(new Vector2(0f, burstY), Color.Lerp(accent, GachaVisualStyle.CreamWhite, 0.22f), 0.68f, 170f, 780f + power * 140f, 0.68f * k, 42f);
            else if (five)
            {
                SpawnRay(new Vector2(0f, burstY), Color.Lerp(gold, GachaVisualStyle.CreamWhite, 0.20f), 0.86f, 240f, 1020f + power * 180f, 0.84f * k, 46f);
                SpawnRay(new Vector2(0f, burstY), gold, 0.70f, 170f, 880f, 0.78f * k, -40f);
            }
            else if (six)
            {
                SpawnRay(new Vector2(0f, burstY), Color.Lerp(gold, GachaVisualStyle.CreamWhite, 0.20f), 0.88f, 260f, 1080f + power * 180f, 0.86f * k, 46f);
                SpawnRay(new Vector2(0f, burstY), pink, 0.74f, 190f, 940f, 0.82f * k, -36f);
                SpawnRay(new Vector2(0f, burstY), mint, 0.66f, 160f, 900f, 0.78f * k, 82f);
                SpawnRay(new Vector2(0f, burstY), sky, 0.62f, 150f, 860f, 0.74f * k, -76f);
            }

            // 5) 星徽：N/R 无；SSR 金；UR 金+粉环。
            if (five) SpawnEmblem(new Vector2(0f, burstY + 10f), GachaVisualStyle.Butter, 0.96f, 150f, 440f, 0.70f * k);
            else if (six) SpawnEmblem(new Vector2(0f, burstY + 10f), Color.Lerp(gold, accent, 0.25f), 1.04f, 160f, 500f, 0.76f * k);

            // 6) 中心/地面柔光 + 礼盒碎片。
            if (three)
            {
                SpawnGlow(new Vector2(0f, burstY - 10f), Color.Lerp(main, GachaVisualStyle.CreamWhite, 0.45f), 0.46f, 220f, 620f, 0.52f * k);
                SpawnGift(new Vector2(0f, burstY - 4f), rarity, 0.94f, 0.56f * k);
            }
            else
            {
                SpawnGlow(new Vector2(0f, burstY - 16f), main, four ? 0.46f : 0.60f, 320f, (four ? 760f : 940f) + power * 160f, 0.82f * k);
                SpawnGlow(new Vector2(0f, -350f), Color.Lerp(band, gold, 0.35f), four ? 0.42f : 0.66f, 190f, 1220f + power * 120f, 0.84f * k);
                SpawnGift(new Vector2(0f, burstY - 4f), rarity, six ? 1.42f : (five ? 1.28f : 1.06f), 0.68f * k);
            }

            // 7) 冲击环：N 2 小环；R 2 环；SSR 4 环；UR 6 环（金/粉/薄荷/蓝多色）。
            if (three)
            {
                SpawnRing(new Vector2(0f, burstY), band, 0.52f, 60f, 430f, 0.08f, 0.44f * k);
                SpawnRing(new Vector2(0f, burstY), GachaVisualStyle.Butter, 0.34f, 40f, 330f, 0.18f, 0.42f * k);
            }
            else if (four)
            {
                SpawnRing(new Vector2(0f, burstY), band, 0.55f, 70f, 520f + power * 100f, 0.10f, 0.58f * k);
                SpawnRing(new Vector2(0f, burstY), GachaVisualStyle.Butter, 0.38f, 50f, 420f, 0.24f, 0.56f * k);
            }
            else if (five)
            {
                SpawnRing(new Vector2(0f, burstY), band, 0.58f, 70f, 560f + power * 120f, 0.10f, 0.62f * k);
                SpawnRing(new Vector2(0f, burstY), GachaVisualStyle.Butter, 0.44f, 50f, 440f + power * 100f, 0.26f, 0.64f * k);
                SpawnRing(new Vector2(0f, burstY), gold, 0.60f, 60f, 720f, 0.44f, 0.56f * k);
                SpawnRing(new Vector2(0f, burstY), GachaVisualStyle.StrawberryLight, 0.52f, 40f, 880f, 0.64f, 0.50f * k);
            }
            else
            {
                SpawnRing(new Vector2(0f, burstY), band, 0.58f, 70f, 560f + power * 120f, 0.10f, 0.62f * k);
                SpawnRing(new Vector2(0f, burstY), GachaVisualStyle.Butter, 0.46f, 50f, 460f, 0.26f, 0.64f * k);
                SpawnRing(new Vector2(0f, burstY), gold, 0.62f, 60f, 740f, 0.44f, 0.58f * k);
                SpawnRing(new Vector2(0f, burstY), GachaVisualStyle.StrawberryLight, 0.56f, 40f, 900f, 0.62f, 0.52f * k);
                SpawnRing(new Vector2(0f, burstY), pink, 0.58f, 70f, 980f, 0.74f, 0.58f * k);
                SpawnRing(new Vector2(0f, burstY), mint, 0.52f, 50f, 1080f, 0.84f, 0.52f * k);
            }

            // 8) 金币/星屑/速度线：N 极简、R 少量、SSR 金雨、UR 最密 + 6★ 彩虹星屑。
            if (five) SpawnCoins(new Vector2(0f, burstY), 6, 0.78f);
            else if (six) SpawnCoins(new Vector2(0f, burstY), 12, 0.86f);
            int initial = three ? 8 : (four ? 14 : (five ? 24 : 34));
            for (int i = 0; i < initial; i++) SpawnRisingSpark(new Vector2(Range(-260f, 260f), Range(-540f, -360f)), i % 4 == 0);
            int upper = three ? 2 : (four ? 5 : (five ? 10 : 16));
            for (int i = 0; i < upper; i++) SpawnRisingSpark(new Vector2(Range(-150f, 150f), Range(-360f, 60f)), i % 5 == 0);
            int streaks = three ? 3 : (four ? 6 : (five ? 10 : 16));
            for (int i = 0; i < streaks; i++) SpawnStreak(new Vector2(Range(-230f, 230f), Range(-480f, -300f)), i % 3 == 0 ? (three ? GachaVisualStyle.Butter : gold) : (six && i % 5 == 1 ? pink : main), 0.40f + power * 0.28f, false);
        }

        /// <summary>多层竖向光柱：由窄到宽、先亮后淡（kind 3：startSize/endSize=宽度，gravity=高度）。</summary>
        private void SpawnBeamLayer(string name, Color color, float w0, float w1, float height, float life, float y)
        {
            var bit = Make(name, GachaVisualStyle.Beam, color, new Vector2(0f, y));
            if (bit == null) return;
            bit.kind = 3; bit.life = life; bit.startSize = w0; bit.endSize = w1; bit.gravity = height;
        }

        /// <summary>旋转光带（kind 11：Sheen 斜光带竖向拉长、旋转扩散淡出；startSize/endSize=宽，gravity=高）。</summary>
        private void SpawnBand(Vector2 origin, Color color, float w0, float w1, float angle, float spin, float life)
        {
            var bit = Make("BeamBand", GachaVisualStyle.Sheen, color, origin);
            if (bit == null) return;
            bit.kind = 11; bit.life = life; bit.startSize = w0; bit.endSize = w1; bit.gravity = 1040f;
            bit.rotation = angle; bit.spin = spin;
            bit.image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        /// <summary>中心礼盒碎片（kind 12：礼盒由小弹出、上浮、淡出，作为光柱中心的实体）。</summary>
        private void SpawnGift(Vector2 origin, RarityTier rarity, float scale, float life)
        {
            var bit = Make("GiftBreak", GachaVisualStyle.GiftBox(rarity), Color.white, origin + new Vector2(0f, 6f));
            if (bit == null) return;
            bit.kind = 12; bit.life = life; bit.startSize = 64f * scale; bit.endSize = 150f * scale; bit.rotation = -8f;
            bit.image.rectTransform.sizeDelta = Vector2.one * bit.startSize;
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

        /// <summary>只按星级出特效：mode 0 爆娃 / 1 翻牌落定 / 2 稀有出货大时刻。形态不参与任何强度/颜色/粒子/轻震计算。</summary>
        private void Emit(RarityTier rarity, int mode, Vector2 origin)
        {
            if (_layer == null) return;
            Color accent = GachaVisualStyle.Accent(rarity);
            float power = Mathf.Clamp01(((int)rarity - 2) / 4f); // 3★→0.25 … 6★→1
            int tier = (int)rarity;
            bool burst = mode == 0, celebrate = mode == 2;
            bool top = rarity >= RarityTier.Legend5;

            // 1) 中心柔光。
            SpawnGlow(origin, Color.Lerp(accent, GachaVisualStyle.Butter, 0.25f), burst ? 0.40f : celebrate ? 0.32f : 0.24f,
                burst ? 170f : celebrate ? 150f : 90f, burst ? 640f + power * 180f : celebrate ? 560f + power * 160f : 280f + power * 140f,
                burst ? 0.40f : celebrate ? 0.48f : 0.24f);

            // 2) 星芒射线：N 无 / R 1 道紫 / SSR 2 道金 / UR 3 道（金/粉/薄荷）→ 拆封爆开时按最高品质分档。
            if (burst || celebrate)
            {
                int rays = celebrate ? (tier >= 6 ? 3 : 2) : (tier >= 6 ? 3 : tier == 5 ? 2 : tier == 4 ? 1 : 0);
                for (int i = 0; i < rays; i++)
                {
                    Color rc = i == 0 ? Color.Lerp(accent, GachaVisualStyle.CreamWhite, 0.25f) : i == 1 ? GachaVisualStyle.Butter : (tier >= 6 && i == 2 ? new Color(1f, 0.62f, 0.83f, 1f) : GachaVisualStyle.StrawberryLight);
                    SpawnRay(origin, rc,
                        burst ? 0.55f : 0.62f, burst ? 170f : 210f, (burst ? 780f : 980f) + power * 220f + i * 120f,
                        (burst ? 0.52f : 0.88f) + i * 0.10f, (i % 2 == 0 ? 1f : -1f) * (burst ? 80f : 44f) + i * 26f);
                }
            }

            // 3) 星徽：出货大时刻/高星（5★/6★）爆娃。
            if (celebrate) SpawnEmblem(origin, Color.Lerp(GachaVisualStyle.Butter, accent, 0.35f), 0.92f, 150f, 340f + power * 90f, 0.82f);
            else if (burst && top) SpawnEmblem(origin, GachaVisualStyle.Butter, 0.72f, 90f, 260f, 0.55f);

            // 4) 光环冲击波（错峰扩散；N 1 小环 / R 2 / SSR 3 / UR 4 + 多色收尾）。
            int rings = burst ? Mathf.Clamp(tier - 2, 1, 4) : celebrate ? Mathf.Clamp(tier - 2, 1, 4) : (tier == 6 ? 3 : tier == 5 ? 2 : 0);
            for (int i = 0; i < rings; i++)
            {
                Color rc = i == 0 ? accent : (i % 2 == 1 ? GachaVisualStyle.Butter : GachaVisualStyle.StrawberryLight);
                SpawnRing(origin, rc, burst ? 0.92f : celebrate ? 0.92f : 0.86f, burst ? 46f : 36f,
                    burst ? 640f + power * 140f + i * 90f : celebrate ? 500f + power * 150f + i * 95f : 170f + power * 130f + i * 55f,
                    i * 0.055f, burst ? 0.44f + i * 0.06f : celebrate ? 0.58f + i * 0.09f : 0.42f + i * 0.07f);
            }
            // 6★ 拆封/出货：额外彩虹环（粉/薄荷/蓝）+ 金色收尾，区别于 5★ 纯金。
            if (tier >= 6 && (burst || celebrate))
            {
                if (burst)
                {
                    SpawnRing(origin, new Color(1f, 0.62f, 0.83f, 1f), 0.72f, 50f, 860f, 0.12f, 0.60f);
                    SpawnRing(origin, new Color(0.48f, 0.94f, 0.80f, 1f), 0.62f, 40f, 960f, 0.24f, 0.54f);
                }
                SpawnRing(origin, GachaVisualStyle.Butter, 0.78f, 60f, 760f, 0.86f, 0.44f);
                SpawnRing(origin, GachaVisualStyle.StrawberryLight, 0.68f, 40f, 1020f, 1.04f, 0.42f);
            }

            // 5) 星屑 + 彩纸条（爆娃密度按档：N 8 / R 14 / SSR 24 / UR 36）。
            int count = burst ? (tier <= 3 ? 8 : tier == 4 ? 14 : tier == 5 ? 24 : 36) : celebrate ? (tier >= 6 ? 96 : 60) : 6 + Mathf.Clamp(tier - 3, 0, 3) * 4;
            for (int i = 0; i < count; i++) SpawnSpark(origin, accent, power, burst, celebrate, i);

            // 6) 金币：5★/6★ 出货、5★/6★ 爆娃、高星翻牌均带金币。
            if (celebrate || (burst && top)) SpawnCoins(origin, celebrate ? (tier >= 6 ? 26 : 16) : (tier >= 6 ? 12 : 6), celebrate ? 1f : 0.8f);
            else if (!burst && top) SpawnCoins(origin, tier >= 6 ? 8 : 4, 0.7f);

            // 7) 花瓣雨 + 顶部星屑雨：出货大时刻；拆封时 5★ 少量、6★ 更多。
            if (celebrate)
            {
                PetalRain(tier >= 6 ? 32 : 16);
                SpawnStarRain(tier >= 6 ? 24 : 12, accent, power);
            }
            else if (burst && top) PetalRain(tier >= 6 ? 12 : 6);

            // 8) 流光速度线（爆娃/出货）：N 2 / R 4 / SSR 8 / UR 12。
            if (burst || celebrate)
            {
                int streaks = celebrate ? 14 : (tier <= 3 ? 2 : tier == 4 ? 4 : tier == 5 ? 8 : 12);
                for (int i = 0; i < streaks; i++) SpawnStreak(origin, i % 3 == 0 ? GachaVisualStyle.Butter : accent, 0.35f + power * 0.25f + (celebrate ? 0.15f : 0f), celebrate);
            }

            // 9) 轻震只按最高品质：6★ 最强、5★ 次之、4★ 极轻、3★ 不震。HUD 本身不动，只抖舞台根。
            float shakeTime = 0f, shakeStrength = 0f;
            if (burst)
            {
                if (rarity == RarityTier.Mythic6) { shakeTime = 0.38f; shakeStrength = 15f; }
                else if (rarity == RarityTier.Legend5) { shakeTime = 0.24f; shakeStrength = 8f; }
                else if (rarity == RarityTier.Epic4) { shakeTime = 0.10f; shakeStrength = 2.2f; }
            }
            else if (celebrate)
            {
                if (rarity == RarityTier.Mythic6) { shakeTime = 0.38f; shakeStrength = 14f; }
                else if (rarity == RarityTier.Legend5) { shakeTime = 0.24f; shakeStrength = 8f; }
            }
            else
            {
                if (rarity == RarityTier.Mythic6) { shakeTime = 0.32f; shakeStrength = 11f; }
                else if (rarity == RarityTier.Legend5) { shakeTime = 0.22f; shakeStrength = 6.5f; }
            }
            if (shakeTime > 0f) StartShake(shakeTime, shakeStrength);
        }

        private void SpawnSpark(Vector2 origin, Color accent, float power, bool burst, bool celebrate, int i)
        {
            bool star = i % 3 != 1;
            Color tint;
            switch (i % 7)
            {
                case 0: tint = accent; break;
                case 1: tint = GachaVisualStyle.Peach; break;
                case 2: tint = GachaVisualStyle.Butter; break;
                case 3: tint = GachaVisualStyle.StrawberryLight; break;
                case 4: tint = GachaVisualStyle.CreamWhite; break;
                case 5: tint = accent; break;
                default: tint = GachaVisualStyle.Mint; break;
            }
            var bit = Make(star ? "StarDust" : "Confetti", star ? GachaVisualStyle.Star : GachaVisualStyle.Capsule, tint, origin);
            if (bit == null) return;
            bit.kind = 0;
            float angle = Range(0f, Mathf.PI * 2f);
            float speed = burst ? Range(160f, 560f) : celebrate ? Range(120f, 460f) : Range(60f, 260f + power * 70f);
            bit.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed + Vector2.up * (burst ? 90f : 60f);
            bit.rotation = Range(0f, 360f); bit.spin = Range(-280f, 280f);
            bit.life = burst ? Range(0.48f, 0.90f) : celebrate ? Range(0.55f, 1.1f) : Range(0.30f, 0.55f);
            bit.drag = burst ? 1.6f : 1.9f;
            bit.gravity = star ? 140f : 260f;
            float scale = burst ? 1f : celebrate ? 0.95f : 0.65f;
            if (star) { float s = Range(9f, 18f) * scale; bit.image.rectTransform.sizeDelta = new Vector2(s, s); }
            else bit.image.rectTransform.sizeDelta = new Vector2(Range(5f, 8f) * scale, Range(10f, 16f) * scale);
        }

        private void SpawnCoins(Vector2 origin, int count, float scale)
        {
            for (int i = 0; i < count; i++)
            {
                var coin = Make("CoinBurst", GachaVisualStyle.Coin, Color.white, origin + new Vector2(Range(-14f, 14f), Range(-10f, 14f)));
                if (coin == null) return;
                coin.kind = 7;
                float angle = Range(-Mathf.PI * 0.15f, Mathf.PI * 1.15f);
                float speed = Range(180f, 560f) * scale;
                coin.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                coin.spin = Range(-330f, 330f); coin.rotation = Range(-25f, 25f);
                coin.life = Range(0.55f, 1.0f); coin.drag = 1.25f; coin.gravity = 360f;
                float s = Range(24f, 38f) * scale;
                coin.image.rectTransform.sizeDelta = new Vector2(s, s);
            }
        }

        private void SpawnStarRain(int count, Color accent, float power)
        {
            if (_layer == null) return;
            float w = _layer.rect.width > 1f ? _layer.rect.width : 1920f;
            for (int i = 0; i < count; i++)
            {
                bool star = i % 2 == 0;
                Color c = i % 4 == 0 ? accent : (i % 4 == 1 ? GachaVisualStyle.Butter : (i % 4 == 2 ? GachaVisualStyle.StrawberryLight : GachaVisualStyle.CreamWhite));
                var bit = Make(star ? "StarRain" : "StreakRain", star ? GachaVisualStyle.Star : GachaVisualStyle.Streak, GachaVisualStyle.A(c, 0.95f), new Vector2(Range(-w * 0.46f, w * 0.46f), Range(500f, 600f)));
                if (bit == null) return;
                bit.kind = star ? 0 : 6;
                bit.velocity = new Vector2(Range(-60f, 60f), -Range(150f, 320f) * (0.85f + power * 0.25f));
                bit.spin = star ? Range(-200f, 200f) : 0f; bit.rotation = star ? Range(0f, 360f) : Range(55f, 80f);
                bit.life = Range(0.75f, 1.25f);
                bit.drag = star ? 0.5f : 0.9f; bit.gravity = star ? 240f : 120f; bit.sway = Range(0f, 6.28f);
                float s = star ? Range(12f, 24f) : Range(22f, 40f);
                bit.image.rectTransform.sizeDelta = star ? new Vector2(s, s) : new Vector2(s, s * 0.32f);
            }
        }

        private void SpawnStreak(Vector2 origin, Color color, float alpha, bool outward)
        {
            float angle = outward ? Range(0f, Mathf.PI * 2f) : Range(Mathf.PI * 0.55f, Mathf.PI * 0.95f);
            float dir = outward ? angle : (Mathf.PI * 0.5f + Range(-0.25f, 0.25f));
            var bit = Make("Streak", GachaVisualStyle.Streak, GachaVisualStyle.A(color, alpha), origin);
            if (bit == null) return;
            bit.kind = 6;
            float speed = outward ? Range(320f, 720f) : Range(220f, 420f);
            bit.velocity = new Vector2(Mathf.Cos(dir), Mathf.Sin(dir)) * speed;
            bit.drag = 2.2f; bit.gravity = 0f;
            bit.rotation = outward ? dir * Mathf.Rad2Deg : 90f + Range(-14f, 14f);
            float len = outward ? Range(44f, 96f) : Range(60f, 120f);
            bit.image.rectTransform.sizeDelta = new Vector2(len, outward ? Range(6f, 12f) : Range(8f, 16f));
            bit.life = outward ? Range(0.28f, 0.52f) : Range(0.24f, 0.42f);
        }

        private void SpawnGlow(Vector2 origin, Color color, float alpha, float startSize, float endSize, float life)
        {
            var bit = Make("Flash", GachaVisualStyle.Disc, GachaVisualStyle.A(color, alpha), origin);
            if (bit == null) return;
            bit.kind = 2; bit.life = life; bit.startSize = startSize; bit.endSize = endSize;
        }

        private void SpawnRing(Vector2 origin, Color color, float alpha, float startSize, float endSize, float delay, float life)
        {
            var bit = Make("Shockwave", GachaVisualStyle.Ring, GachaVisualStyle.A(color, alpha), origin);
            if (bit == null) return;
            bit.kind = 1; bit.life = life; bit.delay = Mathf.Max(0f, delay); bit.startSize = startSize; bit.endSize = endSize;
        }

        private void SpawnRay(Vector2 origin, Color color, float alpha, float startSize, float endSize, float life, float spin)
        {
            var bit = Make("LightRay", GachaVisualStyle.Rays, GachaVisualStyle.A(color, alpha), origin);
            if (bit == null) return;
            bit.kind = 5; bit.life = life; bit.startSize = startSize; bit.endSize = endSize;
            bit.rotation = Range(0f, 360f); bit.spin = spin;
        }

        private void SpawnEmblem(Vector2 origin, Color color, float alpha, float startSize, float endSize, float life)
        {
            var bit = Make("EmblemStar", GachaVisualStyle.Star, GachaVisualStyle.A(color, alpha), origin);
            if (bit == null) return;
            bit.kind = 8; bit.life = life; bit.startSize = startSize; bit.endSize = endSize;
            bit.rotation = Range(-18f, 18f); bit.spin = Range(-26f, 26f);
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
                if (bit == null) return;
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
            if (bit == null) return;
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
            if (CandyMotion.Reduced) return; // 动效减弱：不震屏
            // 以「时长×强度」取更强者（重叠触发时不让弱震盖掉强震），并重置震幅。
            if (time * strength >= _shakeTime * _shakeStrength) { _shakeTime = time; _shakeTotal = time; _shakeStrength = strength; }
        }

        private Bit Make(string name, Sprite sprite, Color color, Vector2 origin)
        {
            if (_layer == null) return null;
            // 动效减弱：活动图元上限从 320 降到 72（仍保留星芒/金币/光柱主形，减少密铺粒子）。
            if (_bits.Count >= (CandyMotion.Reduced ? 72 : MaxBits)) return null;
            Image image = null;
            while (_pool.Count > 0 && image == null) { var cand = _pool.Pop(); if (cand != null) image = cand; }
            if (image == null)
            {
                image = GalleryUI.Node(_layer, name).gameObject.AddComponent<Image>();
                image.type = Image.Type.Simple; image.raycastTarget = false;
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f, .5f);
            }
            image.name = name; image.sprite = sprite; image.color = color;
            image.rectTransform.anchoredPosition = origin;
            image.rectTransform.localRotation = Quaternion.identity;
            image.rectTransform.localScale = Vector3.one;
            image.rectTransform.sizeDelta = Vector2.one * 40f;
            if (!image.gameObject.activeSelf) image.gameObject.SetActive(true);
            image.transform.SetAsLastSibling();
            var bit = new Bit { image = image, color = color, origin = origin };
            _bits.Add(bit);
            return bit;
        }

        private void Retire(int index)
        {
            var bit = _bits[index];
            _bits.RemoveAt(index);
            if (bit.image != null) { bit.image.gameObject.SetActive(false); _pool.Push(bit.image); }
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
                    if (_bits.Count >= MaxBits - 8) break;
                }
            }
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var bit = _bits[i];
                bit.age += dt;
                if (bit.image == null || (bit.age >= bit.delay + bit.life)) { Retire(i); continue; }
                if (bit.age < bit.delay) { var pre = bit.color; pre.a = 0f; bit.image.color = pre; continue; }
                float t = Mathf.Clamp01((bit.age - bit.delay) / bit.life);
                float easeOut = 1f - Mathf.Pow(1f - t, 2f);
                if (bit.kind == 1 || bit.kind == 2)
                {
                    bit.image.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(bit.startSize, bit.endSize, easeOut);
                }
                else if (bit.kind == 3)
                {
                    // 光柱：先快速亮起、中段保持、尾段淡出；宽度由窄到宽。
                    float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.16f));
                    float fall = 1f - Mathf.SmoothStep(0.48f, 1f, t);
                    float alpha = rise * fall;
                    float width = Mathf.Lerp(bit.startSize, bit.endSize, easeOut);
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
                else if (bit.kind == 5)
                {
                    // 星芒：旋转 + 放大收束 + 快亮慢淡。
                    bit.rotation += bit.spin * dt;
                    bit.image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, bit.rotation);
                    float size = Mathf.Lerp(bit.startSize, bit.endSize, easeOut);
                    bit.image.rectTransform.sizeDelta = Vector2.one * size;
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.12f)) * (1f - Mathf.SmoothStep(0.55f, 1f, t));
                    Color rc = bit.color; rc.a *= alpha; bit.image.color = rc;
                    continue;
                }
                else if (bit.kind == 6)
                {
                    // 流光：直线冲刺、渐隐。
                    bit.velocity *= Mathf.Max(0f, 1f - bit.drag * dt);
                    bit.image.rectTransform.anchoredPosition += bit.velocity * dt;
                    Color sc = bit.color; sc.a *= 1f - t * t; bit.image.color = sc;
                    continue;
                }
                else if (bit.kind == 7)
                {
                    // 金币：抛物线 + 自转 + 尾段淡出。
                    bit.velocity += Vector2.down * (bit.gravity * dt);
                    bit.velocity *= Mathf.Max(0f, 1f - bit.drag * dt);
                    bit.image.rectTransform.anchoredPosition += bit.velocity * dt;
                    bit.rotation += bit.spin * dt;
                    bit.image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, bit.rotation);
                    Color cc = bit.color;
                    cc.a *= t < 0.65f ? 1f : Mathf.Clamp01((1f - t) / 0.35f);
                    bit.image.color = cc;
                    continue;
                }
                else if (bit.kind == 10)
                {
                    // 局部压暗：0.10s 起、保持 gravity 比例、末段淡出（不滚动，只改 alpha）。
                    float hold = bit.gravity;
                    float rise = Mathf.Clamp01(t / 0.10f);
                    float fall = 1f - Mathf.Clamp01((t - hold) / Mathf.Max(0.12f, 1f - hold));
                    Color dc = bit.color; dc.a *= Mathf.Clamp01(rise * fall); bit.image.color = dc;
                    continue;
                }
                else if (bit.kind == 11)
                {
                    // 旋转光带：旋转 + 横向扩散 + 亮起后淡出。
                    bit.rotation += bit.spin * dt;
                    bit.image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, bit.rotation);
                    float bw = Mathf.Lerp(bit.startSize, bit.endSize, easeOut);
                    bit.image.rectTransform.sizeDelta = new Vector2(bw, bit.gravity);
                    float ba = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.14f)) * (1f - Mathf.SmoothStep(0.55f, 1f, t));
                    Color bc = bit.color; bc.a *= ba; bit.image.color = bc;
                    continue;
                }
                else if (bit.kind == 12)
                {
                    // 礼盒碎片：中心弹出、上浮、轻转、淡出。
                    bit.image.rectTransform.anchoredPosition = bit.origin + Vector2.up * (t * 88f);
                    bit.image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, bit.rotation + t * 24f);
                    float gs = Mathf.Lerp(bit.startSize, bit.endSize, easeOut);
                    bit.image.rectTransform.sizeDelta = Vector2.one * gs;
                    Color gc = bit.color; gc.a *= Mathf.Clamp01(t / 0.08f) * (1f - Mathf.SmoothStep(0.50f, 1f, t)); bit.image.color = gc;
                    continue;
                }
                else if (bit.kind == 9)
                {
                    // 结算金币飞向顶栏：弧线前进 + 自转 + 到达前缩小淡出。
                    Vector2 flyPos = bit.origin + bit.velocity * easeOut + new Vector2(0f, Mathf.Sin(t * Mathf.PI) * 64f + Mathf.Sin(t * 11f + bit.sway) * 7f);
                    bit.image.rectTransform.anchoredPosition = flyPos;
                    bit.rotation += bit.spin * dt;
                    bit.image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, bit.rotation);
                    float flyScale = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01((t - 0.68f) / 0.32f));
                    bit.image.rectTransform.localScale = Vector3.one * flyScale;
                    Color fc = bit.color; fc.a = t < 0.78f ? 1f : Mathf.Clamp01((1f - t) / 0.22f); bit.image.color = fc;
                    continue;
                }
                else if (bit.kind == 8)
                {
                    // 星徽：由小弹出、缓缓旋转、亮起后淡出。
                    bit.rotation += bit.spin * dt;
                    bit.image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, bit.rotation);
                    float size = Mathf.Lerp(bit.startSize, bit.endSize, easeOut);
                    bit.image.rectTransform.sizeDelta = Vector2.one * size;
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.16f)) * (1f - Mathf.SmoothStep(0.5f, 1f, t));
                    Color ec = bit.color; ec.a *= alpha; bit.image.color = ec;
                    continue;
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
            for (int i = _bits.Count - 1; i >= 0; i--) Retire(i);
            _shakeTime = 0; _shakeTotal = 0; _shakeStrength = 0;
            _beamTime = 0f; _beamEmitTimer = 0f;
            if (_shakeRoot != null) _shakeRoot.anchoredPosition = Vector2.zero;
        }

        private void OnDisable() { Clear(); }
    }
}
