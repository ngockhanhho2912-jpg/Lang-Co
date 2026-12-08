using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LangCo.Shop
{
    /// <summary>Mở: nền tối hiện dần + khung nảy nhẹ từ 0.92 lên 1. Đóng: mờ đi rồi tắt. Không có chuyển động lặp.</summary>
    public class PopupAnim : MonoBehaviour
    {
        /// <summary>Màu nền tối phía sau MỌI popup: đen trong suốt để popup phía trước nổi rõ.</summary>
        public static readonly Color DimColor = new Color(0f, 0f, 0f, 0.75f);

        [Tooltip("Độ tối của nền đen phía sau popup (0 = trong suốt, 1 = đen kịt)")]
        [Range(0f, 1f)] public float dimAlpha = 0.75f;

        public CanvasGroup group;
        public RectTransform window;
        [Tooltip("Lớp nền tối phủ toàn màn (để trống thì tự tìm object con tên Overlay)")]
        public Image overlay;
        public float openDuration = 0.25f;
        public float closeDuration = 0.14f;

        Coroutine running;

        public bool IsOpen => gameObject.activeSelf;

        public void Show()
        {
            if (overlay == null)
            {
                var t = transform.Find("Overlay");
                if (t) overlay = t.GetComponent<Image>();
            }
            if (overlay != null)
            {
                overlay.color = new Color(0f, 0f, 0f, dimAlpha);
                overlay.raycastTarget = true;
                if (overlay.GetComponent<OutsideClick>() == null) overlay.gameObject.AddComponent<OutsideClick>().owner = this;
            }
            gameObject.SetActive(true);
            Run(Animate(true));
        }

        /// <summary>Chạm ra ngoài khung popup (lên nền tối) = bấm nút X (để popup chạy đúng việc đóng riêng của nó).</summary>
        void OnOutside(PointerEventData e)
        {
            if (!IsOpen || running != null) return; // đang mở/đóng dở thì bỏ qua
            if (window != null && RectTransformUtility.RectangleContainsScreenPoint(window, e.position, e.pressEventCamera)) return;
            var close = FindClose();
            if (close != null && close.IsActive() && close.interactable) close.onClick.Invoke();
            else Hide();
        }

        Button closeButton;
        Button FindClose()
        {
            if (closeButton != null) return closeButton;
            foreach (var b in GetComponentsInChildren<Button>(true))
                if (b.name == "Close" || b.name == "CloseButton") return closeButton = b;
            return null;
        }

        class OutsideClick : MonoBehaviour, IPointerClickHandler
        {
            public PopupAnim owner;
            public void OnPointerClick(PointerEventData e) { if (owner != null) owner.OnOutside(e); }
        }

        public void Hide()
        {
            if (!gameObject.activeSelf) return;
            Run(Animate(false));
        }

        void Run(IEnumerator r)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(r);
        }

        IEnumerator Animate(bool open)
        {
            float dur = open ? openDuration : closeDuration;
            float a0 = open ? 0f : group.alpha, a1 = open ? 1f : 0f;
            float s0 = open ? 0.92f : window.localScale.x, s1 = open ? 1f : 0.95f;
            group.blocksRaycasts = true;
            group.interactable = open;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                group.alpha = Mathf.Lerp(a0, a1, open ? Ease.OutCubic(k) : k);
                window.localScale = Vector3.one * Mathf.LerpUnclamped(s0, s1, open ? Ease.OutBack(k, 1.4f) : k);
                yield return null;
            }
            group.alpha = a1;
            window.localScale = Vector3.one * s1;
            running = null;
            if (!open) { window.localScale = Vector3.one; gameObject.SetActive(false); }
        }
    }
}
