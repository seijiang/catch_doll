using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatchDoll.UI
{
    /// <summary>
    /// 十连禁用时的悬停提示（不占底部、不常驻）：仅当 OpenTen 不可用时悬停显示奶油小气泡 TenTip，移出/禁用即隐藏。
    /// 按钮 CanvasGroup 保持 blocksRaycasts=true，因此禁用态仍能接收 Pointer 事件；不改按钮布局/几何。
    /// </summary>
    public class TenHoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Button button;
        public GameObject tip;
        public bool CanShow { get { return button != null && !button.interactable; } }
        public void ShowTip() { if (tip != null && !tip.activeSelf) tip.SetActive(true); }
        public void HideTip() { if (tip != null && tip.activeSelf) tip.SetActive(false); }
        public void OnPointerEnter(PointerEventData eventData) { if (CanShow) ShowTip(); }
        public void OnPointerExit(PointerEventData eventData) { HideTip(); }
        private void OnDisable() { HideTip(); }
    }
}

namespace CatchDoll.UI
{
    /// <summary>通用 hover 说明（文字/图标均可）：进入显示 tip，移出/禁用隐藏；不改节点 active 语义、不阻挡按钮。</summary>
    public class TipHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public GameObject tip;
        public void ShowTip() { if (tip != null && !tip.activeSelf) tip.SetActive(true); }
        public void HideTip() { if (tip != null && tip.activeSelf) tip.SetActive(false); }
        public void OnPointerEnter(PointerEventData eventData) { ShowTip(); }
        public void OnPointerExit(PointerEventData eventData) { HideTip(); }
        private void OnDisable() { HideTip(); }
    }
}
