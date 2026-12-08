using System.Collections;
using UnityEngine;

namespace LangCo.UI
{
    /// <summary>Trượt vào từ ngoài màn hình khi mở màn rồi đứng yên.</summary>
    [RequireComponent(typeof(RectTransform))]
    public class HudSlideIn : MonoBehaviour
    {
        [Tooltip("Vị trí bắt đầu, lệch so với vị trí cuối (đơn vị canvas)")]
        public Vector2 fromOffset = new Vector2(0f, 300f);
        public float delay = 0.3f;
        public float duration = 0.55f;

        RectTransform rt;
        Vector2 target;

        void Awake()
        {
            rt = (RectTransform)transform;
            target = rt.anchoredPosition;
            rt.anchoredPosition = target + fromOffset;
        }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(delay);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                rt.anchoredPosition = Vector2.LerpUnclamped(target + fromOffset, target, Ease.OutBack(t / duration, 1.2f));
                yield return null;
            }
            rt.anchoredPosition = target;
        }
    }
}
