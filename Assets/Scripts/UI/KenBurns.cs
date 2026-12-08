using UnityEngine;

namespace LangCo.UI
{
    /// <summary>
    /// Hiệu ứng zoom cho ảnh nền. Gắn lên khung cha phủ toàn màn hình; ảnh nền là con của khung này.
    /// - Lúc mở màn: ảnh bắt đầu phóng to rồi thu dần về đúng tỉ lệ gốc.
    /// - Nếu bật loop: sau đó tiếp tục zoom/trôi rất chậm mãi (Ken Burns).
    ///   Tắt loop: dừng hẳn ở tỉ lệ gốc.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class KenBurns : MonoBehaviour
    {
        [Header("Zoom lúc mở màn")]
        [Tooltip("Ảnh bắt đầu to hơn bao nhiêu (0.15 = 115%) rồi thu về 100%")]
        public float introZoom = 0.15f;
        [Tooltip("Thời gian zoom (giây)")]
        public float introDuration = 1.8f;

        [Header("Trôi chậm liên tục")]
        [Tooltip("Bật: nền tiếp tục zoom/trôi chậm mãi. Tắt: đứng yên sau khi zoom xong")]
        public bool loop = false;
        [Tooltip("Tỉ lệ phóng nhỏ nhất (phải > 1 để có chỗ trôi)")]
        public float minScale = 1.06f;
        public float maxScale = 1.14f;
        [Tooltip("Chu kỳ zoom vào rồi ra (giây)")]
        public float zoomPeriod = 26f;
        [Tooltip("Chu kỳ trôi ngang (giây)")]
        public float panPeriod = 34f;
        [Range(0f, 1f)] public float panAmount = 0.85f;

        RectTransform rt;
        float time;

        void Awake()
        {
            rt = (RectTransform)transform;
            Apply(); // đặt tỉ lệ ban đầu ngay, tránh 1 frame hiện ảnh ở 100%
        }

        void Update()
        {
            time += Time.unscaledDeltaTime;
            Apply();
            if (!loop && time >= introDuration) enabled = false; // xong, đứng yên ở 100%
        }

        void Apply()
        {
            float intro = time < introDuration ? (1f - Ease.InOutSine(time / introDuration)) * introZoom : 0f;

            if (!loop)
            {
                rt.localScale = Vector3.one * (1f + intro);
                rt.anchoredPosition = Vector2.zero;
                return;
            }

            const float tau = Mathf.PI * 2f;
            float z = Mathf.Lerp(minScale, maxScale, (1f - Mathf.Cos(tau * time / zoomPeriod)) * 0.5f);
            rt.localScale = Vector3.one * (z + intro);
            Vector2 size = rt.rect.size;
            float slack = (z - 1f) * 0.5f * panAmount;
            rt.anchoredPosition = new Vector2(
                Mathf.Sin(tau * time / panPeriod) * size.x * slack,
                Mathf.Sin(tau * time / (panPeriod * 1.37f)) * size.y * slack);
        }
    }
}
