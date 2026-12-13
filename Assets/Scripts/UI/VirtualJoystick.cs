using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CatchDoll.UI
{
    /// <summary>
    /// 屏幕左下角丝滑虚拟摇杆，支持鼠标拖拽与触屏操控天车
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform background;
        public RectTransform handle;
        public float maxRadius = 46f;

        public Vector2 Direction { get; private set; }
        public event Action<Vector2> OnDirectionChanged;

        public void OnPointerDown(PointerEventData eventData) => UpdateStick(eventData);
        public void OnDrag(PointerEventData eventData) => UpdateStick(eventData);

        public void OnPointerUp(PointerEventData eventData) => ResetInput();

        // 隐藏/弹窗打断拖拽时也必须归零，不能等待已经无法收到的 PointerUp。
        public void ResetInput()
        {
            Direction = Vector2.zero;
            if (handle != null) handle.anchoredPosition = Vector2.zero;
            OnDirectionChanged?.Invoke(Direction);
        }

        private void OnDisable() => ResetInput();

        private void UpdateStick(PointerEventData eventData)
        {
            if (background == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, eventData.pressEventCamera, out var localPos))
            {
                Vector2 clamped = Vector2.ClampMagnitude(localPos, maxRadius);
                if (handle != null) handle.anchoredPosition = clamped;
                Direction = clamped / Mathf.Max(1f, maxRadius);
                OnDirectionChanged?.Invoke(Direction);
            }
        }
    }
}
