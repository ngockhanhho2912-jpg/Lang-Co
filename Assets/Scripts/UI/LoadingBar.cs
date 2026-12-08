using UnityEngine;

namespace LangCo.UI
{
    /// <summary>
    /// Thanh tiến trình: ruột vàng (fill) dài ra bên trong thanh nền.
    /// Fill dùng sprite 9-slice nên hai đầu bo tròn không bị méo khi dài ra.
    /// </summary>
    public class LoadingBar : MonoBehaviour
    {
        public RectTransform fill;

        float minWidth, maxWidth;
        CanvasGroup fillGroup;

        public float Progress { get; private set; }

        void Awake()
        {
            var bg = (RectTransform)transform;
            float fillHeight = fill.rect.height;
            float inset = Mathf.Max(0f, (bg.rect.height - fillHeight) * 0.5f);
            minWidth = fillHeight;
            maxWidth = bg.rect.width - inset * 2f;

            fill.anchorMin = fill.anchorMax = new Vector2(0f, 0.5f);
            fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = new Vector2(inset, 0f);
            if (!fill.TryGetComponent(out fillGroup)) fillGroup = fill.gameObject.AddComponent<CanvasGroup>();
            SetProgress(0f);
        }

        public void SetProgress(float value)
        {
            Progress = Mathf.Clamp01(value);
            fill.sizeDelta = new Vector2(Mathf.Lerp(minWidth, maxWidth, Progress), fill.sizeDelta.y);
            fillGroup.alpha = Mathf.Clamp01(Progress * 20f); // lúc 0% thì ẩn hẳn
        }
    }
}
