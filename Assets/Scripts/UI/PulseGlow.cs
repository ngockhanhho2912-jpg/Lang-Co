using UnityEngine;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>Quầng sáng phát sáng nhịp nhàng (to/nhỏ và sáng/tối). Dùng cho vầng mặt trời sau ngôi chùa.</summary>
    [RequireComponent(typeof(Image))]
    public class PulseGlow : MonoBehaviour
    {
        public bool useProceduralSprite = true;
        public float period = 3.5f;
        public float minScale = 0.92f;
        public float maxScale = 1.08f;
        [Range(0f, 1f)] public float minAlpha = 0.35f;
        [Range(0f, 1f)] public float maxAlpha = 0.75f;

        Image image;
        float time;

        void Awake()
        {
            image = GetComponent<Image>();
            if (useProceduralSprite) image.sprite = ProceduralSprites.SoftGlow;
            image.raycastTarget = false;
        }

        void Update()
        {
            time += Time.unscaledDeltaTime;
            float k = (1f - Mathf.Cos(time * Mathf.PI * 2f / period)) * 0.5f;
            transform.localScale = Vector3.one * Mathf.Lerp(minScale, maxScale, k);
            var c = image.color;
            c.a = Mathf.Lerp(minAlpha, maxAlpha, k);
            image.color = c;
        }
    }
}
