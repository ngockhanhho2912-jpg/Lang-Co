using LangCo.Gameplay;
using LangCo.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Popup nâng cấp công trình (chạm vào công trình đã xây).
    /// Ảnh riêng cắt từ Assets/UI/Shop/Shopchounity/POPUP NÂNG CẤP CÔNG TRÌNH UNITY.png -> Sprites/NangCap;
    /// khung, tiêu đề, nhãn phẩm cấp, thẻ ảnh, dòng chỉ số, nút giá, nút đóng dùng lại ảnh popup mua (theo ghi chú thiết kế).
    /// Bố cục đo từ "Popup nâng cấp công trình (xem trước).png" — trùng khung 1106 x 669 của popup mua.
    /// </summary>
    public static partial class LangCoSceneBuilder
    {
        static UpgradePopup lastUpgradePopup;

        static readonly Vector4 UpgradeLabelBorder = new Vector4(100, 0, 100, 0);
        static readonly Vector4 UpgradeXpBorder = new Vector4(80, 70, 80, 30);
        static readonly Color UpgradeDeltaGreen = new Color32(0x4C, 0x8A, 0x23, 0xFF);

        class UpgradeSprites
        {
            public Sprite[] labels;
            public Sprite xpBox, star, move, demolish, store;
        }

        /// <summary>Gọi trong lúc import (PrepareShopAssets) và lúc dựng (chỉ đọc).</summary>
        static UpgradeSprites LoadUpgradeSprites()
        {
            var u = new UpgradeSprites
            {
                labels = new Sprite[PlaceLabels.Length],
                xpBox = ShopSprite("NangCap/xp_box", UpgradeXpBorder),
                star = ShopSprite("NangCap/icon_star"),
                move = ShopSprite("NangCap/btn_move"),
                demolish = ShopSprite("NangCap/btn_demolish"),
                store = ShopSprite("NangCap/btn_store"),
            };
            for (int i = 0; i < PlaceLabels.Length; i++) u.labels[i] = ShopSprite("NangCap/" + PlaceLabels[i], UpgradeLabelBorder);
            return u;
        }

        static UpgradePopup BuildUpgradePopup(RectTransform safe, ShopSprites a)
        {
            var u = LoadUpgradeSprites();
            var theme = a.themes[0];

            var root = Stretch(UI("UpgradePopup", safe));
            var p = root.gameObject.AddComponent<UpgradePopup>();
            p.themes = a.themes;
            p.icons = a.icons;
            p.upgradePills = u.labels;
            p.anim = Popup(root, out var window);
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
            window.anchoredPosition = new Vector2(0f, -10f);
            window.sizeDelta = new Vector2(1106f, 669f);

            // Ô sao XP dưới 2 nút giá — vẽ TRƯỚC khung để nằm phía sau (thò ra dưới đáy popup như thiết kế)
            p.instantXp = XpBox(window, "InstantXp", u, 568f, out p.instantXpText);
            p.normalXp = XpBox(window, "NormalXp", u, 891f, out p.normalXpText);

            p.frame = SlicedImage(Stretch(UI("Frame", window)), theme.frameSmall, 1f, Hex("#F7E6C4"));
            p.frame.color = Color.white;
            p.frame.raycastTarget = true;
            p.instantXp.transform.SetAsFirstSibling();
            p.normalXp.transform.SetAsFirstSibling();

            var title = UI("Title", window);
            title.anchorMin = new Vector2(0f, 1f);
            title.anchorMax = new Vector2(1f, 1f);
            title.anchoredPosition = new Vector2(0f, -48f);
            title.sizeDelta = new Vector2(-260f, 58f);
            p.title = BigTitle(title, "Nhà tranh sân phơi", 48);
            FitText(p.title, 30, 48);

            p.closeButton = CloseButton(window, a.close, new Vector2(-68f, -49f), 62f);

            var tag = UI("Rarity", window);
            tag.anchorMin = tag.anchorMax = new Vector2(0.5f, 1f);
            tag.anchoredPosition = new Vector2(0f, -105f);
            tag.sizeDelta = new Vector2(157f, 50f);
            SlicedImage(tag, a.tagPill, a.tagPill ? a.tagPill.rect.height / 50f : 1f, Hex("#FFF8EA"));
            p.rarityText = DarkText(Stretch(UI("Text", tag)), "Thường", 26, TextAnchor.MiddleCenter, ShopDark);

            // Thẻ ảnh công trình + "Cấp X"
            var card = PlaceTopLeft(UI("Card", window), new Vector2(53f, -157f), new Vector2(CardW, 463f));
            p.cardBackground = AddImage(card, theme.cardOpen, Hex("#FDEFC4"));
            p.cardBackground.color = Color.white;
            var art = UI("Art", card);
            art.anchorMin = new Vector2(0.08f, 0.25f);
            art.anchorMax = new Vector2(0.92f, 0.9f);
            art.offsetMin = art.offsetMax = Vector2.zero;
            p.art = AddImage(art, null, Color.white);
            p.art.color = Color.white;
            p.art.preserveAspect = true;
            var size = UI("Size", card);
            size.anchorMin = size.anchorMax = size.pivot = Vector2.zero;
            size.anchoredPosition = new Vector2(14f, 463f * 0.18f + 12f);
            size.sizeDelta = new Vector2(68f, 48f);
            SlicedImage(size, a.sizeBox, 1f, Hex("#FFF8EA"));
            p.sizeText = DarkText(Stretch(UI("Text", size)), "2x2", 24, TextAnchor.MiddleCenter, ShopDark);
            var lv = UI("BuildingLevel", card);
            lv.anchorMin = Vector2.zero;
            lv.anchorMax = new Vector2(1f, 0.18f);
            lv.offsetMin = lv.offsetMax = Vector2.zero;
            p.levelText = HudText(lv, "Cấp 1", 32, TextAnchor.MiddleCenter);

            // Dòng chỉ số: "Cư dân ......  [icon] 15/15  +1"
            var row = PlaceTopLeft(UI("StatRow", window), new Vector2(406f, -157f), new Vector2(647f, 60f));
            SlicedImage(row, a.statField, a.statField ? a.statField.rect.height / 60f : 1f, Hex("#FFF8EA"));
            var label = Stretch(UI("Label", row));
            label.offsetMin = new Vector2(22f, 0f);
            p.statLabel = DarkText(label, "Cư dân", 28, TextAnchor.MiddleLeft, ShopDark);
            var val = UI("Value", row);
            val.anchorMin = val.anchorMax = val.pivot = new Vector2(1f, 0.5f);
            val.anchoredPosition = new Vector2(-22f, 0f);
            val.sizeDelta = new Vector2(360f, 50f);
            IconValueRow(val, 38f, 28, false, TextAnchor.MiddleRight, out p.statIcon, out p.statValue);
            p.statDelta = DarkText(UI("Delta", val), "+1", 28, TextAnchor.MiddleLeft, UpgradeDeltaGreen);

            // Khu nâng cấp
            var box = PlaceTopLeft(UI("UpgradeBox", window), new Vector2(406f, -474f), new Vector2(647f, 153f));
            SlicedImage(box, a.buyBox, 1f, Hex("#FFF8EA"));
            var pill = UI("UpgradeLabel", box);
            pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 1f);
            pill.anchoredPosition = new Vector2(0f, 2f);
            pill.sizeDelta = new Vector2(300f, 58f);
            p.upgradePill = AddImage(pill, u.labels[0], Hex("#7B1E22"));
            if (u.labels[0]) { p.upgradePill.type = Image.Type.Sliced; p.upgradePill.pixelsPerUnitMultiplier = u.labels[0].rect.height / 58f; }
            p.upgradePillText = HudText(Stretch(UI("Text", pill)), "Nâng cấp lên cấp 2", 26, TextAnchor.MiddleCenter);

            p.instantLabel = BuyLabel(box, "InstantLabel", 162f, "Ngay lập tức", theme.accent);
            p.normalLabel = BuyLabel(box, "TimeLabel", 485f, "1 phút", theme.accent);
            p.instantButton = PriceButton(box, "InstantButton", 162f, a.btnYellow, Hex("#F5C033"), a.icons.ingot, 62f, false, out p.instantPriceText);
            p.buyButton = PriceButton(box, "BuyButton", 485f, a.btnGreen, Hex("#6DAA3A"), a.icons.coin, 50f, true, out p.priceText);

            // 3 nút tác vụ bên trái popup: Di chuyển / Phá dỡ / Cất vào kho
            p.moveButton = SideAction(window, "Move", u.move, -193f);
            p.demolishButton = SideAction(window, "Demolish", u.demolish, -332f);
            p.storeButton = SideAction(window, "Store", u.store, -471f);

            root.SetAsLastSibling();
            root.gameObject.SetActive(false);
            return p;
        }

        static GameObject XpBox(RectTransform window, string name, UpgradeSprites u, float centerX, out Text text)
        {
            var rt = UI(name, window);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(centerX, -646f);
            rt.sizeDelta = new Vector2(218f, 52f);
            var img = AddImage(rt, u.xpBox, Hex("#F0D9AE"));
            if (u.xpBox) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = u.xpBox.rect.height / 52f; }
            var h = UI("Content", rt);
            Stretch(h);
            h.offsetMin = new Vector2(0f, 2f);
            var hl = h.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var star = UI("Star", h);
            var si = AddImage(star, u.star, Hex("#F5C033"));
            si.preserveAspect = true;
            var le = star.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = 34f;
            text = DarkText(UI("Text", h), "+8", 28, TextAnchor.MiddleLeft, ShopDark);
            return rt.gameObject;
        }

        static Button SideAction(RectTransform window, string name, Sprite sprite, float y)
        {
            var rt = UI(name, window);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(-38f, y);
            rt.sizeDelta = SizeForWidth(sprite, 112f, 628f / 676f);
            AddImage(rt, sprite, Hex("#C8553D"));
            return HudButton(rt);
        }
    }
}
