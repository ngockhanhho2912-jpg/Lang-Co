using UnityEngine;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>Ba dấu chấm nảy lần lượt sau chữ "ĐANG TẢI". Các Image con là các dấu chấm.</summary>
    public class LoadingDots : MonoBehaviour
    {
        public float period = 1.2f;
        public float bounceHeight = 10f;
        [Tooltip("Độ lệch thời gian giữa các chấm (tính theo chu kỳ)")]
        public float stagger = 0.18f;
        [Range(0f, 1f)] public float restAlpha = 0.45f;

        Image[] dots;
        Vector2[] basePos;
        float time;

        void Awake()
        {
            dots = GetComponentsInChildren<Image>();
            basePos = new Vector2[dots.Length];
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i].sprite = ProceduralSprites.Dot;
                dots[i].raycastTarget = false;
                basePos[i] = dots[i].rectTransform.anchoredPosition;
            }
        }

        void Update()
        {
            time += Time.unscaledDeltaTime;
            for (int i = 0; i < dots.Length; i++)
            {
                float phase = Mathf.Repeat(time / period - i * stagger, 1f);
                float k = phase < 0.4f ? Mathf.Sin(phase / 0.4f * Mathf.PI) : 0f; // nảy trong 40% đầu chu kỳ
                dots[i].rectTransform.anchoredPosition = basePos[i] + Vector2.up * k * bounceHeight;
                var c = dots[i].color;
                c.a = Mathf.Lerp(restAlpha, 1f, k);
                dots[i].color = c;
            }
        }
    }
}
