using System.Collections.Generic;
using System.IO;
using LangCo.Gameplay;
using LangCo.Shop;
using LangCo.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Dựng Shop xây dựng vào scene Game (gọi từ BuildGame).
    /// Ảnh lấy từ Assets/UI/Shop/Sprites (đã cắt sẵn từ các sheet của bạn).
    /// Số liệu nằm ở Assets/Data/ShopCatalog.asset — dựng lại scene KHÔNG ghi đè số bạn đã sửa.
    /// Bố cục đo từ ảnh xem trước (khung tham chiếu cao 1080).
    /// </summary>
    public static partial class LangCoSceneBuilder
    {
        const string ShopArtRoot = "Assets/UI/Shop/Sprites";
        const string ShopCatalogPath = "Assets/Data/ShopCatalog.asset";
        static readonly List<string> ShopMissing = new List<string>();

        static readonly Color ShopDark = Hex("#3E1E0E");

        // Viền 9-slice (trái, dưới, phải, trên) theo pixel ảnh
        static readonly Vector4 FrameBorder = new Vector4(50, 60, 50, 150);
        static readonly Vector4 ButtonBorder = new Vector4(30, 0, 30, 0);
        static readonly Vector4 FieldBorder = new Vector4(24, 0, 24, 0);
        static readonly Vector4 BoxBorder = new Vector4(24, 24, 24, 24);
        static readonly Vector4 PillBorder = new Vector4(30, 0, 30, 0);
        static readonly Vector4 TrackBorder = new Vector4(14, 0, 14, 0);
        static readonly Vector4 ThumbBorder = new Vector4(10, 0, 10, 0);
        static readonly Vector4 SmallBoxBorder = new Vector4(14, 14, 14, 14);

        // Kích thước thẻ (đơn vị canvas)
        const float CardW = 314f, CardH = 464f, PriceH = 82f, PriceGap = 16f; // nút giá to hơn thiết kế 1 chút (theo yêu cầu)

        static readonly string[] ThemeDirs = { "DanCu", "ThuongMai", "CongDong", "TrangTri" };
        static readonly string[] ThemeTitles = { "Dân cư", "Thương mại", "Cộng đồng", "Trang trí" };
        static readonly string[] ThemeAccents = { "#7B1E22", "#2F6DB5", "#D08A1E", "#4A6B2E" };

        static bool shopImportMode;

        /// <summary>
        /// Gọi ĐẦU TIÊN khi dựng màn chơi (trước khi tạo map/scene): import + cài đặt mọi ảnh shop
        /// và cập nhật ShopCatalog. Sau đó BuildShop chỉ đọc, không import gì nữa — tránh việc
        /// Unity làm mới AssetDatabase giữa chừng làm hỏng object đang dựng.
        /// </summary>
        static void PrepareShopAssets()
        {
            ShopMissing.Clear();
            shopImportMode = true;
            try
            {
                BuildShopSprites(out _);
                LoadRoadSprites(); // ảnh thanh Làm đường
                EnsureShopCatalog();
                PrepareLevelData(); // huy hiệu level (vòng XP) + tab "Level XP"
                PrepareLandData();  // giá các khu đất (tab "Khu đất")
                EnsureQuestCatalog(); // thành tích + nhiệm vụ hằng ngày (tab Thành tích, Nhiệm vụ hàng ngày)
            }
            finally { shopImportMode = false; }
        }

        class ShopSprites
        {
            public Sprite star, gem, close, btnGreen, btnYellow, track, thumb, tabBase, tabBadge, tagPill, sizeBox, statField, buyBox;
            public Sprite[] tabIcons;
            public ShopIcons icons;
            public ShopTheme[] themes;
        }

        static void BuildShop(RectTransform canvas, RectTransform safe, GameHud hud)
        {
            BuildShopSprites(out var a);
            var star = a.star; var gem = a.gem; var close = a.close; var btnGreen = a.btnGreen; var btnYellow = a.btnYellow;
            var track = a.track; var thumb = a.thumb; var tabBase = a.tabBase; var tabBadge = a.tabBadge; var tagPill = a.tagPill;
            var sizeBox = a.sizeBox; var statField = a.statField; var buyBox = a.buyBox; var tabIcons = a.tabIcons;
            var icons = a.icons; var themes = a.themes;
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(ShopCatalogPath);

            BuildShopUI(canvas, safe, hud, catalog, star, gem, close, btnGreen, btnYellow, track, thumb, tabBase, tabBadge,
                        tagPill, sizeBox, statField, buyBox, tabIcons, icons, themes);
            // Popup nâng cấp (chạm vào công trình đã xây) — dùng lại ảnh popup mua, xem LangCoUpgradeBuilder.cs
            lastUpgradePopup = BuildUpgradePopup(safe, a);
            lastLandPopup = BuildLandPopup(safe, a); // popup "Mở rộng" (mua đất), xem LangCoLandBuilder.cs
        }

        static void BuildShopSprites(out ShopSprites a)
        {
            a = new ShopSprites();
            a.star = ShopSprite("Common/star_big");
            a.gem = ShopSprite("Common/gem");
            a.close = ShopSprite("Common/btn_close");
            a.btnGreen = ShopSprite("Common/btn_green", ButtonBorder);
            a.btnYellow = ShopSprite("Common/btn_yellow", ButtonBorder);
            a.track = ShopSprite("Common/scroll_track", TrackBorder);
            a.thumb = ShopSprite("Common/scroll_thumb", ThumbBorder);
            a.tabBase = ShopSprite("Common/tab_base");
            a.tabBadge = ShopSprite("Common/tab_badge");
            a.tagPill = ShopSprite("Common/tag_pill", PillBorder);
            a.sizeBox = ShopSprite("Common/size_box", SmallBoxBorder);
            a.statField = ShopSprite("Common/stat_field", FieldBorder);
            a.buyBox = ShopSprite("Common/buy_box", BoxBorder);
            a.tabIcons = new[]
            {
                ShopSprite("Common/tab_icon_key"), ShopSprite("Common/tab_icon_people"), ShopSprite("Common/tab_icon_trade"),
                ShopSprite("Common/tab_icon_happy"), ShopSprite("Common/tab_icon_decor")
            };
            // Icon chỉ số: dùng bản to của tab cho người/hạnh phúc/cặp (nét hơn bản icon nhỏ)
            a.icons = new ShopIcons
            {
                coin = ShopSprite("Common/icon_coin"),
                ingot = ShopSprite("Common/icon_ingot"),
                star = a.star,
                people = a.tabIcons[1],
                work = a.tabIcons[2],
                happy = a.tabIcons[3],
                time = ShopSprite("Common/icon_time"),
                buttonCoin = a.btnGreen,
                buttonGold = a.btnYellow,
            };

            a.themes = new ShopTheme[4];
            for (int i = 0; i < 4; i++)
            {
                string d = ThemeDirs[i];
                a.themes[i] = new ShopTheme
                {
                    title = ThemeTitles[i],
                    frame = ShopSprite(d + "/popup_big", FrameBorder),
                    frameSmall = ShopSprite(d + "/popup_small", FrameBorder),
                    cardOpen = ShopSprite(d + "/card_open"),
                    cardLocked = File.Exists($"{ShopArtRoot}/{d}/card_locked.png") ? ShopSprite(d + "/card_locked") : null,
                    pill = ShopSprite(d + "/pill", PillBorder),
                    accent = Hex(ThemeAccents[i]),
                };
            }
        }

        static void BuildShopUI(RectTransform canvas, RectTransform safe, GameHud hud, ShopCatalog catalog,
                                Sprite star, Sprite gem, Sprite close, Sprite btnGreen, Sprite btnYellow, Sprite track, Sprite thumb,
                                Sprite tabBase, Sprite tabBadge, Sprite tagPill, Sprite sizeBox, Sprite statField, Sprite buyBox,
                                Sprite[] tabIcons, ShopIcons icons, ShopTheme[] themes)
        {
            // ---- Shop ----
            var panel = canvas.gameObject.AddComponent<ShopPanel>();
            panel.hud = hud;
            panel.catalog = catalog;
            panel.themes = themes;
            panel.icons = icons;

            var root = Stretch(UI("Shop", safe));
            panel.anim = Popup(root, out var window);
            window.anchorMin = Vector2.zero;
            window.anchorMax = Vector2.one;
            window.offsetMin = new Vector2(-12f, 75f);   // tràn qua mép màn như ảnh mẫu
            window.offsetMax = new Vector2(12f, -182f);  // chừa chỗ cho level + tiền ở trên
            panel.frame = SlicedImage(window, themes[0].frame, 1f, Hex("#F7E6C4"));
            panel.frame.raycastTarget = true;

            var title = UI("Title", window);
            title.anchorMin = new Vector2(0f, 1f);
            title.anchorMax = new Vector2(1f, 1f);
            title.anchoredPosition = new Vector2(0f, -55f);
            title.sizeDelta = new Vector2(-300f, 80f);
            panel.title = BigTitle(title, ThemeTitles[0], 50);

            panel.closeButton = CloseButton(window, close, new Vector2(-115f, -55f), 66f);

            // Danh sách vuốt ngang
            var viewport = UI("Scroll", window);
            Stretch(viewport);
            viewport.offsetMin = new Vector2(ShopPanel.ViewportSide, ShopPanel.ViewportBottom);
            viewport.offsetMax = new Vector2(-ShopPanel.ViewportSide, -ShopPanel.ViewportTop);
            var vpImg = AddImage(viewport, null, Color.clear);
            vpImg.raycastTarget = true; // vuốt được cả ở khoảng trống giữa các thẻ
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = UI("Content", viewport);
            // Neo góc trên-trái, cao cố định theo thiết kế; ShopPanel thu nhỏ cả dải thẻ (localScale)
            // cho vừa chiều cao vùng cuộn của từng máy -> thẻ và nút giá không bao giờ bị cắt.
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, ShopPanel.ContentDesignHeight);
            var hlg = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 29f;
            hlg.padding = new RectOffset(101, 60, ShopPanel.ContentPadTop, 0);
            hlg.childAlignment = TextAnchor.UpperLeft;
            hlg.childControlWidth = hlg.childControlHeight = false;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            sr.viewport = viewport;
            sr.content = content;
            sr.horizontal = true;
            sr.vertical = false;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.decelerationRate = 0.12f;
            sr.scrollSensitivity = 40f;
            panel.scroll = sr;
            panel.content = content;

            // Thanh cuộn
            var sbRt = UI("Scrollbar", window);
            sbRt.anchorMin = new Vector2(0f, 0f);
            sbRt.anchorMax = new Vector2(1f, 0f);
            sbRt.anchoredPosition = new Vector2(0f, 105f);
            sbRt.sizeDelta = new Vector2(-332f, 21f);
            SlicedImage(sbRt, track, track ? track.rect.height / 21f : 1f, Hex("#D9C4A0"));
            var sliding = Stretch(UI("Sliding", sbRt));
            sliding.offsetMin = new Vector2(3f, 3f);
            sliding.offsetMax = new Vector2(-3f, -3f);
            var handle = Stretch(UI("Handle", sliding));
            // Con trượt dùng nhãn "Mua" của từng tab (đỏ / xanh dương / vàng / xanh lá) -> đổi màu theo tab
            var thumbSprite = themes[0].pill ? themes[0].pill : thumb;
            var thumbImg = SlicedImage(handle, thumbSprite, thumbSprite ? thumbSprite.rect.height / 15f : 1f, Hex("#C4553B"));
            thumbImg.raycastTarget = true;
            panel.scrollThumb = thumbImg;
            var sb = sbRt.gameObject.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.LeftToRight;
            sb.handleRect = handle;
            sb.targetGraphic = thumbImg;
            sb.transition = Selectable.Transition.None;
            sr.horizontalScrollbar = sb;
            sr.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            panel.cardTemplate = BuildCardTemplate(content, themes[0], star, gem, btnGreen, icons.coin);

            // Tab dưới đáy
            var tabsRt = UI("Tabs", window);
            tabsRt.anchorMin = tabsRt.anchorMax = new Vector2(0.5f, 0f);
            tabsRt.anchoredPosition = new Vector2(0f, 12f);
            tabsRt.sizeDelta = new Vector2(720f, 150f);
            string[] tabNames = { "TabKey", "TabDanCu", "TabThuongMai", "TabCongDong", "TabTrangTri" };
            var tabs = new ShopPanel.Tab[5];
            for (int i = 0; i < 5; i++)
                tabs[i] = BuildTab(tabsRt, tabNames[i], (i - 2) * 140f, tabBase, tabIcons[i], tabBadge, i);
            panel.tabs = tabs;

            // ---- Popup mua ----
            panel.buyPopup = BuildBuyPopup(safe, themes[0], icons, close, tagPill, sizeBox, statField, buyBox, btnYellow, btnGreen);

            // Thứ tự vẽ: shop đè lên map + nút, dưới level/tiền; popup mua đè lên tất cả
            root.SetAsLastSibling();
            foreach (var n in new[] { "Level", "Gold", "Coin", "Builders" })
            {
                var t = safe.Find(n);
                if (t) t.SetAsLastSibling();
            }
            panel.buyPopup.transform.SetAsLastSibling();

            root.gameObject.SetActive(false);
            panel.buyPopup.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------------

        static ShopCard BuildCardTemplate(RectTransform content, ShopTheme theme, Sprite star, Sprite gem, Sprite btnGreen, Sprite coin)
        {
            var card = UI("CardTemplate", content);
            card.sizeDelta = new Vector2(CardW, CardH + PriceGap + PriceH);
            var c = card.gameObject.AddComponent<ShopCard>();

            var bg = UI("Card", card);
            bg.anchorMin = new Vector2(0f, 1f);
            bg.anchorMax = new Vector2(1f, 1f);
            bg.pivot = new Vector2(0.5f, 1f);
            bg.anchoredPosition = Vector2.zero;
            bg.sizeDelta = new Vector2(0f, CardH);
            c.background = AddImage(bg, theme.cardOpen, Hex("#FDEFC4"));
            c.cardButton = MakeButton(c.background);
            bg.gameObject.AddComponent<ButtonJuice>();

            var art = UI("Art", bg);
            art.anchorMin = new Vector2(0.07f, 0.23f);
            art.anchorMax = new Vector2(0.93f, 0.83f);
            art.offsetMin = art.offsetMax = Vector2.zero;
            c.art = AddImage(art, null, Color.white);
            c.art.color = Color.white;
            c.art.preserveAspect = true;

            var stats = UI("Stats", bg);
            stats.anchorMin = stats.anchorMax = stats.pivot = new Vector2(1f, 1f);
            stats.anchoredPosition = new Vector2(-18f, -14f);
            stats.sizeDelta = new Vector2(230f, 92f); // đủ rộng cho lợi nhuận 6–7 ký tự (133.300)
            c.stats = stats.gameObject.AddComponent<CanvasGroup>();
            c.stats.blocksRaycasts = false;
            c.statIcons = new Image[2];
            c.statTexts = new Text[2];
            for (int i = 0; i < 2; i++)
            {
                var row = UI("Stat" + (i + 1), stats);
                row.anchorMin = row.anchorMax = row.pivot = new Vector2(1f, 1f);
                row.anchoredPosition = new Vector2(0f, -i * 46f);
                row.sizeDelta = new Vector2(230f, 44f);
                IconValueRow(row, 38f, 28, false, TextAnchor.MiddleRight, out c.statIcons[i], out c.statTexts[i]); // chữ nâu, không viền (bản xem trước)
            }

            var name = UI("Name", bg);
            // Khung tên chỉ cao 1 dòng: tên dài thì chữ tự nhỏ lại thay vì xuống dòng
            name.anchorMin = new Vector2(0.04f, 0.09f);
            name.anchorMax = new Vector2(0.96f, 0.09f);
            name.anchoredPosition = Vector2.zero;
            name.sizeDelta = new Vector2(0f, 60f); // đủ cao cho dấu tiếng Việt, không bị co chữ
            c.nameText = HudText(name, "Tên công trình", 30, TextAnchor.MiddleCenter);
            FitText(c.nameText, 22, 32);
            foreach (var fx in name.GetComponents<Shadow>()) Object.DestroyImmediate(fx); // chữ trắng trơn như thiết kế

            var lockStar = UI("LockStar", bg);
            lockStar.anchorMin = lockStar.anchorMax = new Vector2(0.5f, 0.55f);
            lockStar.sizeDelta = SizeForWidth(star, 150f, 1f);
            AddImage(lockStar, star, Hex("#F5C033"));
            var lvl = UI("Level", lockStar);
            Stretch(lvl);
            lvl.anchoredPosition = new Vector2(0f, -8f);
            c.levelText = DarkText(lvl, "2", 64, TextAnchor.MiddleCenter, Hex("#5A2A0E"));
            c.lockStar = lockStar.gameObject;
            lockStar.gameObject.SetActive(false);

            var gemRt = UI("Gem", card);
            gemRt.anchorMin = gemRt.anchorMax = new Vector2(0.5f, 1f);
            gemRt.anchoredPosition = Vector2.zero;
            gemRt.sizeDelta = new Vector2(62f, 62f);
            AddImage(gemRt, gem, Hex("#F2C230"));
            c.gem = gemRt.gameObject;
            gemRt.gameObject.SetActive(false);

            var price = UI("Price", card);
            price.anchorMin = new Vector2(0f, 0f);
            price.anchorMax = new Vector2(1f, 0f);
            price.pivot = new Vector2(0.5f, 0f);
            price.anchoredPosition = Vector2.zero;
            price.sizeDelta = new Vector2(0f, PriceH);
            var priceImg = SlicedImage(price, btnGreen, btnGreen ? btnGreen.rect.height / PriceH : 1f, Hex("#6DAA3A"));
            c.priceButton = MakeButton(priceImg);
            price.gameObject.AddComponent<ButtonBounce>();
            price.gameObject.AddComponent<ButtonJuice>();
            c.priceGroup = price.gameObject.AddComponent<CanvasGroup>();
            var pIcon = UI("Icon", price);
            pIcon.anchorMin = pIcon.anchorMax = new Vector2(0f, 0.5f);
            pIcon.anchoredPosition = new Vector2(44f, 0f);
            pIcon.sizeDelta = SizeForWidth(coin, 62f, 1f);
            c.priceIcon = AddImage(pIcon, coin, Hex("#8B5A2B"));
            c.priceIcon.preserveAspect = true;
            var pText = UI("Value", price);
            Stretch(pText);
            pText.offsetMin = new Vector2(76f, 0f);
            pText.offsetMax = new Vector2(-12f, 4f);
            c.priceText = HudText(pText, "13.000", 42, TextAnchor.MiddleCenter);
            return c;
        }

        static ShopPanel.Tab BuildTab(RectTransform parent, string name, float x, Sprite tabBase, Sprite icon, Sprite badge, int index)
        {
            var tab = UI(name, parent);
            tab.anchorMin = tab.anchorMax = new Vector2(0.5f, 0.5f);
            tab.anchoredPosition = new Vector2(x, 0f);
            tab.sizeDelta = SizeForWidth(tabBase, 119f, 0.93f);
            var hit = AddImage(tab, null, Color.clear);
            var t = new ShopPanel.Tab
            {
                hasCategory = index > 0,
                category = (ShopCategory)Mathf.Max(0, index - 1),
                button = HudButton((RectTransform)hit.transform),
            };

            var visual = Stretch(UI("Visual", tab));
            t.visual = visual;

            // Tab đang chọn chỉ to hơn + nổi lên, không có quầng sáng (theo yêu cầu)

            AddImage(Stretch(UI("Base", visual)), tabBase, Hex("#C4553B"));

            var ic = UI("Icon", visual);
            ic.anchorMin = ic.anchorMax = new Vector2(0.5f, 0.53f);
            ic.sizeDelta = FitBox(icon, 74f, 80f);
            AddImage(ic, icon, Color.white);

            var b = UI("Badge", visual);
            b.anchorMin = b.anchorMax = new Vector2(0.5f, 0.5f);
            b.anchoredPosition = new Vector2(44f, -44f);
            b.sizeDelta = new Vector2(46f, 46f);
            AddImage(b, badge, Hex("#E03A2A"));
            t.badgeText = HudText(Stretch(UI("Count", b)), "0", 20, TextAnchor.MiddleCenter);
            t.badge = b.gameObject;
            b.gameObject.SetActive(false);
            return t;
        }

        static ShopBuyPopup BuildBuyPopup(RectTransform safe, ShopTheme theme, ShopIcons icons, Sprite close, Sprite tagPill,
                                          Sprite sizeBox, Sprite statField, Sprite buyBox, Sprite btnYellow, Sprite btnGreen)
        {
            var root = Stretch(UI("BuyPopup", safe));
            var p = root.gameObject.AddComponent<ShopBuyPopup>();
            p.anim = Popup(root, out var window);
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
            window.anchoredPosition = new Vector2(0f, -10f);
            window.sizeDelta = new Vector2(1106f, 669f);
            p.frame = SlicedImage(window, theme.frameSmall, 1f, Hex("#F7E6C4"));
            p.frame.color = Color.white;
            p.frame.raycastTarget = true;

            var title = UI("Title", window);
            title.anchorMin = new Vector2(0f, 1f);
            title.anchorMax = new Vector2(1f, 1f);
            title.anchoredPosition = new Vector2(0f, -48f);
            title.sizeDelta = new Vector2(-260f, 58f); // 1 dòng: tên dài thì chữ nhỏ lại
            p.title = BigTitle(title, "Nhà tranh sân phơi", 48);
            FitText(p.title, 30, 48);

            p.closeButton = CloseButton(window, close, new Vector2(-68f, -49f), 62f);

            // Nhãn "Thường"
            var tag = UI("Rarity", window);
            tag.anchorMin = tag.anchorMax = new Vector2(0.5f, 1f);
            tag.anchoredPosition = new Vector2(0f, -105f);
            tag.sizeDelta = new Vector2(157f, 50f);
            SlicedImage(tag, tagPill, tagPill ? tagPill.rect.height / 50f : 1f, Hex("#FFF8EA"));
            p.rarityText = DarkText(Stretch(UI("Text", tag)), "Thường", 26, TextAnchor.MiddleCenter, ShopDark);

            // Thẻ bên trái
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
            SlicedImage(size, sizeBox, 1f, Hex("#FFF8EA"));
            p.sizeText = DarkText(Stretch(UI("Text", size)), "2x2", 24, TextAnchor.MiddleCenter, ShopDark);
            var lv = UI("BuildingLevel", card);
            lv.anchorMin = Vector2.zero;
            lv.anchorMax = new Vector2(1f, 0.18f);
            lv.offsetMin = lv.offsetMax = Vector2.zero;
            HudText(lv, "Cấp 0", 32, TextAnchor.MiddleCenter);

            // Các dòng chỉ số
            p.rows = new ShopBuyPopup.Row[4];
            for (int i = 0; i < 4; i++)
            {
                var row = PlaceTopLeft(UI("Row" + (i + 1), window), new Vector2(406f, -157f - i * 72f), new Vector2(647f, 60f));
                SlicedImage(row, statField, statField ? statField.rect.height / 60f : 1f, Hex("#FFF8EA"));
                var r = new ShopBuyPopup.Row { root = row.gameObject };
                var label = Stretch(UI("Label", row));
                label.offsetMin = new Vector2(22f, 0f);
                r.label = DarkText(label, "Việc xây dựng", 28, TextAnchor.MiddleLeft, ShopDark);
                var val = UI("Value", row);
                val.anchorMin = val.anchorMax = val.pivot = new Vector2(1f, 0.5f);
                val.anchoredPosition = new Vector2(-22f, 0f);
                val.sizeDelta = new Vector2(300f, 50f);
                IconValueRow(val, 38f, 28, false, TextAnchor.MiddleRight, out r.icon, out r.value);
                p.rows[i] = r;
            }

            // Khu mua
            var box = PlaceTopLeft(UI("BuyBox", window), new Vector2(406f, -474f), new Vector2(647f, 153f));
            SlicedImage(box, buyBox, 1f, Hex("#FFF8EA"));
            var pill = UI("MuaLabel", box);
            pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 1f);
            pill.anchoredPosition = new Vector2(0f, 2f);
            pill.sizeDelta = new Vector2(131f, 53f);
            p.buyPill = SlicedImage(pill, theme.pill, theme.pill ? theme.pill.rect.height / 53f : 1f, Hex("#7B1E22"));
            p.buyPill.color = Color.white;
            HudText(Stretch(UI("Text", pill)), "Mua", 28, TextAnchor.MiddleCenter);

            p.instantLabel = BuyLabel(box, "InstantLabel", 162f, "Ngay lập tức", theme.accent);
            p.normalLabel = BuyLabel(box, "TimeLabel", 485f, "1 phút", theme.accent);
            p.instantButton = PriceButton(box, "InstantButton", 162f, btnYellow, Hex("#F5C033"), icons.ingot, 62f, false, out p.instantPriceText);
            p.buyButton = PriceButton(box, "BuyButton", 485f, btnGreen, Hex("#6DAA3A"), icons.coin, 50f, true, out p.priceText);
            return p;
        }

        static Text BuyLabel(RectTransform box, string name, float x, string text, Color color)
        {
            var rt = UI(name, box);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -46f);
            rt.sizeDelta = new Vector2(290f, 40f);
            return DarkText(rt, text, 26, TextAnchor.MiddleCenter, color);
        }

        static Button PriceButton(RectTransform box, string name, float x, Sprite sprite, Color fallback, Sprite icon, float iconW,
                                  bool lightText, out Text value)
        {
            var rt = UI(name, box);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -98f);
            rt.sizeDelta = new Vector2(277f, 67f);
            var img = SlicedImage(rt, sprite, sprite ? sprite.rect.height / 67f : 1f, fallback);
            var b = MakeButton(img);
            rt.gameObject.AddComponent<ButtonBounce>();
            rt.gameObject.AddComponent<ButtonJuice>();
            var ic = UI("Icon", rt);
            ic.anchorMin = ic.anchorMax = new Vector2(0f, 0.5f);
            ic.anchoredPosition = new Vector2(16f + iconW * 0.5f, 0f);
            ic.sizeDelta = SizeForWidth(icon, iconW, 1f);
            AddImage(ic, icon, Color.white);
            var t = Stretch(UI("Value", rt));
            t.offsetMin = new Vector2(iconW + 16f, 0f);
            t.offsetMax = new Vector2(-12f, 3f);
            value = lightText ? HudText(t, "13.000", 34, TextAnchor.MiddleCenter)
                              : DarkText(t, "6", 34, TextAnchor.MiddleCenter, Hex("#6B3410"));
            return b;
        }

        // ---------------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------------

        static Sprite ShopSprite(string rel, Vector4 border = default)
        {
            string path = $"{ShopArtRoot}/{rel}.png";
            if (!File.Exists(path))
            {
                if (shopImportMode) ShopMissing.Add(rel);
                return null;
            }
            if (!shopImportMode) return AssetDatabase.LoadAssetAtPath<Sprite>(path); // lúc dựng scene: chỉ đọc

            if (AssetImporter.GetAtPath(path) == null) AssetDatabase.ImportAsset(path); // ảnh mới chép vào, Unity chưa kịp nhận
            ConfigureTexture(path, false, false);
            if (border != Vector4.zero)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti.spriteBorder != border) { ti.spriteBorder = border; ti.SaveAndReimport(); }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Lớp gốc của popup: CanvasGroup + nền tối toàn màn + khung (window) ở giữa.</summary>
        static PopupAnim Popup(RectTransform root, out RectTransform window)
        {
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            var overlay = Stretch(UI("Overlay", root));
            overlay.offsetMin = new Vector2(-1000f, -1000f); // phủ cả vùng tai thỏ ngoài safe area
            overlay.offsetMax = new Vector2(1000f, 1000f);
            var dim = AddImage(overlay, null, PopupAnim.DimColor); // nền đen trong suốt, dùng chung mọi popup
            dim.raycastTarget = true; // chặn bấm xuyên xuống map
            window = UI("Window", root);
            window.pivot = new Vector2(0.5f, 0.5f);
            var anim = root.gameObject.AddComponent<PopupAnim>();
            anim.group = group;
            anim.window = window;
            anim.overlay = dim;
            return anim;
        }

        static Image SlicedImage(RectTransform rt, Sprite sprite, float ppuMultiplier, Color fallback)
        {
            var img = AddImage(rt, sprite, fallback);
            if (sprite && sprite.border != Vector4.zero)
            {
                img.type = Image.Type.Sliced;
                img.fillCenter = true;
                img.pixelsPerUnitMultiplier = ppuMultiplier;
            }
            return img;
        }

        static Button CloseButton(RectTransform window, Sprite sprite, Vector2 pos, float width)
        {
            var rt = UI("Close", window);
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = SizeForWidth(sprite, width, 0.94f);
            return HudButton(rt, sprite, Hex("#C4553B"));
        }

        static Text BigTitle(RectTransform rt, string text, int size)
        {
            var t = HudText(rt, text, size, TextAnchor.MiddleCenter);
            var o = rt.GetComponent<Outline>();
            o.effectDistance = new Vector2(3.5f, -3.5f);
            return t;
        }

        static Text DarkText(RectTransform rt, string text, int size, TextAnchor align, Color color)
        {
            var t = Label(rt, text, size, color);
            t.font = LabelFont();
            if (HasCustomFont()) t.fontStyle = FontStyle.Normal; // tránh tô đậm giả làm nhoè
            t.alignment = align;
            return t;
        }

        static void FitText(Text t, int min, int max)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = max;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        /// <summary>Icon + số xếp ngang, tự co theo độ dài số.</summary>
        static void IconValueRow(RectTransform rt, float iconSize, int fontSize, bool light, TextAnchor align, out Image icon, out Text text)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = align;
            h.spacing = 6f;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            var ic = UI("Icon", rt);
            icon = AddImage(ic, null, Color.white);
            icon.color = Color.white;
            icon.preserveAspect = true;
            var le = ic.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = iconSize;

            var tx = UI("Value", rt);
            text = light ? HudText(tx, "50", fontSize, TextAnchor.MiddleLeft)
                         : DarkText(tx, "50", fontSize, TextAnchor.MiddleLeft, ShopDark);
        }

        static RectTransform PlaceTopLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static Vector2 FitBox(Sprite s, float w, float h)
        {
            if (!s) return new Vector2(w, h);
            float k = Mathf.Min(w / s.rect.width, h / s.rect.height);
            return new Vector2(s.rect.width * k, s.rect.height * k);
        }

        // ---------------------------------------------------------------------
        // Dữ liệu
        // ---------------------------------------------------------------------

        static readonly string[][] DanCuItems =
        {
            new[] { "nha_tranh_san_phoi", "Nhà tranh sân phơi" }, new[] { "nha_tranh_dun_rom", "Nhà tranh đụn rơm" },
            new[] { "nha_tranh_chuong_ga", "Nhà tranh chuồng gà" }, new[] { "nha_tranh_3_gian", "Nhà tranh 3 gian" },
            new[] { "nha_tranh_co_chai", "Nhà tranh có chái" }, new[] { "nha_tranh_gian_bau", "Nhà tranh giàn bầu" },
            new[] { "nha_tranh_gian_bep", "Nhà tranh gian bếp" }, new[] { "nha_tranh_ao_vit", "Nhà tranh ao vịt" },
            new[] { "nha_ngoi_vuon_rau", "Nhà ngói vườn rau" }, new[] { "nha_ngoi_tuong_hoa", "Nhà ngói tường hoa" },
            new[] { "nha_ngoi_co_dan_ga", "Nhà ngói có đàn gà" }, new[] { "nha_ngoi_phoi_thoc", "Nhà ngói phơi thóc" },
            new[] { "nha_ngoi_hang_cau", "Nhà ngói hàng cau" }, new[] { "nha_ngoi_co_vai_tuong", "Nhà ngói có vại tương" },
            new[] { "nha_ngoi_chu_l", "Nhà ngói chữ L" }, new[] { "nha_ngoi_tuong_bao", "Nhà ngói tường bao" },
            new[] { "nha_ngoi_chuong_trau", "Nhà ngói chuồng trâu" }, new[] { "nha_ngoi_cong_gach", "Nhà ngói cổng gạch" },
            new[] { "nha_vuon_cay_trai", "Nhà vườn cây trái" }, new[] { "nha_vuon_cay_canh", "Nhà vườn cây cảnh" },
            new[] { "nha_co_be_can", "Nhà cổ bể cạn" }, new[] { "phu_ao_sen", "Phủ ao sen" },
            new[] { "dinh_co_nha_quan", "Dinh cơ nhà quan" },
        };

        static readonly string[][] ThuongMaiItems =
        {
            new[] { "sap_rau_tuoi", "Sạp rau tươi" }, new[] { "sap_rau_cu", "Sạp rau củ" }, new[] { "sap_to_he", "Sạp tò he" },
            new[] { "sap_nong_nia", "Sạp nong nia" }, new[] { "sap_hoa_qua", "Sạp hoa quả" }, new[] { "quay_thit_cho", "Quầy thịt chó" },
            new[] { "sap_trau_cau", "Sạp trầu cau" }, new[] { "sap_quat", "Sạp quạt" }, new[] { "chum", "Chum" },
            new[] { "sap_chieu", "Sạp chiếu" }, new[] { "dieu_cay", "Điếu cày" }, new[] { "hang_ruou", "Hàng rượu" },
            new[] { "hang_gia_cam", "Hàng gia cầm" }, new[] { "ruong", "Ruộng" }, new[] { "hang_vai", "Hàng vải" },
            new[] { "hang_xen", "Hàng xén" }, new[] { "hang_nuoc_che", "Hàng nước chè" },
        };

        static readonly string[][] CongDongItems =
        {
            new[] { "gieng_lang", "Giếng làng" }, new[] { "ao_lang", "Ao làng" }, new[] { "thuy_dinh", "Thủy đình" },
            new[] { "mieu", "Miếu" }, new[] { "dinh_lang", "Đình làng" }, new[] { "cong_lang", "Cổng làng" },
            new[] { "chua_lang", "Chùa làng" },
        };

        static readonly string[][] TrangTriItems =
        {
            new[] { "cay_khe", "Cây khế" }, new[] { "cay_khe_con", "Cây khế con" }, new[] { "cay_buoi", "Cây bưởi" },
            new[] { "cay_da_co_thu", "Cây đa cổ thụ" }, new[] { "cay_buoi_con", "Cây bưởi con" }, new[] { "cay_tre", "Cây tre" },
            new[] { "cay_chuoi", "Cây chuối" }, new[] { "cay_chuoi_con", "Cây chuối con" }, new[] { "cay_mit", "Cây mít" },
            new[] { "cay_mit_con", "Cây mít con" }, new[] { "cay_sung", "Cây sung" }, new[] { "cay_sung_con", "Cây sung con" },
            new[] { "cay_cau", "Cây cau" }, new[] { "cay_cau_con", "Cây cau con" },
        };

        // =====================================================================
        // BẢNG GIÁ — chép từ "Danh sách công trình - Shop xây dựng" (ArtSource/Xemtruoc, 28/11/2026).
        // Sửa bảng này xong nhớ TĂNG ShopDataVersion thì lần dựng scene sau mới nạp đè vào ShopCatalog.
        // Giá vàng > 0 (không có giá xu) = công trình mua bằng nén vàng, có huy hiệu ngũ giác.
        // =====================================================================
        const int ShopDataVersion = 3; // 3 = thêm thời gian xây + XP thương mại từ "Kinh tế trong Game.xlsx"
        const int EarlyBuildSeconds = 10; // thời gian xây nhà dân cư Level 1 + cây trang trí (02/12)

        // XP (sao) của Thương mại theo thứ tự shop (SHOP_01..17) — tab Thương mại, cột K
        static readonly int[] ThuongMaiXp = { 50, 95, 120, 130, 145, 160, 640, 185, 215, 780, 255, 295, 340, 920, 395, 465, 860 };

        // { giá xu, giá nén vàng, kích thước GHI trong popup (3 = 3x3, 5 = 5x5; số ô thật 2x2 / 3x3 lấy ở LangCoBuildingBuilder.BuildingSize), dân số, XP, level mở khoá }
        static readonly long[][] DanCuTable =
        {
            new long[] { 13000, 0, 3, 12, 50, 1 }, new long[] { 29000, 0, 3, 19, 80, 1 }, new long[] { 35000, 0, 3, 21, 90, 1 },
            new long[] { 45000, 0, 3, 24, 105, 2 }, new long[] { 0, 10, 3, 41, 620, 2 }, new long[] { 59000, 0, 3, 28, 125, 2 },
            new long[] { 0, 15, 3, 41, 675, 2 }, new long[] { 0, 20, 3, 55, 725, 3 }, new long[] { 77000, 0, 3, 32, 145, 3 },
            new long[] { 99000, 0, 3, 37, 170, 3 }, new long[] { 0, 30, 3, 64, 780, 4 }, new long[] { 129000, 0, 3, 42, 200, 4 },
            new long[] { 0, 40, 3, 73, 830, 5 }, new long[] { 167000, 0, 3, 49, 230, 5 }, new long[] { 217000, 0, 3, 56, 270, 6 },
            new long[] { 282000, 0, 5, 65, 315, 6 }, new long[] { 366000, 0, 5, 75, 370, 6 }, new long[] { 0, 60, 5, 110, 885, 7 },
            new long[] { 475000, 0, 5, 87, 435, 8 }, new long[] { 0, 80, 5, 170, 935, 9 }, new long[] { 616000, 0, 5, 100, 505, 9 },
            new long[] { 800000, 0, 5, 116, 590, 9 }, new long[] { 0, 120, 5, 170, 990, 10 },
        };

        // { giá xu, giá nén vàng, lợi nhuận mỗi lượt thu (cấp 1), thời gian đến khi có lợi nhuận (phút), level mở khoá, nhân viên (cấp 1) }
        static readonly long[][] ThuongMaiTable =
        {
            new long[] { 13000, 0, 50, 1, 1, 10 }, new long[] { 38000, 0, 130, 1, 1, 17 }, new long[] { 55000, 0, 950, 5, 1, 21 },
            new long[] { 65000, 0, 1100, 5, 1, 23 }, new long[] { 75000, 0, 2600, 10, 1, 25 }, new long[] { 90000, 0, 4000, 15, 2, 28 },
            new long[] { 0, 10, 96400, 240, 2, 28 }, new long[] { 115000, 0, 35900, 120, 3, 32 }, new long[] { 150000, 0, 41700, 120, 4, 37 },
            new long[] { 0, 19, 125000, 240, 4, 37 }, new long[] { 195000, 0, 73100, 180, 5, 43 }, new long[] { 250000, 0, 85200, 180, 6, 49 },
            new long[] { 320000, 0, 133300, 240, 7, 56 }, new long[] { 0, 39, 473100, 480, 8, 64 }, new long[] { 410000, 0, 157700, 240, 8, 64 },
            new long[] { 530000, 0, 189300, 240, 9, 74 }, new long[] { 0, 29, 170500, 240, 6, 49 },
        };

        // { giá xu, giá nén vàng, level mở khoá, hài lòng, XP }
        static readonly long[][] CongDongTable =
        {
            new long[] { 732000, 0, 6, 380, 380 }, new long[] { 334000, 0, 5, 240, 260 }, new long[] { 0, 50, 7, 560, 800 },
            new long[] { 950000, 0, 8, 430, 460 }, new long[] { 1600000, 0, 9, 580, 595 }, new long[] { 258000, 0, 4, 210, 220 },
            new long[] { 0, 150, 10, 870, 980 },
        };

        // { giá xu, level mở khoá, hài lòng } — Trang trí: bảng giá DECO_01..14 (28/11), tất cả mua được từ level 1
        static readonly long[][] TrangTriTable =
        {
            new long[] { 500, 1, 4 }, new long[] { 500, 1, 2 }, new long[] { 500, 1, 4 }, new long[] { 1000, 1, 8 },
            new long[] { 500, 1, 2 }, new long[] { 1000, 1, 8 }, new long[] { 500, 1, 4 }, new long[] { 500, 1, 2 },
            new long[] { 500, 1, 5 }, new long[] { 500, 1, 3 }, new long[] { 500, 1, 5 }, new long[] { 500, 1, 3 },
            new long[] { 500, 1, 5 }, new long[] { 500, 1, 3 },
        };

        /// <summary>
        /// Tạo ShopCatalog nếu chưa có. Đã có thì chỉ thêm công trình còn thiếu và gắn lại ảnh —
        /// giá, level, chỉ số bạn đã sửa được giữ nguyên.
        /// Số liệu mặc định là SỐ TẠM lấy theo ảnh xem trước, chờ bảng cân bằng.
        /// </summary>
        static ShopCatalog EnsureShopCatalog()
        {
            // 1) Import hết ảnh TRƯỚC. Mỗi lần import, Unity làm mới AssetDatabase và có thể huỷ
            //    object ShopCatalog đang giữ trong tay (lỗi MissingReferenceException lần trước).
            var lists = new[] { DanCuItems, ThuongMaiItems, CongDongItems, TrangTriItems };
            var icons = new Dictionary<string, Sprite>();
            var mapSprites = new Dictionary<string, Sprite>();
            var growth = new Dictionary<string, List<Sprite>>();
            for (int c = 0; c < 4; c++)
                foreach (var entry in lists[c])
                {
                    icons[c + "/" + entry[0]] = ShopSprite($"{ThemeDirs[c]}/Items/{entry[0]}");
                    mapSprites[c + "/" + entry[0]] = BuildingSprite(ThemeDirs[c], entry[0]); // ảnh trên map
                    growth[c + "/" + entry[0]] = GrowthSprites(ThemeDirs[c], entry[0]);    // <id>_2, _3... (Ruộng)
                }

            // 2) Rồi mới mở/tạo catalog và ghi, không import gì thêm ở giữa.
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(ShopCatalogPath);
            bool isNew = !catalog;
            if (isNew) catalog = ScriptableObject.CreateInstance<ShopCatalog>();
            // Bảng giá trong code mới hơn dữ liệu đang có -> nạp đè số liệu 1 lần (tên + ảnh giữ nguyên)
            bool applyTable = catalog.dataVersion < ShopDataVersion;

            for (int c = 0; c < 4; c++)
            {
                for (int i = 0; i < lists[c].Length; i++)
                {
                    string id = lists[c][i][0];
                    var icon = icons[c + "/" + id];
                    var existing = catalog.items.Find(x => x != null && x.id == id && (int)x.category == c);
                    var mapSprite = mapSprites[c + "/" + id];
                    if (existing != null)
                    {
                        existing.icon = icon;
                        if (applyTable) ApplyPriceTable(existing, i);
                        ApplyMapData(existing, i, mapSprite, growth[c + "/" + id]);
                        continue;
                    }
                    var it = DefaultItem((ShopCategory)c, i, id, lists[c][i][1]);
                    it.icon = icon;
                    ApplyMapData(it, i, mapSprite, growth[c + "/" + id]);
                    catalog.items.Add(it);
                }
            }

            ApplyUpgradeTables(catalog); // 10 cấp nâng cấp từ "Kinh tế trong Game.xlsx" (đọc lại mỗi lần dựng)
            ApplyHouseQuotaGold(catalog); // giá nén vàng của nhà dân cư thường khi hết lượt (tab Dân cư, cột K)
            ApplyCommerceProfitXp(catalog); // XP mỗi lần thu lợi nhuận (tab Thương mại, cột N)
            catalog.dataVersion = ShopDataVersion;
            if (isNew) AssetDatabase.CreateAsset(catalog, ShopCatalogPath);
            else EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<ShopCatalog>(ShopCatalogPath);
        }

        static ShopItem DefaultItem(ShopCategory cat, int i, string id, string name)
        {
            var it = new ShopItem { id = id, displayName = name, category = cat };
            ApplyPriceTable(it, i);
            return it;
        }

        /// <summary>Ghi số liệu từ bảng giá vào 1 công trình (giữ nguyên id, tên, ảnh).</summary>
        static void ApplyPriceTable(ShopItem it, int i)
        {
            // Bảng chưa có thì để trống (không mua ngay, không thời gian xây)
            it.instantPrice = 0;
            it.buildSeconds = 0;
            it.xp = it.population = it.jobs = it.happiness = 0;
            it.profit = 0;
            it.profitSeconds = 0;
            long[] r;
            switch (it.category)
            {
                case ShopCategory.DanCu:
                    if (i >= DanCuTable.Length) return;
                    r = DanCuTable[i];
                    it.price = r[0]; it.goldPrice = (int)r[1]; it.size = r[2] + "x" + r[2];
                    it.population = (int)r[3]; it.xp = (int)r[4]; it.requiredLevel = (int)r[5];
                    break;
                case ShopCategory.ThuongMai:
                    if (i >= ThuongMaiTable.Length) return;
                    r = ThuongMaiTable[i];
                    it.price = r[0]; it.goldPrice = (int)r[1]; it.profit = r[2]; it.profitSeconds = (int)(r[3] * 60);
                    it.requiredLevel = (int)r[4]; it.jobs = (int)r[5];
                    break;
                case ShopCategory.CongDong:
                    if (i >= CongDongTable.Length) return;
                    r = CongDongTable[i];
                    it.price = r[0]; it.goldPrice = (int)r[1]; it.requiredLevel = (int)r[2];
                    it.happiness = (int)r[3]; it.xp = (int)r[4];
                    break;
                default:
                    if (i >= TrangTriTable.Length) return;
                    r = TrangTriTable[i];
                    it.price = r[0]; it.goldPrice = 0; it.requiredLevel = (int)r[1]; it.happiness = (int)r[2];
                    break;
            }
            it.special = it.goldPrice > 0; // huy hiệu ngũ giác = công trình mua bằng nén vàng

            // "Kinh tế trong Game.xlsx" (29/11): thời gian xây (tab Kích thước) + XP thương mại (tab Thương mại)
            it.buildSeconds = BuildMinutes(it.id) * 60;
            // Giai đoạn đầu (chốt 02/12): nhà dân cư mở ở Level 1 + mọi cây trang trí xây 10 giây (chỉ lần xây đầu,
            // thời gian nâng cấp giữ nguyên). Excel vẫn ghi 1 phút — game ưu tiên số này.
            if ((it.category == ShopCategory.DanCu && it.requiredLevel == 1) || it.category == ShopCategory.TrangTri)
                it.buildSeconds = EarlyBuildSeconds;
            if (it.category == ShopCategory.ThuongMai && i < ThuongMaiXp.Length) it.xp = ThuongMaiXp[i];
        }
    }
}
