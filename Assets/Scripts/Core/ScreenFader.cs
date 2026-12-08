using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LangCo
{
    /// <summary>
    /// Lớp phủ màu toàn màn hình, tồn tại suốt game, dùng để chuyển cảnh mờ dần.
    /// Tự tạo khi game khởi động. Mỗi khi một scene mới được nạp mà màn hình đang bị phủ,
    /// nó tự mờ dần để lộ scene mới.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        public static ScreenFader Instance { get; private set; }

        public static readonly Color FadeColor = new Color32(0x2B, 0x15, 0x0C, 0xFF);
        public const float DefaultFadeIn = 0.5f;

        CanvasGroup group;
        Canvas canvas;
        Coroutine autoFadeIn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("[ScreenFader]");
            DontDestroyOnLoad(go);
            go.AddComponent<ScreenFader>();
        }

        void Awake()
        {
            Instance = this;

            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            gameObject.AddComponent<GraphicRaycaster>();

            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f; // Game mở lên từ màn tối rồi mờ dần ra
            group.blocksRaycasts = true;

            var overlay = new GameObject("Overlay", typeof(RectTransform));
            overlay.transform.SetParent(transform, false);
            var rt = (RectTransform)overlay.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            overlay.AddComponent<Image>().color = FadeColor;

            SceneManager.sceneLoaded += OnSceneLoaded;

            // Scene đầu tiên: không trông vào sự kiện sceneLoaded, vì khi bật
            // "Enter Play Mode Options" Unity không bắn sự kiện này cho scene đang mở.
            autoFadeIn = StartCoroutine(FadeTo(0f, DefaultFadeIn));
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || group.alpha <= 0f) return;
            if (autoFadeIn != null) StopCoroutine(autoFadeIn);
            autoFadeIn = StartCoroutine(FadeTo(0f, DefaultFadeIn));
        }

        /// <summary>Phủ màn hình. Dùng: yield return ScreenFader.Instance.FadeOut(0.4f);</summary>
        public IEnumerator FadeOut(float duration)
        {
            if (autoFadeIn != null) { StopCoroutine(autoFadeIn); autoFadeIn = null; }
            return FadeTo(1f, duration);
        }

        public IEnumerator FadeIn(float duration) => FadeTo(0f, duration);

        IEnumerator FadeTo(float target, float duration)
        {
            canvas.enabled = true;
            group.blocksRaycasts = true;
            float start = group.alpha;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(start, target, Ease.InOutSine(t / duration));
                yield return null;
            }
            group.alpha = target;
            group.blocksRaycasts = target > 0.01f;
            // Trong suốt hoàn toàn thì tắt hẳn canvas: không vẽ lớp phủ toàn màn hình vô ích mỗi frame
            canvas.enabled = target > 0f;
        }
    }
}
