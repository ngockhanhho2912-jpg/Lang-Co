using UnityEngine;

namespace LangCo.UI
{
    /// <summary>Nhấp nhô lên xuống nhẹ.</summary>
    [RequireComponent(typeof(RectTransform))]
    public class FloatBob : MonoBehaviour
    {
        public float amplitude = 6f;
        public float period = 4f;

        RectTransform rt;
        Vector2 basePos;
        float time;

        void Awake()
        {
            rt = (RectTransform)transform;
            basePos = rt.anchoredPosition;
        }

        void Update()
        {
            time += Time.unscaledDeltaTime;
            rt.anchoredPosition = basePos + Vector2.up * Mathf.Sin(time * Mathf.PI * 2f / period) * amplitude;
        }
    }
}
