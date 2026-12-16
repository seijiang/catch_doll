using UnityEngine;
using UnityEngine.UI;

namespace CatchDoll.UI
{
    /// <summary>
    /// 圆角九宫格（Sliced）自适应：拉伸时圆角部分不被拉扁。
    /// Unity 的 Image 在 Rect 某一边小于该方向 border 之和时，会只压缩这一方向的 border（另一方向不变），
    /// 于是 Pill 用在 20px 高的细条/徽标/药丸、面板在小尺寸下会出现圆角被拉扁或左右宽上下窄。
    /// 这里按当前 RectTransform 的最小边与 Sprite 四边最大 border 自动设置 pixelsPerUnitMultiplier：
    /// 四边 border 等比例缩放，且每边有效 border 始终 ≤ min(宽, 高) / 2。
    /// 效果：Pill（border 24）在高度 &lt; 48 的短条上自动变成“圆角=高度一半”的胶囊；
    /// RoundedPanel（border 16）等大面板/按钮保持原始固定圆角半径；小到不足 32 时退化为半圆角。
    /// 只处理 Image.Type.Sliced；Circle / Star / Heart / 图标等 Simple 图不受影响。
    /// 挂在所有由 GalleryUI.Panel 创建的 Image 上；尺寸变化（OnRectTransformDimensionsChange / OnEnable /
    /// OnTransformParentChanged / LateUpdate 兜底）时自动重算。
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class RoundedSliceFitter : MonoBehaviour
    {
        private Image _image;
        private RectTransform _rect;
        private Vector2 _lastSize;
        private Sprite _lastSprite;
        private float _lastMultiplier = -1f;

        /// <summary>为 Image 挂上（或复用）适配组件并立即计算一次。</summary>
        public static RoundedSliceFitter Ensure(Image image)
        {
            if (image == null) return null;
            var fitter = image.GetComponent<RoundedSliceFitter>();
            if (fitter == null) fitter = image.gameObject.AddComponent<RoundedSliceFitter>();
            fitter.Cache();
            fitter.Apply(true);
            return fitter;
        }

        private void OnEnable()
        {
            Cache();
            Apply(true);
        }

        private void OnRectTransformDimensionsChange()
        {
            Cache();
            Apply(true);
        }

        private void OnTransformParentChanged()
        {
            Cache();
            Apply(true);
        }

        private void LateUpdate()
        {
            // 兜底：ContentSizeFitter / LayoutGroup 或外部直接改尺寸而未触发回调时，在下一帧补算。
            Cache();
            Apply(false);
        }

        private void Cache()
        {
            if (_image == null) _image = GetComponent<Image>();
            if (_rect == null) _rect = transform as RectTransform;
        }

        /// <summary>当前元素按最小边与最大 border 计算并应用 pixelsPerUnitMultiplier（只增不减，至少为 1）。</summary>
        private void Apply(bool force)
        {
            if (_image == null || _rect == null) return;
            if (_image.type != Image.Type.Sliced) return;
            Sprite sprite = _image.sprite;
            if (sprite == null) return;
            Vector2 size = _rect.rect.size;
            if (!force && size == _lastSize && ReferenceEquals(sprite, _lastSprite)) return;
            _lastSize = size;
            _lastSprite = sprite;

            Vector4 border = sprite.border;
            float maxBorder = Mathf.Max(Mathf.Max(border.x, border.y), Mathf.Max(border.z, border.w));
            float minEdge = Mathf.Min(size.x, size.y);
            float multiplier = 1f;
            if (maxBorder > 0.01f && minEdge > 0.01f)
            {
                float half = minEdge * 0.5f;
                if (maxBorder > half + 0.001f)
                {
                    // 四边同比例缩小；1.0005 留极小余量，保证有效 border 严格 ≤ min边 / 2（短条圆角正好=高度一半）。
                    multiplier = maxBorder / half * 1.0005f;
                }
            }
            if (multiplier < 1f) multiplier = 1f;
            if (!force && Mathf.Abs(_lastMultiplier - multiplier) < 1e-5f && Mathf.Abs(_image.pixelsPerUnitMultiplier - multiplier) < 1e-5f) return;
            _lastMultiplier = multiplier;
            if (Mathf.Abs(_image.pixelsPerUnitMultiplier - multiplier) > 1e-5f) _image.pixelsPerUnitMultiplier = multiplier;
        }
    }
}
