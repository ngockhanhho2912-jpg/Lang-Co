using UnityEngine;
using UnityEngine.EventSystems;

namespace LangCo.UI
{
    /// <summary>Nút lún xuống khi chạm, nảy lại khi thả tay (lò xo). Ngoài lúc bấm thì đứng yên.</summary>
    public class ButtonBounce : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [Tooltip("Tỉ lệ khi đang giữ")]
        public float pressScale = 0.88f;
        [Tooltip("Độ cứng lò xo (càng lớn càng nhanh)")]
        public float stiffness = 700f;
        [Tooltip("Độ giảm chấn (càng nhỏ càng nảy nhiều)")]
        public float damping = 16f;

        [Tooltip("Tỉ lệ lúc nghỉ (nút bật/tắt dùng < 1 để trông như đang được chọn)")]
        public float restScale = 1f;

        float scale = 1f, speed, target = 1f;
        bool resting = true;

        public void OnPointerDown(PointerEventData e) { target = pressScale * restScale; resting = false; }
        public void OnPointerUp(PointerEventData e) { target = restScale; resting = false; }
        public void OnPointerExit(PointerEventData e) { target = restScale; resting = false; }

        /// <summary>Đổi cỡ lúc nghỉ, nút trượt mềm sang cỡ mới.</summary>
        public void SetRestScale(float s) { restScale = s; target = s; resting = false; }

        void Update()
        {
            if (resting) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            speed += ((target - scale) * stiffness - speed * damping) * dt;
            scale += speed * dt;
            transform.localScale = Vector3.one * scale;

            if (Mathf.Abs(target - scale) < 0.0005f && Mathf.Abs(speed) < 0.005f)
            {
                scale = target;
                transform.localScale = Vector3.one * scale;
                if (Mathf.Approximately(target, restScale)) resting = true; // nghỉ, không tốn CPU
            }
        }
    }
}
