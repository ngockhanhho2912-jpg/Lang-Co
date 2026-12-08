using UnityEngine;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>Dải sương trôi ngang, đậm nhạt dần theo thời gian.</summary>
    [RequireComponent(typeof(RawImage))]
    public class FogDrift : MonoBehaviour
    {
        [Tooltip("Tốc độ trôi (số lần lặp texture mỗi giây, âm = sang trái)")]
        public float speed = 0.012f;
        [Tooltip("Số lần lặp texture theo chiều ngang")]
        public float tiling = 1.5f;
        [Range(0f, 1f)] public float minAlpha = 0.2f;
        [Range(0f, 1f)] public float maxAlpha = 0.4f;
        public float breathePeriod = 7f;
        public float startOffset;

        RawImage image;
        float time;

        void Awake()
        {
            image = GetComponent<RawImage>();
            image.texture = ProceduralSprites.Fog;
            image.raycastTarget = false;
        }

        void Update()
        {
            time += Time.unscaledDeltaTime;
            image.uvRect = new Rect(startOffset + time * speed, 0f, tiling, 1f);
            var c = image.color;
            c.a = Mathf.Lerp(minAlpha, maxAlpha, (1f - Mathf.Cos(time * Mathf.PI * 2f / breathePeriod)) * 0.5f);
            image.color = c;
        }
    }
}
