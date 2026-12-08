using System;
using LangCo.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Popup nâng cấp công trình (chạm vào công trình đã xây), theo "Popup nâng cấp công trình (xem trước)":
    /// thẻ ảnh + "Cấp X", dòng chỉ số (giá trị hiện tại + mức tăng xanh), nhãn "Nâng cấp lên cấp X" màu theo mục,
    /// nút giá (vàng = ngay lập tức, xanh = tiền đồng + thời gian), ô sao XP dưới nút,
    /// 3 nút bên trái: Di chuyển / Phá dỡ / Cất vào kho.
    /// </summary>
    public class UpgradePopup : MonoBehaviour
    {
        public PopupAnim anim;
        public Image frame;
        public Text title;
        public Button closeButton;
        public Text rarityText;
        public Image cardBackground, art;
        public Text sizeText, levelText;

        [Header("Dòng chỉ số")]
        public Text statLabel;
        public Image statIcon;
        public Text statValue, statDelta;

        [Header("Nâng cấp")]
        public Image upgradePill;
        public Text upgradePillText;
        [Tooltip("Nhãn \"Nâng cấp lên cấp X\" theo mục: Dân cư, Thương mại, Cộng đồng, Trang trí")]
        public Sprite[] upgradePills = new Sprite[4];
        public Text instantLabel, normalLabel;
        public Button instantButton, buyButton;
        public Text instantPriceText, priceText;
        public GameObject instantXp, normalXp;
        public Text instantXpText, normalXpText;

        [Header("Nút bên trái")]
        public Button moveButton, demolishButton, storeButton;

        public ShopTheme[] themes;
        public ShopIcons icons;

        /// <summary>true = nâng cấp ngay bằng nén vàng.</summary>
        public event Action<bool> UpgradePressed;
        public event Action MovePressed, DemolishPressed, StorePressed, Closed;

        public bool IsOpen => anim != null && anim.IsOpen;

        bool wired;
        float goldX, coinX, centerX;
        string pillDefault;
        float pillMessageUntil;

        void Wire()
        {
            if (wired) return;
            wired = true;
            goldX = ((RectTransform)instantButton.transform).anchoredPosition.x;
            coinX = ((RectTransform)buyButton.transform).anchoredPosition.x;
            centerX = (goldX + coinX) * 0.5f;
            closeButton.onClick.AddListener(Close);
            instantButton.onClick.AddListener(() => UpgradePressed?.Invoke(true));
            buyButton.onClick.AddListener(() => UpgradePressed?.Invoke(false));
            moveButton.onClick.AddListener(() => MovePressed?.Invoke());
            demolishButton.onClick.AddListener(() => DemolishPressed?.Invoke());
            storeButton.onClick.AddListener(() => StorePressed?.Invoke());
        }

        // ---------- Dòng đếm ngược lợi nhuận (công trình Thương mại đã xây) ----------
        RectTransform timerRow;
        Text timerValue;
        Func<string> timerSource;
        float nextTick;

        /// <summary>Hiện dòng "Thời gian đến khi có lợi nhuận" chạy lùi; source = null thì ẩn.</summary>
        public void SetProfitTimer(Func<string> source)
        {
            if (source != null) EnsureTimerRow();
            timerSource = source;
            if (timerRow != null) timerRow.gameObject.SetActive(source != null);
            nextTick = 0f;
            TickTimer();
        }

        void EnsureTimerRow()
        {
            if (timerRow != null || statLabel == null) return;
            timerRow = CloneStatRow("ProfitTimerRow", 2, "Thời gian đến khi có lợi nhuận", StatKind.Time, out timerValue);
        }

        // ---------- Dòng "Lợi nhuận" XP (sao) mỗi lần thu (Thương mại) ----------
        RectTransform xpRow;
        Text xpValue;

        void SetProfitXp(int xp)
        {
            if (xp > 0 && xpRow == null && statLabel != null)
                xpRow = CloneStatRow("ProfitXpRow", 1, "Lợi nhuận", StatKind.Xp, out xpValue);
            if (xpRow != null) xpRow.gameObject.SetActive(xp > 0);
            if (xp > 0) xpValue.text = ShopFormat.Number(xp);
        }

        /// <summary>Nhân bản dòng chỉ số chính (cùng khung, chữ, icon) xuống vị trí thứ slot (1 = ngay dưới).</summary>
        RectTransform CloneStatRow(string name, int slot, string labelText, StatKind kind, out Text value)
        {
            var statRow = (RectTransform)statLabel.transform.parent;
            var row = Instantiate(statRow, statRow.parent);
            row.name = name;
            row.anchoredPosition = statRow.anchoredPosition + new Vector2(0f, -slot * (statRow.rect.height + 16f));
            row.Find(PathFrom(statRow, statLabel.transform)).GetComponent<Text>().text = labelText;
            var icon = row.Find(PathFrom(statRow, statIcon.transform)).GetComponent<Image>();
            if (icons != null) icon.sprite = icons.Get(kind);
            value = row.Find(PathFrom(statRow, statValue.transform)).GetComponent<Text>();
            row.Find(PathFrom(statRow, statDelta.transform)).gameObject.SetActive(false);
            return row;
        }

        static string PathFrom(Transform root, Transform t)
        {
            string p = t.name;
            for (var x = t.parent; x != null && x != root; x = x.parent) p = x.name + "/" + p;
            return p;
        }

        void TickTimer()
        {
            if (timerSource == null || timerValue == null) return;
            timerValue.text = timerSource();
        }

        void UpdateTimer()
        {
            if (timerSource == null || !IsOpen || Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 0.25f;
            TickTimer();
        }

        /// <summary>busy = công trình đang xây / đang nâng cấp (chưa nâng tiếp, chưa di chuyển được).</summary>
        /// <summary>Hệ số giá nâng cấp lần mở này (BuildingLayer đặt; lời nhờ "Nâng cấp" = 0,8).</summary>
        public static float priceFactor = 1f;

        public void Show(ShopItem item, int level, bool busy, int occupants = -1)
        {
            Wire();
            SetProfitTimer(null); // người gọi bật lại cho công trình Thương mại
            int c = (int)item.category;
            var theme = themes != null && c < themes.Length ? themes[c] : null;
            if (theme != null)
            {
                frame.sprite = theme.frameSmall ? theme.frameSmall : theme.frame;
                cardBackground.sprite = theme.cardOpen;
                instantLabel.color = normalLabel.color = theme.accent;
            }
            title.text = item.displayName;
            rarityText.text = item.rarity;
            art.sprite = item.icon;
            art.enabled = item.icon != null;
            sizeText.text = item.size;
            levelText.text = "Cấp " + level;
            // Trang trí không nâng cấp (người dùng 02/12): ẩn "Cấp X" + cả khu nâng cấp, chỉ còn chỉ số Hạnh phúc
            // và các nút Di chuyển / Phá dỡ / Cất vào kho. Khu nâng cấp chỉ hiện tạm khi Flash (vd. xác nhận phá dỡ).
            noUpgrade = item.category == ShopCategory.TrangTri;
            levelText.gameObject.SetActive(!noUpgrade);
            SetUpgradeBox(!noUpgrade);
            if (upgradePills != null && c < upgradePills.Length && upgradePills[c] != null) upgradePill.sprite = upgradePills[c];

            int max = item.MaxLevel;
            bool maxed = level >= max;
            var now = item.Level(level);
            var next = maxed ? null : item.Level(level + 1);

            // Dòng chỉ số chính của từng mục (theo thiết kế): Cư dân / Lợi nhuận / Hạnh phúc
            long cur, nxt;
            switch (item.category)
            {
                case ShopCategory.DanCu:
                    statLabel.text = "Cư dân";
                    statIcon.sprite = icons.Get(StatKind.Population);
                    cur = now.population; nxt = next != null ? next.population : cur;
                    statValue.text = $"{ShopFormat.Number(occupants >= 0 ? occupants : cur)}/{ShopFormat.Number(cur)}"; // cư dân đã đến / sức chứa
                    break;
                case ShopCategory.ThuongMai:
                    statLabel.text = "Lợi nhuận";
                    statIcon.sprite = icons.Get(StatKind.Profit);
                    cur = now.profit; nxt = next != null ? next.profit : cur;
                    statValue.text = ShopFormat.Number(cur);
                    break;
                default:
                    statLabel.text = "Hạnh phúc";
                    statIcon.sprite = icons.Get(StatKind.Happiness);
                    cur = now.happiness; nxt = next != null ? next.happiness : cur;
                    statValue.text = ShopFormat.Number(cur);
                    break;
            }
            SetProfitXp(item.category == ShopCategory.ThuongMai ? item.profitXp : 0);
            long delta = nxt - cur;
            statDelta.text = "+" + ShopFormat.Number(delta);
            statDelta.gameObject.SetActive(!noUpgrade && !maxed && delta > 0);

            // Khu nâng cấp
            bool canUpgrade = !noUpgrade && !maxed && !busy;
            pillDefault = maxed ? "Đã đạt cấp tối đa" : busy ? "Đang xây..." : $"Nâng cấp lên cấp {level + 1}";
            upgradePillText.text = pillDefault;
            pillMessageUntil = 0f;
            long cost = next != null ? (long)System.Math.Round(next.cost * (double)priceFactor) : 0;
            if (priceFactor < 0.999f && canUpgrade) { pillDefault += $" (giảm {Mathf.RoundToInt((1f - priceFactor) * 100f)}%)"; upgradePillText.text = pillDefault; }
            // Excel chưa có giá nâng cấp ngay bằng nén vàng -> ẩn nút vàng; chưa có XP nâng cấp ("Nâng cấp không cho XP") -> ẩn ô sao
            bool showGold = false;
            bool showCoin = canUpgrade;
            priceText.text = ShopFormat.Number(cost);
            instantPriceText.text = "";
            instantLabel.text = "Ngay lập tức";
            normalLabel.text = ShopFormat.Duration(ShopRules.UpgradeSeconds(cost), false);
            Place(instantButton, instantLabel, showGold, showCoin ? goldX : centerX);
            Place(buyButton, normalLabel, showCoin, showGold ? coinX : centerX);
            if (instantXp != null) instantXp.SetActive(false);
            if (normalXp != null) normalXp.SetActive(false);

            moveButton.interactable = !busy;
            anim.dimAlpha = ShopBuyPopup.DimAlpha;
            anim.Show();
        }

        /// <summary>Hiện chữ tạm trên nhãn nâng cấp (vd. "Bấm lần nữa để phá dỡ"), vài giây sau trả lại.</summary>
        public void Flash(string text, float seconds = 2.5f)
        {
            if (noUpgrade) SetUpgradeBox(true); // trang trí: hiện tạm nhãn để đọc được thông báo
            upgradePillText.text = text;
            pillMessageUntil = Time.unscaledTime + seconds;
        }

        bool noUpgrade;

        /// <summary>Bật / tắt cả khu nâng cấp (khung + nhãn + nút giá).</summary>
        void SetUpgradeBox(bool on)
        {
            // nhãn nằm trong UpgradeBox/UpgradeLabel (LangCoUpgradeBuilder)
            var box = upgradePill != null ? upgradePill.transform : null;
            while (box != null && box.name != "UpgradeBox") box = box.parent;
            if (box != null) box.gameObject.SetActive(on);
            else if (upgradePill != null) upgradePill.gameObject.SetActive(on); // dự phòng: chỉ ẩn nhãn
        }

        void Update()
        {
            if (pillMessageUntil > 0f && Time.unscaledTime > pillMessageUntil)
            {
                pillMessageUntil = 0f;
                upgradePillText.text = pillDefault;
                if (noUpgrade) SetUpgradeBox(false);
            }
            UpdateTimer();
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

        public void Close()
        {
            if (anim != null && anim.IsOpen) anim.Hide();
            Closed?.Invoke();
        }
    }
}
