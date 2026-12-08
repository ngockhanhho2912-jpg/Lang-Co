using System;
using LangCo.Analytics;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Shop
{
    /// <summary>Popup mua công trình: thẻ bên trái, các dòng chỉ số bên phải, 2 nút mua (ngay lập tức / thường).</summary>
    public class ShopBuyPopup : MonoBehaviour
    {
        [Serializable]
        public class Row
        {
            public GameObject root;
            public Text label;
            public Image icon;
            public Text value;
        }

        public PopupAnim anim;
        public Image frame;
        public Text title;
        public Button closeButton;
        public Text rarityText;
        public Image cardBackground;
        public Image art;
        public Text sizeText;
        public Row[] rows;
        public Image buyPill;
        public Text instantLabel, normalLabel;
        public Button instantButton, buyButton;
        public Text instantPriceText, priceText;

        /// <summary>(công trình, true = mua ngay bằng vàng)</summary>
        public event Action<ShopItem, bool> Bought;

        /// <summary>Độ tối nền phía sau popup mua.</summary>
        public const float DimAlpha = 0.88f;

        ShopItem current;
        bool wired;

        /// <summary>Cho hướng dẫn chơi: popup đang mở + công trình đang xem.</summary>
        public bool IsOpen => anim != null && anim.IsOpen;
        public ShopItem Current => current;

        // Popup nằm tắt sẵn trong scene nên không dùng Awake (Awake chỉ chạy khi bật lần đầu)
        void Wire()
        {
            if (wired) return;
            wired = true;
            // Ghi nhớ vị trí 2 nút theo thiết kế (vàng bên trái, xanh bên phải) để căn giữa khi chỉ có 1 nút
            goldX = ((RectTransform)instantButton.transform).anchoredPosition.x;
            coinX = ((RectTransform)buyButton.transform).anchoredPosition.x;
            centerX = (goldX + coinX) * 0.5f;
            closeButton.onClick.AddListener(Close);
            instantButton.onClick.AddListener(() => Buy(true));
            buyButton.onClick.AddListener(() => Buy(false));
        }

        public void Show(ShopItem item, ShopTheme theme, ShopIcons icons)
        {
            Wire();
            current = item;
            // Firebase: nhà dân cư thường đang bán bằng nén vàng vì hết lượt mua bằng tiền đồng
            trkQuotaOffer = ShopRules.UsesQuotaGold(item) ? item : null;
            frame.sprite = theme.frameSmall ? theme.frameSmall : theme.frame;
            title.text = item.displayName;
            rarityText.text = item.rarity;
            cardBackground.sprite = theme.cardOpen;
            art.sprite = item.icon;
            art.enabled = item.icon != null;
            sizeText.text = item.size;

            var lines = ShopFormat.PopupRows(item);
            timerText = null;
            for (int i = 0; i < rows.Length; i++)
            {
                bool on = i < lines.Count;
                rows[i].root.SetActive(on);
                if (!on) continue;
                rows[i].label.text = lines[i].label;
                rows[i].icon.sprite = icons.Get(lines[i].kind);
                rows[i].value.text = lines[i].value;
                if (lines[i].kind == StatKind.Time) timerText = rows[i].value;
            }
            // Dòng "Thời gian đến khi có lợi nhuận" chạy lùi minh hoạ 1 chu kỳ lợi nhuận (về 0 thì chạy lại)
            timerCycle = Mathf.Max(1, item.profitSeconds);
            timerStart = Time.unscaledTime;
            lastShown = -1;

            buyPill.sprite = theme.pill;
            instantLabel.color = normalLabel.color = theme.accent;

            // Nút vàng: công trình bán bằng nén vàng, hoặc "mua ngay" (nếu có giá).
            // Nút xanh: mua bằng xu. Chỉ có 1 nút thì đặt vào giữa.
            bool gold = ShopRules.PaysGold(item); // nhà vàng / nhà thường hết lượt mua bằng xu
            bool showGold = gold || item.instantPrice > 0;
            bool showCoin = !gold && item.price > 0;
            instantPriceText.text = ShopFormat.Number(ShopRules.GoldCost(item));
            priceText.text = ShopFormat.Number(item.price);
            instantLabel.text = gold ? "" : "Ngay lập tức";
            normalLabel.text = item.buildSeconds > 0 ? ShopFormat.Duration(item.buildSeconds, false) : "";

            Place(instantButton, instantLabel, showGold, showCoin ? goldX : centerX);
            Place(buyButton, normalLabel, showCoin, showGold ? coinX : centerX);
            anim.dimAlpha = DimAlpha; // tối hơn popup thường vì nằm đè lên shop (màu kem rất sáng)
            anim.Show();
        }

        float goldX, coinX, centerX;

        Text timerText;
        int timerCycle, lastShown = -1;
        float timerStart;

        void Update()
        {
            if (timerText == null || anim == null || !anim.IsOpen) return;
            int elapsed = Mathf.FloorToInt(Time.unscaledTime - timerStart);
            int left = timerCycle - (elapsed % timerCycle);        // 60, 59, ... 1, rồi lại 60
            if (left == lastShown) return;
            lastShown = left;
            timerText.text = ShopFormat.Duration(left, true);
        }

        void Place(Button b, Text label, bool show, float x)
        {
            var rt = (RectTransform)b.transform;
            b.gameObject.SetActive(show);
            label.gameObject.SetActive(show && !string.IsNullOrEmpty(label.text));
            if (!show) return;
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
            var lrt = label.rectTransform;
            lrt.anchoredPosition = new Vector2(x, lrt.anchoredPosition.y);
        }

        ShopItem trkQuotaOffer;

        public void Close()
        {
            if (trkQuotaOffer != null) { Tracking.HouseGoldOffer(trkQuotaOffer.id, ShopRules.GoldCost(trkQuotaOffer), false); trkQuotaOffer = null; }
            anim.Hide();
        }

        void Buy(bool instant)
        {
            if (current == null) return;
            if (trkQuotaOffer != null) { Tracking.HouseGoldOffer(trkQuotaOffer.id, ShopRules.GoldCost(trkQuotaOffer), true); trkQuotaOffer = null; }
            Bought?.Invoke(current, instant);
            Close();
        }
    }
}
