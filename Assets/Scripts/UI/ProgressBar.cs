using UnityEngine;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>Thanh tiến độ (ray tối + thanh xanh 9-slice co giãn theo tỉ lệ, ẩn khi 0%) + chữ "x/y".</summary>
    public class ProgressBar : MonoBehaviour
    {
        public RectTransform fill;
        public Text label;
        [Tooltip("Thanh xanh ngắn nhất khi > 0 (để 2 đầu bo tròn không bị méo)")]
        public float minFillWidth = 30f;

        public void Set(long value, long max, string text = null)
        {
            float f = max > 0 ? Mathf.Clamp01((float)value / max) : 0f;
            if (fill != null)
            {
                var parent = (RectTransform)fill.parent;
                float w = parent.rect.width;
                fill.gameObject.SetActive(f > 0.0001f);
                fill.anchorMin = new Vector2(0f, 0f);
                fill.anchorMax = new Vector2(0f, 1f);
                fill.pivot = new Vector2(0f, 0.5f);
                fill.sizeDelta = new Vector2(Mathf.Max(minFillWidth, w * f), 0f);
                fill.anchoredPosition = Vector2.zero;
            }
            if (label != null) label.text = text ?? $"{Shop.ShopFormat.Number(value)}/{Shop.ShopFormat.Number(max)}";
        }
    }
}
