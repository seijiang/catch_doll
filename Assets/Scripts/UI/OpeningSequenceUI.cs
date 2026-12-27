using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Audio;
using CatchDoll.Data;

namespace CatchDoll.UI
{
    /// <summary>
    /// 首次新存档的第一人称开场：躺地睁眼 → 两句独白 → 蓝兔砰然出现 → 三句旁白 → 消失。
    /// 左键只结束正在显示的一句。Esc / 空格 / 回车跳过整段开场。
    /// </summary>
    public sealed class OpeningSequenceUI : MonoBehaviour
    {
        public const string OpeningSeenPrefKey = "CatchDoll_OpeningSeen_v1";
        private const float AppearTime = 4.0f;
        private const float VanishTime = 10.65f;
        private const float FinishTime = 11.05f;

        private static readonly string[] Lines =
        {
            "这是哪？",
            "我怎么在这？",
            "欢迎来到巨型娃娃屋",
            "只有赚到一个亿才能离开哦",
            "往前走看看吧"
        };
        private static readonly float[] LineStart = { 1.15f, 2.75f, 4.15f, 6.45f, 8.85f };
        private static readonly float[] LineEnd = { 2.55f, 3.85f, 6.25f, 8.65f, 10.55f };

        private RectTransform _root;
        private Image _topLid, _bottomLid, _blackout, _endFade;
        private RectTransform _rabbitSlot;
        private Image _rabbit, _popRing;
        private CanvasGroup _rabbitGroup;
        private CanvasGroup _captionGroup;
        private TMP_Text _subtitle, _skipLabel;
        private readonly List<RectTransform> _sparks = new List<RectTransform>();
        private readonly List<Image> _sparkImages = new List<Image>();
        private Texture2D _topTex, _bottomTex;
        private Sprite _topSprite, _bottomSprite;

        private Action _onFinished;
        private bool _playing, _finished;
        private float _elapsed;
        private int _shownLine = -1;
        private bool _appearFx, _vanishFx;

        public bool IsPlaying => _playing;
        public float Elapsed => _elapsed;
        public string CurrentSubtitle => _shownLine >= 0 && _shownLine < Lines.Length ? Lines[_shownLine] : "";
        public string DisplayedSubtitle => _subtitle != null ? _subtitle.text : "";
        public bool NarratorVisible => _rabbitSlot != null && _rabbitSlot.gameObject.activeSelf;

        private static bool IsQaProcess()
        {
            try { return Array.IndexOf(Environment.GetCommandLineArgs(), "-fairqa") >= 0; } catch { return false; }
        }
        private static bool IsPreview()
        {
            try
            {
                foreach (var arg in Environment.GetCommandLineArgs())
                    if (arg != null && arg.StartsWith("-opening", StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        /// <summary>当前安装首次开始游戏时播放一次（保留旧存档），看过或跳过即记录；测试流程（除非 -openingpreview）不播放。</summary>
        public static bool ShouldPlay(GameStore store)
        {
            if (store != null && store.State.escaped) return false;
            if (IsPreview()) return true;
            if (PlayerPrefs.GetInt(OpeningSeenPrefKey, 0) == 1) return false;
            if (IsQaProcess()) return false;
            return true;
        }
        public static void MarkSeen()
        {
            PlayerPrefs.SetInt(OpeningSeenPrefKey, 1);
            PlayerPrefs.Save();
        }
        public static void ResetSeenForTests()
        {
            PlayerPrefs.DeleteKey(OpeningSeenPrefKey);
            PlayerPrefs.Save();
        }

        public void Begin(Transform canvasRoot, Action onFinished)
        {
            _onFinished = onFinished;
            _elapsed = _skippedTime = 0f; _shownLine = -1;
            _appearFx = false; _vanishFx = false;
            _playing = true; _finished = false;
            Build(canvasRoot);
            Apply(0f);
        }

        private Sprite MakeLidSprite(bool top)
        {
            const int w = 8, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.name = top ? "OpeningEyelidTop" : "OpeningEyelidBottom";
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float u = y / (float)(h - 1);
                float a = top ? Mathf.SmoothStep(0f, 1f, u) : Mathf.SmoothStep(0f, 1f, 1f - u);
                for (int x = 0; x < w; x++) px[y * w + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            if (top) _topTex = tex; else _bottomTex = tex;
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private void Build(Transform canvasRoot)
        {
            var go = new GameObject("OpeningSequence", typeof(RectTransform));
            _root = (RectTransform)go.transform;
            _root.SetParent(canvasRoot, false);
            GalleryUI.Stretch(_root);
            _root.SetAsLastSibling();

            // 暗角只做氛围底；真实第一人称场景由相机渲染，眼睑在其上。
            GalleryUI.ArtLayer(_root, "OpeningVignette", GachaVisualStyle.Vignette, new Color(0.04f, 0.03f, 0.05f, 0.30f), 0f, 0f, 1f, 1f);

            _topSprite = MakeLidSprite(true);
            _bottomSprite = MakeLidSprite(false);
            _topLid = MakeLid("EyelidTop", _topSprite);
            _bottomLid = MakeLid("EyelidBottom", _bottomSprite);

            _blackout = GalleryUI.Panel(_root, "OpeningBlackout", Color.black, false, false);
            _blackout.sprite = null; _blackout.type = Image.Type.Simple; _blackout.raycastTarget = false;
            GalleryUI.Stretch(_blackout.rectTransform);

            // 蓝兔旁白：从右侧砰然弹出，悬浮在前方，随后砰然消失。
            _rabbitSlot = GalleryUI.Node(_root, "OpeningNarratorSlot");
            _rabbitSlot.anchorMin = _rabbitSlot.anchorMax = new Vector2(0.755f, 0.56f);
            _rabbitSlot.pivot = new Vector2(0.5f, 0.5f);
            _rabbitSlot.sizeDelta = new Vector2(440f, 440f);
            _rabbitSlot.anchoredPosition = Vector2.zero;
            _rabbitGroup = _rabbitSlot.gameObject.AddComponent<CanvasGroup>();
            _popRing = GalleryUI.ArtLayer(_rabbitSlot, "OpeningPopRing", GachaVisualStyle.Ring, new Color(1f, 0.84f, 0.36f, 0f), 0.02f, 0.02f, 0.98f, 0.98f);
            _popRing.preserveAspect = true;
            _rabbit = GalleryUI.ArtLayer(_rabbitSlot, "OpeningNarrator", GachaVisualStyle.PlushDollIcon, Color.white, 0.08f, 0.08f, 0.92f, 0.92f);
            _rabbit.preserveAspect = true;
            _rabbitSlot.gameObject.SetActive(false);

            for (int i = 0; i < 8; i++)
            {
                var spark = GalleryUI.Node(_root, "OpeningSpark_" + i);
                spark.anchorMin = spark.anchorMax = new Vector2(0.755f, 0.56f);
                spark.sizeDelta = new Vector2(26f, 26f);
                var img = spark.gameObject.AddComponent<Image>();
                img.sprite = GachaVisualStyle.Star; img.type = Image.Type.Simple; img.preserveAspect = true; img.raycastTarget = false;
                img.color = new Color(1f, 0.87f, 0.46f, 0f);
                _sparks.Add(spark); _sparkImages.Add(img);
            }

            // 底部字幕：足够宽的深可可胶囊，保证中英文都清晰不换行。
            var cap = GalleryUI.Panel(_root, "OpeningCaptionBack", new Color(0.075f, 0.065f, 0.12f, 0.85f), false, true);
            GalleryUI.Place(cap.rectTransform, 0.14f, 0.068f, 0.86f, 0.174f);
            _captionGroup = cap.gameObject.AddComponent<CanvasGroup>();
            _subtitle = GalleryUI.Text(cap.transform, "OpeningSubtitle", "", 39f, GalleryUI.CreamWhite, TextAlignmentOptions.Center, false, false);
            _subtitle.fontSizeMin = 21f;
            GalleryUI.Stretch(_subtitle.rectTransform, 20f, 6f, 20f, 6f);
            _subtitle.text = "";
            cap.gameObject.SetActive(false);
            _skipLabel = GalleryUI.Text(_root, "OpeningSkip", "跳过 · Esc", 24f, new Color(1f, 0.97f, 0.90f, 0.92f), TextAlignmentOptions.MidlineRight, false, false);
            GalleryUI.Place(_skipLabel.rectTransform, 0.72f, 0.93f, 0.972f, 0.985f);

            _endFade = GalleryUI.Panel(_root, "OpeningEndFade", new Color(0f, 0f, 0f, 0f), false, false);
            _endFade.sprite = null; _endFade.type = Image.Type.Simple; _endFade.raycastTarget = false;
            GalleryUI.Stretch(_endFade.rectTransform);
            _endFade.gameObject.SetActive(false);
        }

        private Image MakeLid(string name, Sprite sprite)
        {
            var rt = GalleryUI.Node(_root, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.type = Image.Type.Simple; img.color = Color.white; img.raycastTarget = false;
            rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return img;
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        /// <summary>眼睛开合：闭眼 → 缓慢睁开一点 → 眨眼 → 完全睁开并起身。</summary>
        private static float EyelidOpen(float t)
        {
            if (t < 0.28f) return 0f;
            if (t < 0.86f) return Mathf.SmoothStep(0f, 0.30f, (t - 0.28f) / 0.58f);
            if (t < 1.16f) return Mathf.SmoothStep(0.30f, 0.035f, (t - 0.86f) / 0.30f);
            if (t < 1.27f) return 0.035f;
            if (t < 2.12f) return Mathf.SmoothStep(0.035f, 1f, (t - 1.27f) / 0.85f);
            return 1f;
        }

        private void Apply(float t)
        {
            float waking = t - _skippedTime;
            float open = EyelidOpen(waking);
            float top = 0.5f + 0.5f * open;
            float bottom = 0.5f - 0.5f * open;
            if (_topLid != null)
            {
                var rt = _topLid.rectTransform;
                rt.anchorMin = new Vector2(0f, top); rt.anchorMax = new Vector2(1f, 1f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            if (_bottomLid != null)
            {
                var rt = _bottomLid.rectTransform;
                rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, bottom);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            if (_blackout != null)
            {
                var c = _blackout.color;
                c.a = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(open / 0.82f));
                _blackout.color = c;
            }
            var player = CatchDoll.GameBootstrap.Instance != null ? CatchDoll.GameBootstrap.Instance.firstPersonPlayer : null;
            if (player != null) player.SetOpeningProgress(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((waking - 0.30f) / 1.80f)));

            UpdateCaption(t);

            // 蓝兔登场：从右侧缩入 + 回弹 + 星屑/光环。
            float appearAge = t - AppearTime;
            if (appearAge >= 0f && t < VanishTime + 0.24f)
            {
                if (!_appearFx)
                {
                    _appearFx = true; _rabbitSlot.gameObject.SetActive(true);
                    _rabbitGroup.alpha = 1f;
                    ProceduralAudioEngine.Instance?.PlayBurst(4);
                    UISound.RareStinger(3);
                }
                float pop = appearAge < 0.32f ? Mathf.Clamp01(appearAge / 0.32f) : 1f;
                float scale = pop < 1f ? Mathf.Max(0.01f, EaseOutBack(pop)) : 1f;
                float bob = Mathf.Sin(Mathf.Max(0f, appearAge - 0.15f) * 2.3f) * 8f;
                float tilt = Mathf.Sin(Mathf.Max(0f, appearAge - 0.15f) * 1.6f) * 3.2f;
                _rabbitSlot.localScale = Vector3.one * Mathf.LerpUnclamped(0.18f, 1f, scale);
                _rabbitSlot.anchoredPosition = new Vector2(65f * (1f-scale), bob - 96f * (1f-scale));
                _rabbitSlot.localRotation = Quaternion.Euler(0f, 0f, tilt);
                float ringAge = appearAge;
                if (ringAge < 0.55f)
                {
                    float u = Mathf.Clamp01(ringAge / 0.55f);
                    _popRing.color = new Color(1f, 0.84f, 0.36f, (1f - u) * 0.95f);
                    _popRing.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.55f, u);
                    _popRing.gameObject.SetActive(true);
                }
                else if (_popRing != null) _popRing.gameObject.SetActive(false);
                UpdateSparks(appearAge);
            }
            else
            {
                if (_rabbitSlot != null && _rabbitSlot.gameObject.activeSelf) _rabbitSlot.gameObject.SetActive(false);
                for (int i = 0; i < _sparkImages.Count; i++) if (_sparkImages[i] != null) _sparkImages[i].color = new Color(1f, 0.87f, 0.46f, 0f);
            }

            // 蓝兔消失：砰的一声 + 缩小淡出。
            float vanishAge = t - VanishTime;
            if (vanishAge >= 0f)
            {
                if (!_vanishFx)
                {
                    _vanishFx = true;
                    ProceduralAudioEngine.Instance?.PlayBurst(3);
                    _rabbitGroup.alpha = 1f;
                    _popRing.color = new Color(1f, 0.84f, 0.36f, 0.9f);
                    _popRing.rectTransform.localScale = Vector3.one * 0.55f;
                    _popRing.gameObject.SetActive(true);
                }
                float u = Mathf.Clamp01(vanishAge / 0.22f);
                _rabbitSlot.localScale = Vector3.one * Mathf.Lerp(1f, 0.12f, u * u);
                _rabbitGroup.alpha = 1f - u;
                _popRing.color = new Color(1f, 0.84f, 0.36f, (1f - u) * 0.8f);
                _popRing.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.45f, u);
                if (u >= 1f) { _rabbitSlot.gameObject.SetActive(false); _popRing.gameObject.SetActive(false); }
            }

            // 收尾轻淡黑，然后进入自由区。
            if (t >= VanishTime + 0.10f && _endFade != null)
            {
                _endFade.gameObject.SetActive(true);
                float u = Mathf.Clamp01((t - (VanishTime + 0.10f)) / Mathf.Max(0.01f, FinishTime - (VanishTime + 0.10f)));
                _endFade.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, u));
            }
        }

        private void UpdateCaption(float t)
        {
            int active = -1;
            for (int i = 0; i < Lines.Length; i++)
                if (t >= LineStart[i] && t < LineEnd[i]) { active = i; break; }
            if (_captionGroup == null) return;
            if (active < 0)
            {
                if (_captionGroup.gameObject.activeSelf) _captionGroup.gameObject.SetActive(false);
                _shownLine = -1;
                return;
            }
            if (!_captionGroup.gameObject.activeSelf) _captionGroup.gameObject.SetActive(true);
            if (_shownLine != active)
            {
                _shownLine = active;
                _subtitle.GetComponent<LocalizedText>().SetSource(Dialogue(active < 2, Lines[active]));
            }
            float localIn = Mathf.Clamp01((t - LineStart[active]) / 0.12f);
            float localOut = Mathf.Clamp01((LineEnd[active] - t) / 0.12f);
            _captionGroup.alpha = Mathf.Min(localIn, localOut);
        }

        internal static string Dialogue(bool player, string line)
        {
            string name = player ? GameLocalization.T("我：") : (GameLocalization.IsEnglish ? "?:" : "?：");
            string tint = player ? "#FFDB82" : "#78E7FF";
            return $"<color={tint}><b>{name}</b></color> {GameLocalization.T(line)}";
        }

        // 只推进对白时钟，不能一点击就把起身镜头切到站立姿势。
        private float _skippedTime;
        private void AdvanceSubtitle()
        {
            if (!_playing || _shownLine < 0 || _captionGroup.alpha <= 0f) return;
            float end = LineEnd[_shownLine];
            _skippedTime += end - _elapsed;
            _elapsed = end;
            UpdateCaption(end);
        }

        private void UpdateSparks(float age)
        {
            float u = Mathf.Clamp01(age / 0.58f);
            float eased = 1f - Mathf.Pow(1f - u, 2.2f);
            for (int i = 0; i < _sparks.Count; i++)
            {
                float ang = i * (Mathf.PI * 2f / _sparks.Count) + 0.35f;
                float dist = Mathf.Lerp(70f, 300f, eased);
                _sparks[i].anchoredPosition = new Vector2(Mathf.Cos(ang) * dist, Mathf.Sin(ang) * dist);
                float alpha = Mathf.Clamp01(1f - u) * 0.95f;
                _sparkImages[i].color = new Color(1f, 0.86f, 0.42f, alpha);
                _sparks[i].localRotation = Quaternion.Euler(0f, 0f, i * 45f + age * 140f);
            }
        }

        private void Update()
        {
            if (!_playing) return;
            if (Input.GetMouseButtonDown(0)) AdvanceSubtitle();
            _elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            // 开始按钮的同一次点击不被当成跳过；0.25s 后才接受输入。
            // Esc 由 HUD.HandleEscape 统一处理，避免同一次 Esc 既跳过演出又立刻打开暂停。
            if (_elapsed > 0.25f && (Input.GetKeyDown(KeyCode.Space) ||
                Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                Skip();
                return;
            }
            Apply(_elapsed);
            if (_elapsed >= FinishTime) Finish();
        }

        public void Skip()
        {
            if (!_playing) return;
            _elapsed = FinishTime;
            Apply(_elapsed);
            Finish();
        }

        private void Finish()
        {
            if (_finished) return;
            _finished = true;
            _playing = false;
            var cb = _onFinished; _onFinished = null;
            if (_root != null) Destroy(_root.gameObject);
            if (cb != null) cb();
        }

        private void OnDestroy()
        {
            if (_topTex != null) Destroy(_topTex);
            if (_bottomTex != null) Destroy(_bottomTex);
            if (_topSprite != null) Destroy(_topSprite);
            if (_bottomSprite != null) Destroy(_bottomSprite);
        }
    }
}
