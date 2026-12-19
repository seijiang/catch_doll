using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatchDoll.UI
{
    /// <summary>把提示气泡放到鼠标旁并夹在画布内（屏幕边缘自动翻转）；气泡挂在全屏 HoverTipLayer 下。</summary>
    internal static class CursorTipPlacement
    {
        public static void Place(GameObject tip, Vector2 screenPos)
        {
            if (tip == null) return;
            var rt = tip.transform as RectTransform;
            if (rt == null || rt.parent == null) return;
            var parent = rt.parent as RectTransform;
            if (parent == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPos, null, out var local)) return;
            Vector2 cursor = local + new Vector2(parent.rect.width * parent.pivot.x, parent.rect.height * parent.pivot.y);
            float pw = parent.rect.width, ph = parent.rect.height;
            float w = rt.rect.width > 1f ? rt.rect.width : rt.sizeDelta.x;
            float h = rt.rect.height > 1f ? rt.rect.height : rt.sizeDelta.y;
            if (pw <= 1f || ph <= 1f) { rt.anchoredPosition = cursor; return; }
            const float margin = 12f, offset = 14f;
            float left = cursor.x + offset;
            if (left + w > pw - margin) left = cursor.x - offset - w;
            left = Mathf.Clamp(left, margin, Mathf.Max(margin, pw - w - margin));
            float top = cursor.y - offset;
            if (top - h < margin) top = cursor.y + offset + h;
            top = Mathf.Clamp(top, margin + h, Mathf.Max(margin + h, ph - margin));
            rt.anchoredPosition = new Vector2(left, top);
        }
    }

    /// <summary>
    /// 十连禁用时的悬停提示：仅当 OpenTen 不可用时，悬停 0.3s 后在鼠标旁显示奶油小气泡 TenTip（全屏 HoverTipLayer 下，随鼠标、避让屏幕边）；
    /// 移出 / 按钮恢复可用 / 面板隐藏即取消或隐藏。按钮 CanvasGroup 保持 blocksRaycasts=true，禁用态仍能接收 Pointer 事件。
    /// </summary>
    public class TenHoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
    {
        public Button button;
        public GameObject tip;
        public float delaySeconds = 0.3f;
        public bool CanShow { get { return button != null && !button.interactable; } }
        private bool _hovering, _pending, _shown;
        private float _enterAt;
        private Vector2 _lastScreen;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!CanShow) return;
            _hovering = true; _pending = true; _shown = false;
            _enterAt = Time.unscaledTime;
            _lastScreen = eventData != null ? eventData.position : (Vector2)Input.mousePosition;
        }
        public void OnPointerMove(PointerEventData eventData)
        {
            if (!_hovering) return;
            _lastScreen = eventData != null ? eventData.position : (Vector2)Input.mousePosition;
            if (_shown && tip != null && tip.activeSelf) CursorTipPlacement.Place(tip, _lastScreen);
        }
        public void OnPointerExit(PointerEventData eventData) { _hovering = false; HideTip(); }
        private void Update()
        {
            if (!_hovering || !_pending) return;
            if (!CanShow) { _pending = false; HideTip(); return; }
            if (Time.unscaledTime - _enterAt < delaySeconds) return;
            _pending = false;
            ShowTip();
        }
        public void ShowTip()
        {
            if (tip == null || !CanShow) return;
            _shown = true;
            if (!tip.activeSelf) tip.SetActive(true);
            CursorTipPlacement.Place(tip, _lastScreen);
        }
        public void HideTip()
        {
            _pending = false; _shown = false;
            if (tip != null && tip.activeSelf) tip.SetActive(false);
        }
        /// <summary>测试/截图用：跳过 0.3s 延迟，直接在指定屏幕坐标显示（真实鼠标路径仍是悬停延迟后显示）。</summary>
        public void ForceShowNow(Vector2 screenPos)
        {
            if (!CanShow) return;
            _hovering = true; _pending = false;
            _lastScreen = screenPos;
            ShowTip();
        }
        private void OnDisable() { _hovering = false; _pending = false; _shown = false; if (tip != null && tip.activeSelf) tip.SetActive(false); }
    }
}

namespace CatchDoll.UI
{
    /// <summary>通用 hover 说明（文字/图标均可）：悬停 0.3s 后在鼠标旁显示（全屏 HoverTipLayer 下，随鼠标、避让屏幕边）；移出/禁用即隐藏。</summary>
    public class TipHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
    {
        public GameObject tip;
        public float delaySeconds = 0.3f;
        private bool _hovering, _pending, _shown;
        private float _enterAt;
        private Vector2 _lastScreen;

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovering = true; _pending = true; _shown = false;
            _enterAt = Time.unscaledTime;
            _lastScreen = eventData != null ? eventData.position : (Vector2)Input.mousePosition;
        }
        public void OnPointerMove(PointerEventData eventData)
        {
            if (!_hovering) return;
            _lastScreen = eventData != null ? eventData.position : (Vector2)Input.mousePosition;
            if (_shown && tip != null && tip.activeSelf) CursorTipPlacement.Place(tip, _lastScreen);
        }
        public void OnPointerExit(PointerEventData eventData) { _hovering = false; HideTip(); }
        private void Update()
        {
            if (!_hovering || !_pending) return;
            if (Time.unscaledTime - _enterAt < delaySeconds) return;
            _pending = false;
            ShowTip();
        }
        public void ShowTip()
        {
            if (tip == null) return;
            _shown = true;
            if (!tip.activeSelf) tip.SetActive(true);
            CursorTipPlacement.Place(tip, _lastScreen);
        }
        public void HideTip()
        {
            _pending = false; _shown = false;
            if (tip != null && tip.activeSelf) tip.SetActive(false);
        }
        /// <summary>测试/截图用：跳过 0.3s 延迟，直接在指定屏幕坐标显示。</summary>
        public void ForceShowNow(Vector2 screenPos)
        {
            _hovering = true; _pending = false;
            _lastScreen = screenPos;
            ShowTip();
        }
        private void OnDisable() { _hovering = false; _pending = false; _shown = false; if (tip != null && tip.activeSelf) tip.SetActive(false); }
    }
}
