using System;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Shop
{
    /// <summary>Một thẻ công trình trong danh sách. ShopPanel nhân bản thẻ mẫu rồi gọi Bind.</summary>
    public class ShopCard : MonoBehaviour
    {
        public Image background;
        public Image art;
        public Text nameText;
        public CanvasGroup stats;
        public Image[] statIcons;
        public Text[] statTexts;
        public GameObject lockStar;
        public Text levelText;
        public GameObject gem;
        public Button cardButton;
        public Button priceButton;
        public CanvasGroup priceGroup;
        public Text priceText;
        public Image priceIcon;

        static readonly Color LockedArt = new Color(0.62f, 0.57f, 0.48f, 0.6f);
        static readonly Color LockedCardTint = new Color(0.55f, 0.52f, 0.45f, 1f);
        static readonly Color LockedName = new Color(0.8f, 0.74f, 0.64f, 1f);

        public ShopItem Item { get; private set; }
        public bool Unlocked { get; private set; }

        static readonly Color StatDark = new Color32(0x3E, 0x1E, 0x0E, 0xFF); // số liệu góc trên: nâu đậm như bản xem trước
        bool styled;

        /// <summary>
        /// Cỡ chữ thẻ (06/12, người dùng: chữ thẻ quá bé). Thẻ bị ShopPanel thu nhỏ theo cardScale (~0,88) lúc chạy,
        /// nên cỡ thiết kế = cỡ hiển thị mong muốn / cardScale. Hiển thị: tên 42 (tự co tới 32), chỉ số 40, giá 44.
        /// Gọi trên thẻ MẪU trước khi LayoutSnapshot.Take, không phụ thuộc scene đã chạy menu chuẩn hoá hay chưa.
        /// </summary>
        public void ApplyDesignFonts(float cardScale)
        {
            float k = Mathf.Max(0.5f, cardScale);
            int D(int shown) => Mathf.RoundToInt(shown / k);
            if (nameText != null)
            {
                var rt = nameText.rectTransform;
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Max(rt.sizeDelta.y, D(42) * UI.UiFont.LineHeight + 4f));
                UI.UiFont.Fit(nameText, D(42), D(32));
            }
            if (statTexts != null)
                foreach (var t in statTexts)
                    if (t != null) t.fontSize = D(40);
            if (priceText != null) priceText.fontSize = D(44);
        }

        /// <summary>
        /// Chữ trên thẻ theo bản xem trước: số liệu nâu đậm KHÔNG viền / bóng (chữ trắng viền ở cỡ nhỏ bị nhoè dính nét),
        /// khung tên đủ cao cho dấu tiếng Việt để Unity không tự co chữ nhỏ lại. Áp cả cho scene dựng từ trước.
        /// </summary>
        void ApplyTextStyle()
        {
            if (styled) return;
            styled = true;
            if (statTexts != null)
                foreach (var t in statTexts)
                {
                    if (t == null) continue;
                    t.color = StatDark;
                    foreach (var fx in t.GetComponents<Shadow>()) fx.enabled = false; // Outline cũng là Shadow
                    // Lợi nhuận Thương mại dài 6–7 ký tự (133.300): dòng cũ rộng 160 làm chữ bị bóp / tràn khỏi thẻ
                    var row = t.transform.parent as RectTransform;
                    if (row != null) row.sizeDelta = new Vector2(Mathf.Max(row.sizeDelta.x, 230f), row.sizeDelta.y);
                }
            if (stats != null)
            {
                var srt = (RectTransform)stats.transform;
                srt.sizeDelta = new Vector2(Mathf.Max(srt.sizeDelta.x, 230f), srt.sizeDelta.y);
            }
            if (nameText != null)
            {
                // Tên: chữ trắng trơn trên nền nâu như thiết kế (viền + bóng dày làm nét chữ dính lại)
                foreach (var fx in nameText.GetComponents<Shadow>()) fx.enabled = false;
                var rt = nameText.rectTransform;
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Max(rt.sizeDelta.y, 60f));
                nameText.resizeTextForBestFit = true;
                // Cỡ chữ tên lấy từ thẻ mẫu trong scene (menu "Làng Cổ/Chữ popup: chuẩn hoá cỡ chữ", 06/12),
                // ShopPanel/LayoutSnapshot tự nhân theo tỉ lệ thẻ — không ép cỡ cố định ở đây nữa.
            }
        }

        public void Bind(ShopItem item, ShopTheme theme, ShopIcons icons, bool unlocked, Action<ShopCard> onClick)
        {
            ApplyTextStyle();
            Item = item;
            Unlocked = unlocked;

            // Nền thẻ: mục nào chưa có nền khoá riêng thì tô tối nền mở
            bool hasLockedSprite = theme.cardLocked != null;
            background.sprite = unlocked || !hasLockedSprite ? theme.cardOpen : theme.cardLocked;
            background.color = unlocked || hasLockedSprite ? Color.white : LockedCardTint;

            art.sprite = item.icon;
            art.enabled = item.icon != null;
            art.color = unlocked ? Color.white : LockedArt;

            nameText.text = string.IsNullOrWhiteSpace(item.shortName) ? item.displayName : item.shortName;
            nameText.color = unlocked ? Color.white : LockedName;

            var lines = ShopFormat.CardStats(item);
            for (int i = 0; i < statIcons.Length; i++)
            {
                bool on = i < lines.Count;
                statIcons[i].transform.parent.gameObject.SetActive(on);
                if (!on) continue;
                statIcons[i].sprite = icons.Get(lines[i].kind);
                statTexts[i].text = lines[i].value;
            }
            stats.alpha = unlocked ? 1f : 0.45f;

            lockStar.SetActive(!unlocked);
            levelText.text = item.requiredLevel.ToString();
            gem.SetActive(item.special);

            // Thẻ khoá không có nút giá (vẫn giữ chỗ để các thẻ thẳng hàng)
            priceGroup.alpha = unlocked ? 1f : 0f;
            priceGroup.blocksRaycasts = unlocked;

            // Công trình bán bằng nén vàng: nút vàng + icon nén vàng; còn lại nút xanh + đồng xu
            bool gold = ShopRules.PaysGold(item); // nhà vàng, hoặc nhà dân cư thường khi hết lượt mua bằng xu
            priceText.text = ShopFormat.Number(gold ? ShopRules.GoldCost(item) : item.price);
            var btnImg = priceButton.image;
            var btnSprite = gold ? icons.buttonGold : icons.buttonCoin;
            if (btnImg != null && btnSprite != null) btnImg.sprite = btnSprite;
            if (priceIcon == null) { var t = priceButton.transform.Find("Icon"); if (t) priceIcon = t.GetComponent<Image>(); }
            var iconSprite = gold ? icons.ingot : icons.coin;
            if (priceIcon != null && iconSprite != null)
            {
                priceIcon.sprite = iconSprite;
                priceIcon.preserveAspect = true;
            }

            cardButton.onClick.RemoveAllListeners();
            priceButton.onClick.RemoveAllListeners();
            cardButton.onClick.AddListener(() => onClick(this));
            priceButton.onClick.AddListener(() => onClick(this));
        }
    }
}
