using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatchDoll.UI
{
    /// <summary>按钮的悬停上浮与按下回弹。只改视觉缩放，不影响布局、点击范围和指针事件。</summary>
    public class CandyButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float hoverScale = 1.035f;
        public float pressScale = 0.94f;
        public float speed = 20f;
        /// <summary>可选：按钮面糖果高光/底影（悬停更亮、禁用变淡；不改布局/命中）。</summary>
        public Image gloss, shade;
        public float baseGlossAlpha = 0.5f, baseShadeAlpha = 0.25f;
        private Selectable _selectable;
        private CandyIntro _intro;
        private float _target = 1f;
        private bool _hover;

        private void Awake() { _selectable = GetComponent<Selectable>(); _intro = GetComponent<CandyIntro>(); }

        private bool Interactable { get { return _selectable == null || _selectable.interactable; } }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!Interactable) return;
            _hover = true; _target = hoverScale;
            UISound.Hover();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hover = false; _target = 1f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!Interactable || eventData.button != PointerEventData.InputButton.Left) return;
            _target = pressScale;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _target = _hover && Interactable ? hoverScale : 1f;
        }

        private void OnDisable()
        {
            _hover = false; _target = 1f;
            transform.localScale = Vector3.one;
            if (gloss != null) { var c = gloss.color; c.a = baseGlossAlpha; gloss.color = c; }
            if (shade != null) { var c = shade.color; c.a = baseShadeAlpha; shade.color = c; }
        }

        private void Update()
        {
            if (!Interactable) { _hover = false; _target = 1f; }
            if (gloss != null)
            {
                var c = gloss.color;
                c.a = Mathf.Clamp01(baseGlossAlpha * (Interactable ? (_hover ? 1.22f : 1f) : 0.34f));
                gloss.color = c;
            }
            if (shade != null)
            {
                var c = shade.color;
                c.a = Mathf.Clamp01(baseShadeAlpha * (Interactable ? (_hover ? 0.82f : 1f) : 0.60f));
                shade.color = c;
            }
            // 入场弹入期间（CandyIntro 未结束）不接管 localScale，避免与入场缩放互相拉扯。
            if (_intro == null) _intro = GetComponent<CandyIntro>();
            if (_intro != null && !_intro.Finished) return;
            float current = transform.localScale.x;
            if (Mathf.Abs(current - _target) < 0.0005f)
            {
                if (!Mathf.Approximately(current, _target)) transform.localScale = Vector3.one * _target;
                return;
            }
            float next = Mathf.Lerp(current, _target, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
            transform.localScale = new Vector3(next, next, 1f);
        }
    }
}
