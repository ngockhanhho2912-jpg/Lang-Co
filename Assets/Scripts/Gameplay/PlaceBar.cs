using System;
using System.Collections;
using LangCo.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Popup đặt công trình (hiện sau khi mua ở Shop), theo "Popup đặt công trình (xem trước)":
    /// nhãn tên (màu theo mục), thời gian xây + giá, 3 nút Huỷ / Xoay / Xác nhận.
    /// Lúc mở, các nút tròn dưới màn trượt xuống giống thanh Làm đường.
    /// </summary>
    public class PlaceBar : MonoBehaviour
    {
        [Tooltip("Gốc của popup (có CanvasGroup)")]
        public RectTransform panel;
        public Button cancelButton, rotateButton, confirmButton;

        [Header("Nội dung")]
        public Image titleImage;
        [Tooltip("Nhãn tiêu đề theo mục: Dân cư, Thương mại, Cộng đồng, Trang trí")]
        public Sprite[] titleSprites = new Sprite[4];
        public Text titleText;
        public Text timeText;
        public Image priceIcon;
        public Sprite coinIcon, goldIcon;
        public Text priceText;

        [Header("Báo lỗi (hiện trên popup vài giây)")]
        public GameObject messageRoot;
        public Text messageText;
        public float messageSeconds = 2f;

        [Tooltip("Các nút HUD dưới màn hình, ẩn đi khi đang đặt công trình")]
        public RectTransform[] hideWhileOpen;

        public float slideDistance = 420f;
        public float openDuration = 0.35f;
        public float closeDuration = 0.2f;

        public event Action RotatePressed, ConfirmPressed, CancelPressed;

        public bool IsOpen { get; private set; }

        CanvasGroup group;
        Vector2 panelPos;
        Vector2[] hudPos;
        CanvasGroup[] hudGroups;
        Coroutine running;
        float messageUntil;

        void Awake()
        {
            group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.gameObject.AddComponent<CanvasGroup>();
            panelPos = panel.anchoredPosition;
            cancelButton.onClick.AddListener(() => CancelPressed?.Invoke());
            confirmButton.onClick.AddListener(() => ConfirmPressed?.Invoke());
            rotateButton.onClick.AddListener(() => RotatePressed?.Invoke());

            hudGroups = new CanvasGroup[hideWhileOpen.Length];
            for (int i = 0; i < hideWhileOpen.Length; i++)
            {
                var g = hideWhileOpen[i].GetComponent<CanvasGroup>();
                hudGroups[i] = g != null ? g : hideWhileOpen[i].gameObject.AddComponent<CanvasGroup>();
            }
            if (messageRoot != null) messageRoot.SetActive(false);
            group.alpha = 0f;
            panel.gameObject.SetActive(false);
        }

        /// <summary>Mở popup cho công trình vừa mua. paidWithGold = trả bằng nén vàng.</summary>
        /// <summary>moving = di chuyển công trình đã xây (ẩn dòng thời gian + giá).</summary>
        public void Open(ShopItem item, bool paidWithGold, bool moving = false)
        {
            if (timeText != null) timeText.transform.parent.parent.gameObject.SetActive(!moving);
            int c = (int)item.category;
            if (titleImage != null && titleSprites != null && c < titleSprites.Length && titleSprites[c] != null)
                titleImage.sprite = titleSprites[c];
            if (titleText != null) titleText.text = item.displayName;
            if (timeText != null) timeText.text = item.buildSeconds > 0 ? ShopFormat.Duration(item.buildSeconds, false) : "Xây ngay";
            long cost = paidWithGold ? ShopRules.GoldCost(item) : item.price;
            if (priceText != null) priceText.text = ShopFormat.Number(cost);
            if (priceIcon != null) priceIcon.sprite = paidWithGold && goldIcon != null ? goldIcon : coinIcon;
            // tên dài -> nhãn tự rộng ra
            if (titleImage != null) LayoutRebuilder.ForceRebuildLayoutImmediate(titleImage.rectTransform);
            if (timeText != null) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)timeText.transform.parent.parent);

            HideMessage();
            if (IsOpen) return;
            IsOpen = true;
            if (hudPos == null)
            {
                hudPos = new Vector2[hideWhileOpen.Length];
                for (int i = 0; i < hideWhileOpen.Length; i++) hudPos[i] = hideWhileOpen[i].anchoredPosition;
            }
            panel.gameObject.SetActive(true);
            Run(Animate(true));
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            HideMessage();
            Run(Animate(false));
        }

        /// <summary>Báo lỗi ngắn phía trên popup, vài giây sau tự ẩn.</summary>
        public void ShowMessage(string text)
        {
            if (messageText != null) messageText.text = text;
            if (messageRoot != null) messageRoot.SetActive(true);
            messageUntil = Time.unscaledTime + messageSeconds;
        }

        void HideMessage()
        {
            messageUntil = 0f;
            if (messageRoot != null) messageRoot.SetActive(false);
        }

        void Update()
        {
            if (messageUntil > 0f && Time.unscaledTime > messageUntil) HideMessage();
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
            foreach (var g in hudGroups) { g.interactable = !open; g.blocksRaycasts = !open; }

            float start = group.alpha;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                float inK = Ease.OutBack(k, 1.2f), outK = Ease.OutCubic(k);
                float p = open ? Mathf.Lerp(start, 1f, outK) : Mathf.Lerp(start, 0f, outK);
                group.alpha = p;
                panel.anchoredPosition = panelPos + down * (1f - (open ? Mathf.LerpUnclamped(start, 1f, inK) : p));
                for (int i = 0; i < hideWhileOpen.Length; i++)
                {
                    float h = open ? outK : 1f - inK;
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
    }
}
