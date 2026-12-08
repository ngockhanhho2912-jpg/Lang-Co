using System;
using System.Collections.Generic;
using LangCo.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Shop
{
    /// <summary>
    /// Shop xây dựng: popup có 5 tab (Chìa khoá, Dân cư, Thương mại, Cộng đồng, Trang trí),
    /// danh sách thẻ vuốt ngang, thẻ khoá theo level người chơi, bấm thẻ mở popup mua.
    /// </summary>
    public class ShopPanel : MonoBehaviour
    {
        [Serializable]
        public class Tab
        {
            [Tooltip("Để trống = tab chưa có nội dung (Chìa khoá)")]
            public bool hasCategory = true;
            public ShopCategory category;
            public Button button;
            public RectTransform visual;   // phần to lên / nổi lên khi chọn
            public GameObject glow;
            public GameObject badge;
            public Text badgeText;
            [NonSerialized] public Vector2 basePos;
        }

        public ShopCatalog catalog;
        public GameHud hud;
        [Tooltip("Lớp công trình trên map: mua xong thì đặt công trình ở đây")]
        public BuildingLayer buildings;
        [Tooltip("Thứ tự: Dân cư, Thương mại, Cộng đồng, Trang trí")]
        public ShopTheme[] themes = new ShopTheme[4];
        public ShopIcons icons = new ShopIcons();

        [Header("Khung shop")]
        public PopupAnim anim;
        public Image frame;
        public Text title;
        public Button closeButton;
        public ScrollRect scroll;
        [Tooltip("Con trượt của thanh kéo — đổi sang màu của tab đang chọn")]
        public Image scrollThumb;
        public RectTransform content;
        public ShopCard cardTemplate;
        public Tab[] tabs;

        [Header("Popup mua")]
        public ShopBuyPopup buyPopup;

        [Header("Tab đang chọn")]
        public float selectedScale = 1.2f;
        public float selectedLift = 14f;

        [Header("Cỡ thẻ")]
        [Tooltip("Tỉ lệ thẻ tối đa so với thiết kế. Máy thấp hơn sẽ tự thu nhỏ thêm cho vừa.")]
        [Range(0.5f, 1f)] public float maxCardScale = 0.88f;

        /// <summary>Chiều cao dải thẻ theo thiết kế: lề trên 34 (chỗ cho huy hiệu ngũ giác) + thẻ 464 + khoảng 16 + nút 82 + lề dưới 14.</summary>
        public const float ContentDesignHeight = 610f;
        /// <summary>Lề trên của dải thẻ (đủ chỗ cho nửa trên huy hiệu ngũ giác).</summary>
        public const int ContentPadTop = 34;
        /// <summary>Vùng cuộn: mép trên nằm DƯỚI đường kẻ của khung popup (đường kẻ cách mép trên khung 129px),
        /// mép dưới nằm TRÊN thanh cuộn (thanh cuộn cao tới 116px tính từ đáy khung).</summary>
        public const float ViewportTop = 140f, ViewportBottom = 136f, ViewportSide = 30f;
        float lastViewportHeight = -1f, lastScale = -1f;
        LayoutSnapshot cardDesign;
        float designSpacing;
        RectOffset designPadding;

        readonly List<ShopCard> cards = new List<ShopCard>();
        ShopCategory current = ShopCategory.DanCu;

        public int PlayerLevel => hud != null ? hud.level : 1;

        /// <summary>Trang trí không bị khoá theo level: mọi cây/đồ trang trí mua được ngay từ level 1.</summary>
        static bool IsUnlocked(ShopItem item, int level) =>
            item.category == ShopCategory.TrangTri || level >= item.requiredLevel;

        void Awake()
        {
            closeButton.onClick.AddListener(Close);
            // 08/12 (người dùng): bỏ tab Chìa khoá (không dùng) — ẩn tab không có danh mục, dàn lại các tab còn lại cho cân giữa
            var shown = new List<RectTransform>();
            float gapX = 140f;
            foreach (var t in tabs)
            {
                var rt = t.visual != null ? t.visual.parent as RectTransform : null;
                if (rt == null) continue;
                if (!t.hasCategory) rt.gameObject.SetActive(false);
                else shown.Add(rt);
            }
            if (shown.Count > 1) gapX = Mathf.Abs(shown[1].anchoredPosition.x - shown[0].anchoredPosition.x);
            for (int i = 0; i < shown.Count; i++)
                shown[i].anchoredPosition = new Vector2((i - (shown.Count - 1) * 0.5f) * gapX, shown[i].anchoredPosition.y);
            foreach (var t in tabs)
            {
                var tab = t;
                tab.basePos = tab.visual.anchoredPosition;
                tab.button.onClick.AddListener(() => OnTab(tab));
            }
            if (hud != null)
            {
                if (hud.buildButton != null) hud.buildButton.onClick.AddListener(() => Open());
                hud.LevelChanged += _ => Refresh();
            }
            if (buyPopup != null) buyPopup.Bought += OnBought;

            // Cỡ chữ thẻ theo chuẩn UiFont (06/12) — đặt TRƯỚC khi chụp số đo để mọi thẻ nhân bản ra đều to như nhau
            cardTemplate.ApplyDesignFonts(maxCardScale);

            // Chụp số đo thiết kế của thẻ + dải thẻ trước khi co giãn
            cardDesign = LayoutSnapshot.Take(cardTemplate.transform);
            var hlg = content.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null)
            {
                designSpacing = hlg.spacing;
                designPadding = new RectOffset(hlg.padding.left, hlg.padding.right, ContentPadTop, hlg.padding.bottom);
            }
            content.localScale = Vector3.one;
            // Neo dải thẻ ở góc trên-trái (scene dựng từ bản cũ neo kiểu khác -> thẻ bị lệch xuống, mất nút)
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0f, 1f);
            // Vùng cuộn nằm giữa đường kẻ khung popup và thanh cuộn (scene dựng từ bản cũ cũng được sửa luôn)
            var vpRt = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            vpRt.offsetMin = new Vector2(ViewportSide, ViewportBottom);
            vpRt.offsetMax = new Vector2(-ViewportSide, -ViewportTop);
            cardTemplate.gameObject.SetActive(false);
        }

        // ----- Cho hướng dẫn chơi (TutorialManager) -----
        public bool IsOpen => anim != null && anim.IsOpen;
        public ShopCategory Current => current;

        /// <summary>Nút tab của mục (để chỉ tay).</summary>
        public RectTransform TabRect(ShopCategory category)
        {
            if (tabs != null) foreach (var t in tabs) if (t.hasCategory && t.category == category) return (RectTransform)t.button.transform;
            return null;
        }

        /// <summary>Thẻ đang hiện của công trình id (null nếu không thuộc mục đang mở).</summary>
        public RectTransform CardRect(string id)
        {
            foreach (var c in cards) if (c.gameObject.activeSelf && c.Item != null && c.Item.id == id) return (RectTransform)c.transform;
            return null;
        }

        public void Open() => Open(current);

        public void Open(ShopCategory category)
        {
            anim.Show();
            Select(category, true);
        }

        public void Close()
        {
            if (buyPopup != null) buyPopup.Close();
            anim.Hide();
        }

        /// <summary>Số đỏ trên tab (0 = ẩn). tabIndex: 0 Chìa khoá ... 4 Trang trí.</summary>
        public void SetBadge(int tabIndex, int count)
        {
            if (tabIndex < 0 || tabIndex >= tabs.Length || tabs[tabIndex].badge == null) return;
            tabs[tabIndex].badge.SetActive(count > 0);
            if (tabs[tabIndex].badgeText) tabs[tabIndex].badgeText.text = count.ToString();
        }

        /// <summary>Gọi khi người chơi lên level để mở khoá thẻ ngay trên màn hình.</summary>
        public void Refresh()
        {
            if (anim.IsOpen) Select(current, false);
        }

        void OnTab(Tab tab)
        {
            if (!tab.hasCategory) { Debug.Log("[Shop] Tab Chìa khoá: chưa có nội dung"); return; }
            if (tab.category != current) Select(tab.category, true);
        }

        void Select(ShopCategory category, bool resetScroll)
        {
            current = category;
            var theme = themes[(int)category];
            frame.sprite = theme.frame;
            title.text = theme.title;
            if (scrollThumb != null && theme.pill != null)
            {
                scrollThumb.sprite = theme.pill;
                scrollThumb.type = Image.Type.Sliced;
                float h = scrollThumb.rectTransform.rect.height;
                if (h > 0f) scrollThumb.pixelsPerUnitMultiplier = theme.pill.rect.height / h;
            }

            var items = catalog != null ? catalog.Of(category) : new List<ShopItem>();
            while (cards.Count < items.Count)
            {
                var c = Instantiate(cardTemplate, content);
                c.name = "Card";
                if (lastScale > 0f) cardDesign.Apply(c.transform, lastScale);
                cards.Add(c);
            }
            int level = PlayerLevel;
            for (int i = 0; i < cards.Count; i++)
            {
                bool on = i < items.Count;
                cards[i].gameObject.SetActive(on);
                if (on) cards[i].Bind(items[i], theme, icons, IsUnlocked(items[i], level), OnCardClicked);
            }

            FitCards();
            if (resetScroll)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                scroll.StopMovement();
                scroll.horizontalNormalizedPosition = 0f;
            }
        }

        void OnCardClicked(ShopCard card)
        {
            if (!card.Unlocked)
            {
                Debug.Log($"[Shop] {card.Item.displayName}: cần level {card.Item.requiredLevel}");
                return;
            }
            if (buyPopup != null) buyPopup.Show(card.Item, themes[(int)card.Item.category], icons);
        }

        void OnBought(ShopItem item, bool instant)
        {
            Debug.Log(instant
                ? $"[Shop] Mua bằng nén vàng: {item.displayName} ({(item.PaidWithGold ? item.goldPrice : item.instantPrice)} nén vàng)"
                : $"[Shop] Mua bằng xu: {item.displayName} ({ShopFormat.Number(item.price)} xu)");
            Close();
            // Đóng shop -> công trình hiện trên map để kéo, xoay rồi đặt. Tiền trừ lúc bấm V (huỷ thì không mất tiền).
            if (buildings != null) buildings.BeginPlacement(item, instant);
        }

        /// <summary>Thu nhỏ dải thẻ cho vừa chiều cao vùng cuộn (mỗi máy một tỉ lệ màn hình/safe area).</summary>
        void FitCards()
        {
            var vp = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            float h = vp.rect.height;
            lastViewportHeight = h;
            if (h <= 0f) return;
            float s = Mathf.Min(maxCardScale, h / ContentDesignHeight);

            // Tính lại kích thước thật (không dùng localScale) để chữ vẽ đúng cỡ, không nhoè
            if (!Mathf.Approximately(s, lastScale))
            {
                lastScale = s;
                cardDesign.Apply(cardTemplate.transform, s);
                foreach (var c in cards) cardDesign.Apply(c.transform, s);
                var hlg = content.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null && designPadding != null)
                {
                    hlg.spacing = designSpacing * s;
                    hlg.padding = new RectOffset(Mathf.RoundToInt(designPadding.left * s), Mathf.RoundToInt(designPadding.right * s),
                                                 Mathf.RoundToInt(designPadding.top * s), Mathf.RoundToInt(designPadding.bottom * s));
                }
            }
            content.sizeDelta = new Vector2(content.sizeDelta.x, ContentDesignHeight * s);
            // Căn giữa theo chiều dọc phần còn trống
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, -(h - ContentDesignHeight * s) * 0.5f);
            LayoutRebuilder.MarkLayoutForRebuild(content);
        }

        void Update()
        {
            if (!anim.IsOpen) return;
            var vp = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            // xoay máy / đổi safe area / sửa Max Card Scale trong Inspector lúc đang Play
            if (!Mathf.Approximately(vp.rect.height, lastViewportHeight) ||
                !Mathf.Approximately(Mathf.Min(maxCardScale, vp.rect.height / ContentDesignHeight), lastScale))
                FitCards();
            float k = Ease.Damp(18f, Time.unscaledDeltaTime);
            foreach (var t in tabs)
            {
                bool sel = t.hasCategory && t.category == current;
                var targetScale = Vector3.one * (sel ? selectedScale : 1f);
                var targetPos = t.basePos + (sel ? new Vector2(0f, selectedLift) : Vector2.zero);
                t.visual.localScale = Vector3.Lerp(t.visual.localScale, targetScale, k);
                t.visual.anchoredPosition = Vector2.Lerp(t.visual.anchoredPosition, targetPos, k);
                if (t.glow) t.glow.SetActive(sel);
            }
        }
    }
}
