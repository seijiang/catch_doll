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
        private Selectable _selectable;
        private float _target = 1f;
        private bool _hover;

        private void Awake() { _selectable = GetComponent<Selectable>(); }

        private bool Interactable { get { return _selectable == null || _selectable.interactable; } }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!Interactable) return;
            _hover = true; _target = hoverScale;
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
        }

        private void Update()
        {
            if (!Interactable) { _hover = false; _target = 1f; }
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
