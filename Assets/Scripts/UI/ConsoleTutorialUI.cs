using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace CatchDoll.UI
{
    /// <summary>
    /// 首次从自由区按 F 进入操控台时的三步新手教学：
    /// 蓝兔娃娃依次蹦到左下轮盘 / 下方下爪按钮 / 右下开盒商店入口旁，逐步说明操作；
    /// 前两步只能点「下一步」，最后一步点「知道了」写入已看标记，或点「再看一遍」从第 1 步重看。
    /// 仅由 GameHUDController.TryShowClawTutorial 创建；不进入玩家包以外的测试逻辑。
    /// </summary>
    public sealed class ConsoleTutorialUI : MonoBehaviour
    {
        public const int StepCount = 3;
        public const string NextButtonName = "TutorialNext";
        public const string DoneButtonName = "TutorialDone";
        public const string ReplayButtonName = "TutorialReplay";

        public static readonly string[] StepTexts =
        {
            "WASD或者滑动左下角轮盘选择抓取位置",
            "按空格或者点击下方按钮开始抓取，可再按一次提前结束抓取",
            "按Tab或者点击右下角打开商店，可以抽卡或者进行强化"
        };

        public bool IsPlaying { get; private set; }
        public int CurrentStep => _step;
        public string CurrentTip => StepTexts[Mathf.Clamp(_step, 0, StepCount - 1)];
        public RectTransform CurrentTarget => _targets != null ? _targets[Mathf.Clamp(_step, 0, StepCount - 1)] : null;
        public RectTransform DollRect => _dollRt;
        public RectTransform BubbleRect => _bubbleRt;
        public RectTransform HighlightRing => _ringRt;

        private RectTransform _overlay, _dollRt, _dollShadowRt, _dollGlowRt, _bubbleRt, _glowRt, _ringRt;
        private Image _dollImg, _dollGlowImg, _dollShadowImg, _glowImg, _ringImg;
        private CanvasGroup _bubbleGroup;
        private TMP_Text _bodyText, _stepText;
        private Button _nextBtn, _doneBtn, _replayBtn;
        private RectTransform[] _targets;
        private Action<bool> _onClosed;
        private int _step;
        private float _age;

        public void Begin(Transform canvasRoot, RectTransform wheelTarget, RectTransform dropTarget, RectTransform shopTarget, Action<bool> onClosed)
        {
            _targets = new[] { wheelTarget, dropTarget, shopTarget };
            _onClosed = onClosed;
            IsPlaying = true;
            Build(canvasRoot);
            _step = 0;
            _age = 0f;
            RefreshStep();
        }

        /// <summary>强制退出（例如测试/流程被外部切换）：不写已看标记。</summary>
        public void Cancel()
        {
            if (!IsPlaying && _onClosed == null) { Destroy(gameObject); return; }
            IsPlaying = false;
            var cb = _onClosed; _onClosed = null;
            cb?.Invoke(false);
            Destroy(gameObject);
        }

        private static RectTransform CenterRect(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var rt = GalleryUI.Node(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Image AddImage(RectTransform rt, Sprite sprite, Color color, bool preserveAspect = false, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.type = Image.Type.Simple; img.preserveAspect = preserveAspect;
            img.color = color; img.raycastTarget = raycast;
            return img;
        }

        private void Build(Transform canvasRoot)
        {
            _overlay = (RectTransform)transform;
            GalleryUI.Stretch(_overlay);
            _overlay.SetAsLastSibling();

            var backdrop = GalleryUI.Panel(_overlay, "TutorialBackdrop", new Color(0.16f, 0.10f, 0.08f, 0.34f));
            backdrop.sprite = null; backdrop.type = Image.Type.Simple; backdrop.raycastTarget = true;
            GalleryUI.Stretch(backdrop.rectTransform);

            // 目标按钮的暖色光晕 + 描边高亮圈。
            _glowRt = CenterRect(_overlay, "TutorialTargetGlow", Vector2.zero, new Vector2(10f, 10f));
            _glowImg = AddImage(_glowRt, GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Butter, 0.24f));
            _ringRt = CenterRect(_overlay, "TutorialTargetRing", Vector2.zero, new Vector2(10f, 10f));
            _ringImg = AddImage(_ringRt, GachaVisualStyle.Ring, GalleryUI.A(GalleryUI.Butter, 0.96f));

            // 蓝兔娃娃：与开场/结尾同一张 GachaVisualStyle.PlushDollIcon。
            _dollGlowRt = CenterRect(_overlay, "TutorialDollGlow", Vector2.zero, new Vector2(10f, 10f));
            _dollGlowImg = AddImage(_dollGlowRt, GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Butter, 0.28f));
            _dollShadowRt = CenterRect(_overlay, "TutorialDollShadow", Vector2.zero, new Vector2(10f, 10f));
            _dollShadowImg = AddImage(_dollShadowRt, GachaVisualStyle.Disc, GalleryUI.A(GalleryUI.Cocoa, 0.28f));
            _dollRt = CenterRect(_overlay, "TutorialDoll", Vector2.zero, new Vector2(180f, 180f));
            _dollImg = AddImage(_dollRt, GachaVisualStyle.PlushDollIcon, Color.white, true);

            // 奶油贴纸气泡：投影 + 粉边 + 奶油纸面 + 光泽条。
            _bubbleRt = CenterRect(_overlay, "TutorialBubble", Vector2.zero, new Vector2(600f, 280f));
            _bubbleGroup = _bubbleRt.gameObject.AddComponent<CanvasGroup>();
            _bubbleGroup.alpha = 0f; _bubbleGroup.interactable = true; _bubbleGroup.blocksRaycasts = true;
            var shadow = GalleryUI.Shadow(_bubbleRt, "TutorialBubbleShadow", GalleryUI.A(GalleryUI.Cocoa, 0.30f));
            GalleryUI.Stretch(shadow.rectTransform);
            GalleryUI.Expand(shadow.rectTransform, 14f, 9f);
            var frame = GalleryUI.Panel(_bubbleRt, "TutorialBubbleFrame", GalleryUI.PinkMid);
            GalleryUI.Stretch(frame.rectTransform);
            var body = GalleryUI.Panel(frame.transform, "TutorialBubbleBody", GalleryUI.CreamWhite);
            GalleryUI.Stretch(body.rectTransform, 3f, 3f, 3f, 3f);
            var gloss = GalleryUI.ArtLayer(body.transform, "TutorialBubbleGloss", GachaVisualStyle.GlossBand, new Color(1f, 1f, 1f, 0.5f), 0.012f, 0.55f, 0.988f, 0.985f);
            gloss.raycastTarget = false;

            var pill = GalleryUI.Panel(body.transform, "TutorialStepPill", GalleryUI.Butter, false, true);
            GalleryUI.Place(pill.rectTransform, 0.05f, 0.842f, 0.225f, 0.955f);
            _stepText = GalleryUI.Number(pill.transform, "TutorialStepText", "", 20, GalleryUI.Cocoa, TextAlignmentOptions.Center, false);
            GalleryUI.Stretch(_stepText.rectTransform, 6f, 0f, 6f, 0f);

            _bodyText = GalleryUI.Text(body.transform, "TutorialText", "", 27, GalleryUI.Cocoa, TextAlignmentOptions.TopLeft, false, true);
            GalleryUI.Place(_bodyText.rectTransform, 0.055f, 0.27f, 0.945f, 0.82f);
            _bodyText.enableAutoSizing = true;
            _bodyText.fontSizeMin = 15f;
            _bodyText.fontSizeMax = 27f;
            _bodyText.enableWordWrapping = true;
            _bodyText.overflowMode = TextOverflowModes.Ellipsis;

            _nextBtn = GalleryUI.Button(body.transform, NextButtonName, "下一步", true, 24f, true);
            GalleryUI.Place((RectTransform)_nextBtn.transform, 0.545f, 0.062f, 0.945f, 0.245f);
            _nextBtn.onClick.AddListener(OnNext);

            _doneBtn = GalleryUI.Button(body.transform, DoneButtonName, "知道了", true, 24f, true);
            GalleryUI.Place((RectTransform)_doneBtn.transform, 0.53f, 0.062f, 0.945f, 0.245f);
            _doneBtn.onClick.AddListener(OnDone);

            _replayBtn = GalleryUI.Button(body.transform, ReplayButtonName, "再看一遍", false, 21f, true);
            GalleryUI.Place((RectTransform)_replayBtn.transform, 0.055f, 0.062f, 0.49f, 0.245f);
            _replayBtn.onClick.AddListener(OnReplay);
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private void OnNext()
        {
            if (!IsPlaying || _step >= StepCount - 1) return;
            _step++;
            _age = 0f;
            RefreshStep();
        }

        private void OnReplay()
        {
            if (!IsPlaying) return;
            _step = 0;
            _age = 0f;
            RefreshStep();
        }

        private void OnDone()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            var cb = _onClosed; _onClosed = null;
            cb?.Invoke(true);
            Destroy(gameObject);
        }

        private void RefreshStep()
        {
            if (_bodyText != null)
            {
                var loc = _bodyText.GetComponent<LocalizedText>();
                if (loc != null) loc.SetSource(StepTexts[_step]); else _bodyText.text = StepTexts[_step];
            }
            if (_stepText != null) _stepText.text = (_step + 1) + " / " + StepCount;
            bool last = _step == StepCount - 1;
            if (_nextBtn != null) _nextBtn.gameObject.SetActive(!last);
            if (_doneBtn != null) _doneBtn.gameObject.SetActive(last);
            if (_replayBtn != null) _replayBtn.gameObject.SetActive(last);
            if (_bubbleGroup != null) _bubbleGroup.alpha = 0f;
            Canvas.ForceUpdateCanvases();
            ApplyLayout();
        }

        private bool GetTargetBounds(int index, out Vector2 center, out Vector2 size)
        {
            center = Vector2.zero; size = Vector2.zero;
            var min = Vector2.zero; var max = Vector2.zero;
            RectTransform t = _targets != null && index >= 0 && index < _targets.Length ? _targets[index] : null;
            if (t != null && t.gameObject.activeInHierarchy)
            {
                var corners = new Vector3[4];
                t.GetWorldCorners(corners);
                min = new Vector2(float.MaxValue, float.MaxValue);
                max = new Vector2(float.MinValue, float.MinValue);
                for (int i = 0; i < 4; i++)
                {
                    var p = (Vector2)_overlay.InverseTransformPoint(corners[i]);
                    min = Vector2.Min(min, p); max = Vector2.Max(max, p);
                }
                size = max - min; center = (min + max) * 0.5f;
                if (size.x > 8f && size.y > 8f) return true;
            }
            // 兜底：目标尚未完成布局时按 HUD 约定位置给近似矩形。
            float w = _overlay.rect.width, h = _overlay.rect.height;
            if (index == 0) { min = new Vector2(0.01f * w, 0.02f * h); max = new Vector2(0.12f * w, 0.188f * h); }
            else if (index == 1) { min = new Vector2(0.40f * w, 0.025f * h); max = new Vector2(0.60f * w, 0.10f * h); }
            else { min = new Vector2(0.90f * w, 0.035f * h); max = new Vector2(0.955f * w, 0.145f * h); }
            center = (min + max) * 0.5f; size = max - min;
            return true;
        }

        private void ApplyLayout()
        {
            if (_overlay == null) return;
            float W = _overlay.rect.width, H = _overlay.rect.height;
            if (W < 10f || H < 10f) { W = 1920f; H = 1080f; }
            float halfW = W * 0.5f, halfH = H * 0.5f;

            bool wheel = _step == 0, drop = _step == 1;
            float dollSize = Mathf.Clamp(H * 0.17f, 168f, 204f);
            float bw = Mathf.Clamp(W * 0.335f, 520f, 640f);
            float bh = Mathf.Clamp(H * 0.255f, 262f, 300f);
            float margin = 16f;

            GetTargetBounds(_step, out var tc, out var ts);
            // 第 1 / 3 步的气泡浮到下爪按钮上方，避免遮住下一个要学的操作控件；娃娃仍贴在本步目标旁。
            GetTargetBounds(1, out var dropC, out var dropS);
            float liftBubbleY = dropC.y + dropS.y * 0.5f + 26f + bh * 0.5f;
            // 高亮圈：围住对应操作控件；光晕更大更柔，脉冲由 Update 驱动。
            float ringPad = 28f;
            _ringRt.anchoredPosition = tc;
            _ringRt.sizeDelta = new Vector2(ts.x + ringPad * 2f, ts.y + ringPad * 2f);
            _glowRt.anchoredPosition = tc;
            _glowRt.sizeDelta = new Vector2(ts.x + 130f, ts.y + 130f);

            Vector2 dollPos, bubblePos;
            if (wheel)
            {
                // 第 1 步：娃娃站在左下轮盘右侧，气泡接在娃娃右边。
                dollPos = new Vector2(tc.x + ts.x * 0.5f + dollSize * 0.55f, tc.y);
                float left = dollPos.x + dollSize * 0.42f;
                bubblePos = new Vector2(left + bw * 0.5f, Mathf.Clamp(Mathf.Max(tc.y, liftBubbleY), -halfH + bh * 0.5f + margin, halfH - bh * 0.5f - margin));
            }
            else if (drop)
            {
                // 第 2 步：娃娃蹦到下爪按钮右侧；气泡在按钮正上方。
                dollPos = new Vector2(tc.x + ts.x * 0.5f + dollSize * 0.62f, tc.y + dollSize * 0.10f);
                float bottom = tc.y + ts.y * 0.5f + dollSize * 0.48f;
                bubblePos = new Vector2(tc.x, Mathf.Clamp(bottom + bh * 0.5f, -halfH + bh * 0.5f + margin, halfH - bh * 0.5f - margin));
            }
            else
            {
                // 第 3 步：娃娃站在右下礼盒入口左侧，气泡在娃娃左边。
                dollPos = new Vector2(tc.x - ts.x * 0.5f - dollSize * 0.62f, tc.y + dollSize * 0.08f);
                float right = dollPos.x - dollSize * 0.42f;
                bubblePos = new Vector2(right - bw * 0.5f, Mathf.Clamp(Mathf.Max(tc.y, liftBubbleY), -halfH + bh * 0.5f + margin, halfH - bh * 0.5f - margin));
            }

            float halfD = dollSize * 0.5f;
            // anchoredPosition 以父级中心为原点：边界是 [-W/2, W/2] / [-H/2, H/2]，不能按 0..W 的左上角坐标夹。
            dollPos.x = Mathf.Clamp(dollPos.x, -halfW + halfD + margin, halfW - halfD - margin);
            dollPos.y = Mathf.Clamp(dollPos.y, -halfH + halfD + margin, halfH - halfD - margin);
            bubblePos.x = Mathf.Clamp(bubblePos.x, -halfW + bw * 0.5f + margin, halfW - bw * 0.5f - margin);
            bubblePos.y = Mathf.Clamp(bubblePos.y, -halfH + bh * 0.5f + margin, halfH - bh * 0.5f - margin);

            _dollRt.anchoredPosition = dollPos;
            _dollRt.sizeDelta = new Vector2(dollSize, dollSize);
            _dollGlowRt.anchoredPosition = dollPos + new Vector2(0f, -dollSize * 0.04f);
            _dollGlowRt.sizeDelta = new Vector2(dollSize * 1.55f, dollSize * 1.55f);
            _dollShadowRt.anchoredPosition = dollPos + new Vector2(0f, -dollSize * 0.43f);
            _dollShadowRt.sizeDelta = new Vector2(dollSize * 0.82f, dollSize * 0.22f);
            _bubbleRt.anchoredPosition = bubblePos;
            _bubbleRt.sizeDelta = new Vector2(bw, bh);
        }

        private void Update()
        {
            if (!IsPlaying) return;
            float dt = Time.unscaledDeltaTime;
            _age += dt;
            if (_bubbleGroup != null) _bubbleGroup.alpha = Mathf.Clamp01(_age / 0.16f);
            if (_dollRt != null)
            {
                float t = Mathf.Clamp01(_age / 0.36f);
                float pop = Mathf.LerpUnclamped(0.55f, 1f, EaseOutBack(t));
                _dollRt.localScale = Vector3.one * pop;
                _dollRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-12f, -3f, Mathf.Clamp01(_age / 0.28f)) + Mathf.Sin(Time.unscaledTime * 1.8f) * 1.2f);
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.0f);
            if (_ringImg != null) _ringImg.color = GalleryUI.A(GalleryUI.Butter, 0.72f + 0.26f * pulse);
            if (_ringRt != null) _ringRt.localScale = Vector3.one * (1f + 0.03f * pulse);
            if (_glowImg != null) _glowImg.color = GalleryUI.A(GalleryUI.Butter, 0.16f + 0.10f * pulse);
            if (_dollGlowImg != null) _dollGlowImg.color = GalleryUI.A(GalleryUI.Butter, 0.22f + 0.08f * pulse);
        }

        private void LateUpdate()
        {
            // 进入操控台当帧 HUD 控件可能尚未完成布局；每帧在 Canvas 布局后用真实世界角点重算目标/娃娃/气泡位置。
            if (IsPlaying && _overlay != null) ApplyLayout();
        }
    }
}
