using UnityEngine;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>
    /// Gắn lên nút để phát tiếng click khi bấm (âm thanh lấy từ AudioLibrary).
    /// Nút đứng yên, không có hiệu ứng chuyển động.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ButtonJuice : MonoBehaviour
    {
        public bool playClickSound = true;

        void Awake()
        {
            // Tiếng click phát lúc chạm (ButtonClickSound), không đợi nhả tay
            if (playClickSound && GetComponent<ButtonClickSound>() == null) gameObject.AddComponent<ButtonClickSound>();
        }
    }
}
