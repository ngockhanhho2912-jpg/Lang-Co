using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Thanh "Làm đường": bấm nút Ô đất trên HUD -> các nút tròn dưới màn trượt xuống,
    /// khay 3 loại đường + nút Huỷ (X) / Xác nhận (V) trượt lên.
    /// Chọn loại nào thì nhãn loại đó vàng lên và dòng gợi ý đổi theo.
    /// Hiện mới là giao diện: việc đặt đường lên ô đất sẽ nối vào các sự kiện bên dưới khi có GDD.
    /// </summary>
    public class RoadBar : MonoBehaviour
    {
        [Serializable]
        public class Option
        {
            public string displayName;
            public Button button;
            public Image pill;
            public Text label;
        }

        public GameHud hud;
        [Tooltip("Gốc của khay + nút X/V + dòng gợi ý (có CanvasGroup)")]
        public RectTransform panel;
        public Option[] options;
        public Sprite pillNormal, pillSelected;
        public Text hintText;
        [Tooltip("{0} = tên loại đường đang chọn")]
        public string hintFormat = "Chạm vào ô đất để đặt {0}";
        public Button cancelButton, confirmButton;
        [Tooltip("Nút xoá đường (thùng rác): bấm để chuyển sang chế độ xoá, chọn lại loại đường để vẽ tiếp")]
        public Button eraseButton;
        public string eraseHint = "Chạm hoặc kéo qua các ô để xoá đường";
        [Tooltip("Các nút HUD dưới màn hình, ẩn đi khi đang làm đường")]
        public RectTransform[] hideWhileOpen;

        public float slideDistance = 360f;
        public float openDuration = 0.35f;
        public float closeDuration = 0.2f;

        /// <summary>Đổi loại đường đang chọn (0 rơm, 1 gạch, 2 suối, 3 đất).</summary>
        public event Action<int> RoadTypeChanged;
        /// <summary>Thanh vừa mở (lớp đường chụp lại trạng thái để X còn huỷ được).</summary>
        public event Action Opened;
        /// <summary>Bấm V.</summary>
        public event Action<int> Confirmed;
        /// <summary>Bấm X.</summary>
        public event Action Cancelled;

        public bool IsOpen { get; private set; }
        public int Selected { get; private set; }
        /// <summary>Đang ở chế độ xoá (nút thùng rác).</summary>
        public bool Erasing { get; private set; }

        CanvasGroup group;
        Vector2 panelPos;
        Vector2[] hudPos;
        CanvasGroup[] hudGroups;
        Coroutine running;

        void Awake()
        {
            group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.gameObject.AddComponent<CanvasGroup>();
            panelPos = panel.anchoredPosition;

            for (int i = 0; i < options.Length; i++)
            {
                int k = i;
                options[i].button.onClick.AddListener(() => Select(k));
            }
            cancelButton.onClick.AddListener(() => { Close(); Cancelled?.Invoke(); Debug.Log("[Đường] Huỷ"); });
            confirmButton.onClick.AddListener(() =>
            {
                Close();
                Confirmed?.Invoke(Selected);
                Debug.Log($"[Đường] Xác nhận: {options[Selected].displayName}");
            });
            if (eraseButton != null) eraseButton.onClick.AddListener(() => SetErasing(!Erasing));
            if (hud != null && hud.landButton != null) hud.landButton.onClick.AddListener(Open);

            hudGroups = new CanvasGroup[hideWhileOpen.Length];
            for (int i = 0; i < hideWhileOpen.Length; i++)
            {
                var g = hideWhileOpen[i].GetComponent<CanvasGroup>();
                hudGroups[i] = g != null ? g : hideWhileOpen[i].gameObject.AddComponent<CanvasGroup>();
            }

            Select(0, false);
            group.alpha = 0f;
            panel.gameObject.SetActive(false);
        }

        public void Select(int index) => Select(index, true);

        void Select(int index, bool notify)
        {
            Selected = Mathf.Clamp(index, 0, options.Length - 1);
            Erasing = false;
            RefreshState();
            if (notify) RoadTypeChanged?.Invoke(Selected);
        }

        /// <summary>Bật/tắt chế độ xoá. Tắt thì quay lại vẽ loại đường đang chọn.</summary>
        public void SetErasing(bool on)
        {
            Erasing = on;
            RefreshState();
        }

        Coroutine messageFx;

        /// <summary>Hiện thông báo tạm trên dòng gợi ý (vd. không bắc được qua suối), vài giây sau trả lại gợi ý.</summary>
        public void ShowMessage(string text, float seconds = 2.5f)
        {
            if (hintText == null) return;
            hintText.text = text;
            if (messageFx != null) StopCoroutine(messageFx);
            if (isActiveAndEnabled) messageFx = StartCoroutine(RestoreHint(seconds));
        }

        IEnumerator RestoreHint(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            messageFx = null;
            RefreshState();
        }

        void RefreshState()
        {
            // đang xoá: không loại đường nào sáng nhãn vàng; nút thùng rác lún xuống + tối nhẹ
            for (int i = 0; i < options.Length; i++)
                if (options[i].pill != null) options[i].pill.sprite = !Erasing && i == Selected ? pillSelected : pillNormal;
            if (hintText != null) hintText.text = Erasing ? eraseHint : string.Format(hintFormat, options[Selected].displayName);
            if (eraseButton != null)
            {
                var bounce = eraseButton.GetComponent<LangCo.UI.ButtonBounce>();
                if (bounce != null) bounce.SetRestScale(Erasing ? 0.9f : 1f);
                else eraseButton.transform.localScale = Vector3.one * (Erasing ? 0.9f : 1f);
                var img = eraseButton.targetGraphic as Image;
                if (img != null) img.color = Erasing ? new Color(0.78f, 0.78f, 0.78f, 1f) : Color.white;
            }
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            SetErasing(false); // mở thanh luôn ở chế độ vẽ
            // Lấy vị trí nút HUD lúc này (đã trượt vào xong) để lúc đóng trả về đúng chỗ
            if (hudPos == null)
            {
                hudPos = new Vector2[hideWhileOpen.Length];
                for (int i = 0; i < hideWhileOpen.Length; i++) hudPos[i] = hideWhileOpen[i].anchoredPosition;
            }
            panel.gameObject.SetActive(true);
            Run(Animate(true));
            Opened?.Invoke();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Run(Animate(false));
        }

        void Run(IEnumerator r)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(r);
        }

        IEnumerator Animate(bool open)
        {
            float dur = open ? openDuration : closeDuration;
            var down = new Vector2(0f, -slideDistance);
            group.interactable = group.blocksRaycasts = open;
            SetHudInteractable(!open);

            float startPanel = group.alpha; // tiếp tục từ chỗ đang dở nếu bấm liên tục
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                float inK = Ease.OutBack(k, 1.2f), outK = Ease.OutCubic(k);
                // Khay: mở = trượt lên, đóng = trượt xuống
                float p = open ? Mathf.Lerp(startPanel, 1f, outK) : Mathf.Lerp(startPanel, 0f, outK);
                group.alpha = p;
                panel.anchoredPosition = panelPos + down * (1f - (open ? Mathf.LerpUnclamped(startPanel, 1f, inK) : p));
                // Nút HUD: ngược lại với khay
                for (int i = 0; i < hideWhileOpen.Length; i++)
                {
                    float h = open ? outK : 1f - inK; // 0 = chỗ cũ, 1 = đã trượt xuống
                    hideWhileOpen[i].anchoredPosition = hudPos[i] + down * h;
                    hudGroups[i].alpha = Mathf.Clamp01(1f - h);
                }
                yield return null;
            }
            group.alpha = open ? 1f : 0f;
            panel.anchoredPosition = panelPos;
            for (int i = 0; i < hideWhileOpen.Length; i++)
            {
                hideWhileOpen[i].anchoredPosition = hudPos[i] + (open ? down : Vector2.zero);
                hudGroups[i].alpha = open ? 0f : 1f;
            }
            if (!open) panel.gameObject.SetActive(false);
            running = null;
        }

        void SetHudInteractable(bool on)
        {
            foreach (var g in hudGroups) { g.interactable = on; g.blocksRaycasts = on; }
        }
    }
}
