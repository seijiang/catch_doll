using UnityEngine;
using UnityEngine.UI;

namespace CatchDoll.UI
{
    /// <summary>按实际视口计算列数与格宽。只改变网格格宽，不与 ContentSizeFitter 争夺高度；多卡时铺满视口宽度。</summary>
    public class GalleryResponsiveGrid : MonoBehaviour
    {
        public RectTransform viewport;
        public GridLayoutGroup grid;
        public float preferredWidth = 230f;
        public float maxCellWidth; // 0 = 不限；抽卡多卡铺满视口，单开用 330 左右的大卡。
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
            // 单开会在顶部加居中留白；每次重排先把顶部留白归到基线 12，避免上一批的留白影响这一批的高度预算。
            if (singleFeature)
            {
                var basePadding = grid.padding;
                if (basePadding.top != 12) { basePadding.top = 12; grid.padding = basePadding; }
            }
            float width = Mathf.Max(1, viewport.rect.width - grid.padding.horizontal);
            int count = transform.childCount;
            int columns = Mathf.Clamp(Mathf.FloorToInt((width + grid.spacing.x) / (preferredWidth + grid.spacing.x)), 1, maxColumns);
            columns = Mathf.Min(columns, Mathf.Max(1, count));
            if (fitTwoRows && count > 1 && count <= 10)
                columns = Mathf.Min(columns, Mathf.CeilToInt(count / 2f));
            float cellWidth = (width - grid.spacing.x * (columns - 1)) / columns;
            if (singleFeature && count == 1)
            {
                // 单开大卡：宽度优先落在 280–340 区间，同时不能高过视口可容纳的高度。
                float cap = maxCellWidth > 0 ? maxCellWidth : 470f;
                float heightBudget = Mathf.Max(180f, viewport.rect.height - grid.padding.vertical) * aspect;
                cellWidth = Mathf.Min(cap, width, heightBudget);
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
                padding.top = count == 1 ? Mathf.Max(12, Mathf.RoundToInt((viewport.rect.height - height) * .5f)) : 12;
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
