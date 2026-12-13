using UnityEngine;
using UnityEngine.UI;

namespace CatchDoll.UI
{
    /// <summary>按实际视口计算列数。只改变网格格宽，不与 ContentSizeFitter 争夺高度。</summary>
    public class GalleryResponsiveGrid : MonoBehaviour
    {
        public RectTransform viewport;
        public GridLayoutGroup grid;
        public float preferredWidth = 226f;
        public float maxCellWidth; // 默认不限制；网页式抽卡卡阵居中，避免宽屏把卡片拉满。
        public float aspect = 0.7f;
        public float fixedHeight;
        public int maxColumns = 6;
        public bool fitTwoRows;
        public bool singleFeature;
        private Vector2 _lastSize;
        private int _lastCount = -1;

        public void Reflow()
        {
            if (viewport == null || grid == null || viewport.rect.width <= 1) return;
            float width = Mathf.Max(1, viewport.rect.width - grid.padding.horizontal);
            int count = transform.childCount;
            int columns = Mathf.Clamp(Mathf.FloorToInt((width + grid.spacing.x) / (preferredWidth + grid.spacing.x)), 1, maxColumns);
            columns = Mathf.Min(columns, Mathf.Max(1, count));
            if (fitTwoRows && count > 1 && count <= 10)
                columns = Mathf.Min(columns, Mathf.CeilToInt(count / 2f));
            float cellWidth = (width - grid.spacing.x * (columns - 1)) / columns;
            if (singleFeature && count == 1)
            {
                cellWidth = Mathf.Min(470, width, Mathf.Max(180, viewport.rect.height - grid.padding.vertical) * aspect);
                columns = 1;
            }
            if (maxCellWidth > 0) cellWidth = Mathf.Min(cellWidth, maxCellWidth);
            float height = fixedHeight > 0 ? fixedHeight : cellWidth / Mathf.Max(0.1f, aspect);
            if (fitTwoRows && count > 1 && count <= 10 && columns >= Mathf.CeilToInt(count / 2f))
            {
                float availableHeight = (viewport.rect.height - grid.padding.vertical - grid.spacing.y) / 2f;
                if (availableHeight >= 205) { height = Mathf.Min(height, availableHeight); cellWidth = height * aspect; }
            }
            if (singleFeature)
            {
                // 顶锚内容仍按实际高度滚动；单张用上留白居中，不挪动整个ScrollRect。
                var padding = grid.padding;
                padding.top = count == 1 ? Mathf.Max(16, Mathf.RoundToInt((viewport.rect.height - height) * .5f)) : 16;
                grid.padding = padding;
            }
            grid.constraintCount = columns;
            grid.cellSize = new Vector2(cellWidth, height);
            _lastSize = viewport.rect.size;
            _lastCount = count;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }

        private void LateUpdate()
        {
            if (viewport != null && (_lastSize != viewport.rect.size || _lastCount != transform.childCount)) Reflow();
        }
        private void OnEnable() { _lastCount = -1; }
    }
}
