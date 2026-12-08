using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>
    /// Phát tiếng click ngay khi ngón tay CHẠM vào nút (không đợi nhả tay) để không bị trễ.
    /// AudioManager tự gắn lên mọi Button; ButtonJuice cũng dùng cách này.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ButtonClickSound : MonoBehaviour, IPointerDownHandler
    {
        [Tooltip("Tắt tiếng click cho nút này (nút đã có âm thanh riêng, vd. thu lợi nhuận)")]
        public bool mute;

        Button button;

        void Awake() => button = GetComponent<Button>();

        public void OnPointerDown(PointerEventData e)
        {
            if (mute || e.button != PointerEventData.InputButton.Left) return;
            if (button != null && button.IsInteractable()) AudioManager.PlayClick();
        }
    }
}
