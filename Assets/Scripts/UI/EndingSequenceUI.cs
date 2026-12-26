using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CatchDoll.Audio;
using CatchDoll.Data;
using CatchDoll.World;

namespace CatchDoll.UI
{
    /// <summary>
    /// 1 亿结尾演出：资金汇聚成钥匙 → 钥匙飞向大门 → 开门推镜 → 白光 → 更大的娃娃屋 → 新目标 10 亿。
    /// 全程使用 unscaled 时间；期间 HUD 的 _gateSequence 锁死 ESC/Tab/暂停/输入，必须看完（不提供跳过）。
    /// </summary>
    public class EndingSequenceUI : MonoBehaviour
    {
        public const float Total = 11.0f;
        private const float CameraMoveEnd = 5.4f;
        private const float DoorOpenAt = 3.95f;
        private const float WhiteStart = 5.35f;
        private const float WhiteFull = 6.0f;
        private const float RevealStart = 6.2f;
        private const float RevealFull = 7.4f;
        private const float FadeOutStart = 10.1f;
        private const float FadeOutEnd = 10.85f;

        public bool IsPlaying { get; private set; }
        public float Elapsed { get; private set; }
        public string Phase { get; private set; } = "idle";
        public bool Mandatory => true;
        public bool CanSkip => false;
        public bool EndingCompleted { get; private set; }

        private RectTransform _root;
        private CanvasGroup _rootGroup;
        private Image _dim, _white, _reveal, _beam;
        private CanvasGroup _revealGroup, _keyGroup, _captionGroup;
        private RectTransform _keyRoot, _keyGlow, _keyRing, _keyAura;
        private Image _keyGlowImage, _keyRingImage, _keyAuraImage;
        private TMP_Text _caption;
        private LocalizedText _captionLoc;
        private readonly System.Collections.Generic.List<Coin> _coins = new System.Collections.Generic.List<Coin>();
        private sealed class Coin { public RectTransform rt; public TMP_Text mark; public Vector2 start; public float delay; public float duration; public float baseSize; public float phase; }
        private Action _onFinished;
        private GameStore _store;
        private FirstPersonPlayerController _player;
        private EntranceDoorController _door;
        private bool _doorOpened, _keySfx, _victorySfx, _finished, _frozenForCapture;
        private string _captionSource = "";

        public void Begin(Transform canvasRoot, GameStore store, Action onFinished)
        {
            _store = store; _onFinished = onFinished;
            _player = FindObjectOfType<FirstPersonPlayerController>();
            _door = FindObjectOfType<EntranceDoorController>();
            Build(canvasRoot);
            IsPlaying = true; Elapsed = 0f;
            Apply(0f);
        }

        private void Build(Transform canvasRoot)
        {
            _root = GalleryUI.Node(canvasRoot, "EndingSequence");
            GalleryUI.Stretch(_root);
            _root.SetAsLastSibling();
            _rootGroup = _root.gameObject.AddComponent<CanvasGroup>();
            _rootGroup.alpha = 1f;

            _dim = GalleryUI.Panel(_root, "EndingDim", new Color(0.12f, 0.07f, 0.05f, 0f), true);
            _dim.sprite = null; _dim.type = Image.Type.Simple;
            GalleryUI.Stretch(_dim.rectTransform);

            // 结尾揭示的「更大的娃娃屋」：复用开始页主视觉，置顶盖住白场后再淡出回游戏。
            _reveal = GalleryUI.Panel(_root, "EndingReveal", GalleryUI.Sky, true);
            _reveal.sprite = null; _reveal.type = Image.Type.Simple;
            GalleryUI.Stretch(_reveal.rectTransform);
            _revealGroup = _reveal.gameObject.AddComponent<CanvasGroup>();
            _revealGroup.alpha = 0f;
            FairgroundArt.Sky(_reveal.transform, 1f);
            var hook = GalleryUI.ArtLayer(_reveal.transform, "RevealStarBunny", FairgroundArt.Load("StarBunny"), Color.white, .525f, .175f, .975f, 1.032f);
            hook.preserveAspect = true;
            var friends = GalleryUI.ArtLayer(_reveal.transform, "RevealFriends", FairgroundArt.Load("Friends"), Color.white, .46f, 0f, 1.035f, .39f);
            friends.rectTransform.pivot = new Vector2(1f, 0f); friends.preserveAspect = true;
            var marquee = GalleryUI.ArtLayer(_reveal.transform, "RevealMarquee", FairgroundArt.Load("Marquee"), Color.white, .043f, .09f, .557f, .865f);
            marquee.preserveAspect = true;
            if (!GameLocalization.IsBakedLogoCurrent)
            {
                marquee.gameObject.SetActive(false);
                var brandFallback = GalleryUI.Number(_reveal.transform, "RevealBrandFallback", GameLocalization.BrandKey, 86, GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, true);
                GalleryUI.Place(brandFallback.rectTransform, .065f, .46f, .555f, .77f);
                brandFallback.fontSizeMin = 38f; brandFallback.fontSizeMax = 86f;
                brandFallback.outlineWidth = .16f; brandFallback.outlineColor = GalleryUI.CreamWhite;
            }
            var glow = GalleryUI.ArtLayer(_reveal.transform, "RevealTitleGlow", GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Butter, 0.62f), 0.12f, 0.73f, 0.88f, 0.98f);
            glow.raycastTarget = false;
            var ribbon = GalleryUI.Panel(_reveal.transform, "RevealRibbon", GalleryUI.A(GalleryUI.CreamWhite, 0.95f), false, true);
            GalleryUI.Place(ribbon.rectTransform, 0.135f, 0.77f, 0.865f, 0.965f);
            GalleryUI.ArtLayer(ribbon.transform, "RevealRibbonGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.62f), 0.015f, 0.50f, 0.985f, 0.985f);
            var title = GalleryUI.Number(ribbon.transform, "EndingRevealTitle", "更大的娃娃屋", 72, GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, true);
            GalleryUI.Place(title.rectTransform, 0.04f, 0.42f, 0.96f, 0.93f);
            var subtitle = GalleryUI.Number(ribbon.transform, "EndingRevealGoal", "新目标：10 亿", 34, GalleryUI.Cocoa, TextAlignmentOptions.Center, true);
            GalleryUI.Place(subtitle.rectTransform, 0.04f, 0.08f, 0.96f, 0.43f);
            GalleryUI.Star(_reveal.transform, "RevealStarA", 0.10f, 0.30f, 0.125f, 0.35f, GalleryUI.A(GalleryUI.Butter, 0.95f));
            GalleryUI.Star(_reveal.transform, "RevealStarB", 0.90f, 0.66f, 0.93f, 0.72f, GalleryUI.A(GalleryUI.StrawberryLight, 0.92f));
            GalleryUI.Star(_reveal.transform, "RevealStarC", 0.08f, 0.65f, 0.10f, 0.69f, GalleryUI.A(GalleryUI.CreamWhite, 0.95f));

            // 门洞白光束（随门展开放大）。
            _beam = GalleryUI.Panel(_root, "EndingBeam", Color.white, false);
            _beam.sprite = GachaVisualStyle.Disc; _beam.type = Image.Type.Simple; _beam.preserveAspect = true; _beam.raycastTarget = false;
            var brt = _beam.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.50f); brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(320f, 320f); brt.anchoredPosition = Vector2.zero;
            _beam.color = new Color(1f, 0.985f, 0.94f, 0f);
            _beam.transform.SetAsLastSibling();

            // 汇聚金币（屏幕四周 → 中央钥匙）。
            for (int i = 0; i < 30; i++)
            {
                float a = i / 30f * Mathf.PI * 2f + 0.35f;
                float rx = 0.46f + 0.05f * Mathf.Sin(i * 1.7f);
                float ry = 0.42f + 0.06f * Mathf.Cos(i * 2.1f);
                Vector2 start = new Vector2(0.5f + Mathf.Cos(a) * rx, 0.5f + Mathf.Sin(a) * ry);
                if (i % 5 == 0) start = new Vector2(0.14f + 0.06f * (i % 3), 0.90f);
                if (i % 5 == 1) start = new Vector2(0.78f + 0.04f * (i % 3), 0.91f);
                var node = GalleryUI.Node(_root, "EndingCoin_" + i);
                node.anchorMin = node.anchorMax = start; node.pivot = new Vector2(0.5f, 0.5f);
                node.sizeDelta = new Vector2(10f, 10f); node.anchoredPosition = Vector2.zero;
                float size = 30f + (i % 5) * 5f;
                node.sizeDelta = new Vector2(size, size);
                var halo = GalleryUI.Panel(node, "CoinHalo", GalleryUI.A(GalleryUI.Butter, 0.55f));
                halo.sprite = GachaVisualStyle.Disc; halo.type = Image.Type.Simple; halo.raycastTarget = false;
                GalleryUI.Stretch(halo.rectTransform, -14, -14, -14, -14);
                var disc = GalleryUI.Panel(node, "CoinDisc", i % 4 == 0 ? GalleryUI.StrawberryLight : GalleryUI.Butter);
                disc.sprite = GachaVisualStyle.Circle; disc.type = Image.Type.Simple; disc.raycastTarget = false;
                GalleryUI.Stretch(disc.rectTransform);
                var mark = GalleryUI.Number(node, "CoinMark", "¥", Mathf.RoundToInt(size * 0.60f), GalleryUI.StrawberryDeep, TextAlignmentOptions.Center, false);
                GalleryUI.Stretch(mark.rectTransform); mark.raycastTarget = false;
                mark.enableAutoSizing = false; mark.fontSize = size * 0.60f;
                node.gameObject.SetActive(false);
                _coins.Add(new Coin { rt = node, mark = mark, start = start, delay = 0.25f + i * 0.055f, duration = 1.15f + (i % 3) * 0.12f, baseSize = size, phase = i * 0.9f });
            }

            // 中央钥匙。
            _keyRoot = GalleryUI.Node(_root, "EndingKey");
            _keyRoot.anchorMin = _keyRoot.anchorMax = new Vector2(0.5f, 0.50f);
            _keyRoot.pivot = new Vector2(0.5f, 0.5f);
            _keyRoot.sizeDelta = new Vector2(190f, 190f); _keyRoot.anchoredPosition = Vector2.zero;
            _keyGroup = _keyRoot.gameObject.AddComponent<CanvasGroup>(); _keyGroup.alpha = 0f;
            var aura = GalleryUI.ArtLayer(_keyRoot, "EndingKeyAura", GachaVisualStyle.Rays, GalleryUI.A(GalleryUI.Butter, 0.62f), -0.25f, -0.25f, 1.25f, 1.25f);
            _keyAura = aura.rectTransform; _keyAuraImage = aura;
            var keyGlow = GalleryUI.Panel(_keyRoot, "EndingKeyGlow", GalleryUI.A(GalleryUI.Butter, 0.78f));
            keyGlow.sprite = GachaVisualStyle.Disc; keyGlow.type = Image.Type.Simple; keyGlow.preserveAspect = true; keyGlow.raycastTarget = false;
            GalleryUI.Stretch(keyGlow.rectTransform, -42, -42, -42, -42);
            _keyGlow = keyGlow.rectTransform; _keyGlowImage = keyGlow;
            var ring = GalleryUI.Panel(_keyRoot, "EndingKeyRing", GalleryUI.A(GalleryUI.CreamWhite, 0.95f));
            ring.sprite = GachaVisualStyle.Ring; ring.type = Image.Type.Simple; ring.preserveAspect = true; ring.raycastTarget = false;
            GalleryUI.Stretch(ring.rectTransform, -26, -26, -26, -26);
            _keyRing = ring.rectTransform; _keyRingImage = ring;
            var key = GalleryUI.Panel(_keyRoot, "EndingKeyIcon", Color.white);
            key.sprite = GachaVisualStyle.KeyIcon; key.type = Image.Type.Simple; key.preserveAspect = true; key.raycastTarget = false;
            GalleryUI.Stretch(key.rectTransform, 6, 6, 6, 6);
            var keyStar = GalleryUI.Star(_keyRoot, "EndingKeyStar", 0.82f, 0.76f, 0.94f, 0.95f, GalleryUI.A(GalleryUI.Butter, 0.95f));

            // 字幕。
            var captionNode = GalleryUI.Node(_root, "EndingCaption");
            GalleryUI.Place(captionNode, 0.18f, 0.115f, 0.82f, 0.205f);
            _captionGroup = captionNode.gameObject.AddComponent<CanvasGroup>(); _captionGroup.alpha = 0f;
            var capBg = GalleryUI.Panel(captionNode, "EndingCaptionBg", GalleryUI.A(GalleryUI.Cocoa, 0.82f), false, true);
            GalleryUI.Stretch(capBg.rectTransform);
            _caption = GalleryUI.Text(captionNode, "EndingCaptionText", "", 32, GalleryUI.Cream, TextAlignmentOptions.Center, false, false);
            GalleryUI.Stretch(_caption.rectTransform, 20, 0, 20, 0);
            _captionLoc = _caption.GetComponent<LocalizedText>();

            // 全屏白光在最上（reveal 在其后仍位于上方，所以揭示画面可以盖着白场淡入）。
            _white = GalleryUI.Panel(_root, "EndingWhite", Color.white, true);
            _white.sprite = null; _white.type = Image.Type.Simple;
            GalleryUI.Stretch(_white.rectTransform);
            _white.color = new Color(1f, 0.995f, 0.97f, 0f);
            _white.raycastTarget = true;

            _reveal.transform.SetAsLastSibling();
            _revealGroup.alpha = 0f;
        }

        private static float Smooth01(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        private static float Ramp(float t, float a, float b) { return Smooth01(Mathf.InverseLerp(a, b, t)); }

        public void SetElapsedForCapture(float t)
        {
            _frozenForCapture = true;
            Elapsed = Mathf.Clamp(t, 0f, Total);
            Apply(Elapsed);
        }

        public void ReleaseCapture() { _frozenForCapture = false; }

        /// <summary>验收：直接完成演出（正常游戏没有跳过入口）。</summary>
        public void ForceCompleteForTests() { if (!_finished) Finish(); }

        private void Update()
        {
            if (!IsPlaying || _finished || _frozenForCapture) return;
            Elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (Elapsed >= Total) { Elapsed = Total; Apply(Elapsed); Finish(); return; }
            Apply(Elapsed);
        }

        private void SetCaption(string zh)
        {
            if (_caption == null || _captionSource == zh) return;
            _captionSource = zh;
            if (_captionLoc != null) _captionLoc.SetSource(zh); else _caption.text = zh;
        }

        private void Apply(float t)
        {
            if (_root == null) return;

            // 镜头：整段跟着开门推进，0→5.4s 从当前位置转到门前并推近。
            if (_player != null && _player.EndingPoseActive) _player.SetEndingProgress(Mathf.Clamp01(t / CameraMoveEnd));

            // 阶段文本 & 状态（供验收断言）。
            if (t < 0.25f) Phase = "dim";
            else if (t < 2.75f) Phase = "gather";
            else if (t < 4.0f) Phase = "key-fly";
            else if (t < WhiteFull) Phase = "door-open";
            else if (t < RevealFull) Phase = "white-light";
            else Phase = "new-dollhouse";

            // 暗场。
            float dimA = 0.40f * Ramp(t, 0f, 0.45f) * (1f - Ramp(t, 5.35f, 6.2f));
            _dim.color = new Color(0.12f, 0.07f, 0.05f, dimA);

            // 金币向中央汇聚（0.25s 起逐枚出发，2.9s 前全部到达）。
            Vector2 keyPos = new Vector2(0.5f, 0.50f);
            for (int i = 0; i < _coins.Count; i++)
            {
                var c = _coins[i];
                float u = (t - c.delay) / c.duration;
                if (u <= 0f || u >= 1f || t > 4.15f)
                {
                    if (c.rt.gameObject.activeSelf) c.rt.gameObject.SetActive(false);
                    continue;
                }
                if (!c.rt.gameObject.activeSelf) c.rt.gameObject.SetActive(true);
                float e = Smooth01(u);
                Vector2 p = Vector2.Lerp(c.start, keyPos, e);
                p.y += Mathf.Sin(e * Mathf.PI) * 0.07f + Mathf.Sin(t * 7f + c.phase) * 0.008f * (1f - e);
                c.rt.anchorMin = c.rt.anchorMax = p;
                c.rt.sizeDelta = Vector2.one * (c.baseSize * Mathf.Lerp(1.12f, 0.40f, e));
                if (c.mark != null) c.mark.fontSize = c.baseSize * Mathf.Lerp(1.12f, 0.40f, e) * 0.60f;
                c.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 330f, e) + Mathf.Sin(t * 5f + c.phase) * 8f);
            }

            // 钥匙成型（2.75–3.15 弹出；3.15–4.0 飞向门，缩小并淡出）。
            bool keyVisible = t >= 2.72f && t < 4.2f;
            if (_keyRoot != null && _keyRoot.gameObject.activeSelf != keyVisible) _keyRoot.gameObject.SetActive(keyVisible);
            if (keyVisible)
            {
                float pop = Ramp(t, 2.72f, 3.08f);
                float fly = Ramp(t, 3.15f, 4.05f);
                float back = t < 3.08f ? Mathf.Lerp(0.30f, 1.12f, pop) : Mathf.Lerp(1.12f, 1.0f, Ramp(t, 3.08f, 3.2f));
                float s = back * Mathf.Lerp(1f, 0.40f, fly);
                _keyRoot.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, -82f, fly));
                _keyRoot.localScale = Vector3.one * s;
                _keyRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2.6f) * 4f + Mathf.Lerp(-10f, 9f, fly));
                _keyGroup.alpha = Mathf.Clamp01(Ramp(t, 2.72f, 2.92f) * (1f - Ramp(t, 3.90f, 4.2f)));
                if (_keyAura != null) _keyAura.Rotate(0f, 0f, 26f * Time.unscaledDeltaTime);
                if (_keyRing != null) _keyRing.localScale = Vector3.one * (1f + 0.26f * Mathf.Sin(Mathf.Clamp01(t - 2.8f) * 5f) * Mathf.Max(0f, 1f - t + 2.8f));
                if (_keyGlowImage != null) _keyGlowImage.color = new Color(GalleryUI.Butter.r, GalleryUI.Butter.g, GalleryUI.Butter.b, 0.62f + 0.22f * Mathf.Sin(t * 5f));
            }

            // 门：钥匙抵达门边时打开（只触发一次）。
            if (t >= DoorOpenAt && !_doorOpened)
            {
                _doorOpened = true;
                if (_door != null) _door.Open();
                if (!_keySfx) { _keySfx = true; ProceduralAudioEngine.Instance?.PlayUpgrade(); }
            }

            // 门洞白光 + 全屏白场。
            float beam = Ramp(t, DoorOpenAt + 0.22f, WhiteFull);
            if (_beam != null)
            {
                _beam.color = new Color(1f, 0.985f, 0.94f, 0.88f * beam);
                float bs = Mathf.Lerp(0.25f, 11f, Mathf.Pow(beam, 1.7f));
                _beam.rectTransform.localScale = new Vector3(bs, bs * 1.25f, 1f);
            }
            float whiteA = Ramp(t, WhiteStart, WhiteFull) * (1f - Ramp(t, WhiteFull + 0.45f, RevealFull + 1.1f));
            _white.color = new Color(1f, 0.995f, 0.97f, Mathf.Clamp01(whiteA));
            _white.gameObject.SetActive(whiteA > 0.001f);

            // 揭示更大的娃娃屋。
            float revealA = Ramp(t, RevealStart, RevealFull);
            if (_reveal != null)
            {
                _revealGroup.alpha = revealA;
                _reveal.gameObject.SetActive(revealA > 0.002f);
                float rs = Mathf.Lerp(1.05f, 1f, Ramp(t, RevealStart, RevealFull + 1.4f));
                _reveal.rectTransform.localScale = new Vector3(rs, rs, 1f);
            }

            // 字幕阶段。
            float capA = 0f; string cap = "";
            if (t >= 0.8f && t < 3.05f) { cap = "所有的钱，凝成一把钥匙"; capA = Ramp(t, 0.8f, 1.15f) * (1f - Ramp(t, 2.75f, 3.05f)); }
            else if (t >= 3.15f && t < 4.15f) { cap = "钥匙飞向大门"; capA = Ramp(t, 3.15f, 3.4f) * (1f - Ramp(t, 3.85f, 4.12f)); }
            else if (t >= 4.35f && t < 5.8f) { cap = "门开了……"; capA = Ramp(t, 4.35f, 4.65f) * (1f - Ramp(t, 5.4f, 5.8f)); }
            if (capA > 0.002f) { SetCaption(cap); _captionGroup.alpha = capA; if (!_captionGroup.gameObject.activeSelf) _captionGroup.gameObject.SetActive(true); }
            else if (_captionGroup != null && _captionGroup.gameObject.activeSelf) _captionGroup.gameObject.SetActive(false);

            // 整层淡出回游戏 HUD。
            if (_rootGroup != null) _rootGroup.alpha = 1f - Ramp(t, FadeOutStart, FadeOutEnd);

            // 过场音效只响一次。
            if (t >= RevealStart && !_victorySfx) { _victorySfx = true; ProceduralAudioEngine.Instance?.PlayVictory(); }
        }

        private void Finish()
        {
            if (_finished) return;
            _finished = true; EndingCompleted = true; IsPlaying = false; Elapsed = Total; Phase = "done";
            if (_door != null && !_door.IsOpen) _door.Open();
            if (_player != null && _player.EndingPoseActive) _player.EndEndingPose();
            var cb = _onFinished; _onFinished = null;
            if (cb != null) cb();
        }

        private void OnDestroy()
        {
            if (_player != null && _player.EndingPoseActive) _player.EndEndingPose();
        }
    }
}
