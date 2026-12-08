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
    /// Thành tích + Nhiệm vụ hàng ngày + Lưu tiến trình.
    /// Ảnh cắt từ Assets/UI/Shop/Shopchounity/POPUP NHIỆM VỤ HÀNG NGÀY UNITY.png + POPUP THÀNH TÍCH UNITY.png -> Sprites/NhiemVu.
    /// Bố cục popup hằng ngày đo từ "Popup nhiệm vụ hàng ngày (xem trước).png" (4096x2328 -> khung cao 1080);
    /// popup Thành tích dựng từ các mảnh: khung vàng (92), tiêu đề (93), danh sách cuộn (Danh sách nhiệm vụ), dòng (117).
    /// Dữ liệu: Assets/Data/QuestCatalog.asset, nạp lại từ Excel (tab Thành tích, tab Nhiệm vụ hàng ngày) mỗi lần dựng.
    /// </summary>
    public static partial class LangCoSceneBuilder
    {
        const string QuestCatalogPath = "Assets/Data/QuestCatalog.asset";
        static readonly Color QuestBlue = new Color32(0x2D, 0x5B, 0xB5, 0xFF);
        static readonly Color QuestBrown = new Color32(0x5C, 0x2E, 0x14, 0xFF);
        static readonly Vector4 QuestFrameBorder = new Vector4(90, 90, 90, 230);
        static readonly Vector4 QuestPanelBorder = new Vector4(60, 60, 60, 60);
        static readonly Vector4 QuestRowBorder = new Vector4(50, 50, 50, 50);
        static readonly Vector4 QuestBarBorder = new Vector4(60, 0, 60, 0);

        class QuestSprites
        {
            public Sprite dailyHud, timerBg, hourglass, allCard, calendarBig, starOff, starOn, cardDoing, cardDone,
                          shovel, lockIcon, rareBox, btnXem, frame, panel, rowDoing, rowDone, iconBlue, iconGreen,
                          rewardBeige, rewardGreen, rail, fill, medal, badge, close, scrollTrack, scrollThumb, coin, silver, gold;
            public QuestIcons icons = new QuestIcons();
        }

        static QuestSprites LoadQuestSprites()
        {
            Sprite S(string n, Vector4 border = default) => ShopSprite("NhiemVu/" + n, border);
            var q = new QuestSprites
            {
                dailyHud = S("daily_hud"), timerBg = S("timer_bg", new Vector4(140, 0, 140, 0)), hourglass = S("hourglass"),
                allCard = S("allcard_bg"), calendarBig = S("calendar_big"), starOff = S("star_off"), starOn = S("star_on"),
                cardDoing = S("card_doing"), cardDone = S("card_done"), shovel = S("shovel"), lockIcon = S("lock"),
                rareBox = S("rare_box"), btnXem = S("btn_xem", new Vector4(80, 0, 80, 0)),
                frame = S("frame_gold", QuestFrameBorder), panel = S("panel", QuestPanelBorder),
                rowDoing = S("row_doing", QuestRowBorder), rowDone = S("row_done", QuestRowBorder),
                iconBlue = S("iconbox_blue"), iconGreen = S("iconbox_green"), rewardBeige = S("reward_beige"), rewardGreen = S("reward_green"),
                rail = S("progress_rail", QuestBarBorder), fill = S("progress_fill", new Vector4(50, 0, 50, 0)),
                medal = S("medal"), badge = S("badge_alert"), close = S("close"),
                scrollTrack = S("scroll_track", new Vector4(0, 30, 0, 30)), scrollThumb = S("scroll_thumb", new Vector4(0, 40, 0, 40)),
                coin = S("rw_coin"), silver = S("rw_silver"), gold = S("rw_gold"),
            };
            var ic = q.icons;
            ic.login = S("q_login"); ic.people = S("q_people"); ic.jobs = S("q_jobs"); ic.grass = S("q_grass");
            ic.danCu = S("q_dancu"); ic.thuongMai = S("q_thuongmai"); ic.congDong = S("q_congdong"); ic.hourglass = S("q_hourglass");
            ic.land = S("q_land"); ic.upgrade = S("q_upgrade"); ic.rare = S("q_rare");
            ic.coin = q.coin; ic.silver = q.silver; ic.gold = q.gold; ic.medal = q.medal; ic.shovel = q.shovel;
            ic.tree = ShopSprite("TrangTri/Items/cay_khe");
            ic.water = ShopSprite("Duong/tile_suoi"); ic.brick = ShopSprite("Duong/tile_gach"); ic.dirt = ShopSprite("Duong/btn_dat");
            return q;
        }

        // ---------------------------------------------------------------------
        // Dữ liệu từ Excel
        // ---------------------------------------------------------------------

        static void EnsureQuestCatalog()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            var cat = AssetDatabase.LoadAssetAtPath<QuestCatalog>(QuestCatalogPath);
            bool isNew = cat == null;
            if (isNew) cat = ScriptableObject.CreateInstance<QuestCatalog>();

            string path = EconomyXlsx.Find();
            if (path != null)
            {
                try
                {
                    var raw = EconomyXlsx.ReadRaw(path);
                    List<Dictionary<int, string>> ach = null, daily = null;
                    foreach (var kv in raw)
                    {
                        if (EconomyXlsx.Key(kv.Key) == EconomyXlsx.Key("Thành tích")) ach = kv.Value;
                        if (EconomyXlsx.Key(kv.Key) == EconomyXlsx.Key("Nhiệm vụ hàng ngày")) daily = kv.Value;
                    }
                    if (ach != null) ParseAchievements(ach, cat); else Debug.LogWarning("[Nhiệm vụ] Excel thiếu tab \"Thành tích\"");
                    if (daily != null) ParseDaily(daily, cat); else Debug.LogWarning("[Nhiệm vụ] Excel thiếu tab \"Nhiệm vụ hàng ngày\"");
                    Debug.Log($"[Nhiệm vụ] Nạp {cat.achievements.Count} thành tích, {cat.daily.Count} nhiệm vụ hằng ngày, {cat.dailyLevels.Count} mức thưởng từ {Path.GetFileName(path)}");
                }
                catch (System.Exception e) { Debug.LogError($"[Nhiệm vụ] Không đọc được {path}: {e.Message}"); }
            }
            if (isNew) AssetDatabase.CreateAsset(cat, QuestCatalogPath);
            else EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
        }

        static string Cell(Dictionary<int, string> r, int c) => r != null && c >= 0 && r.TryGetValue(c, out var v) ? v : "";
        static double Num(string s) => double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0;

        static Dictionary<string, int> HeaderIndex(Dictionary<int, string> header)
        {
            var h = new Dictionary<string, int>();
            foreach (var kv in header) h[EconomyXlsx.Key(kv.Value)] = kv.Key;
            return h;
        }

        static int Col(Dictionary<string, int> h, string name) => h.TryGetValue(EconomyXlsx.Key(name), out int c) ? c : -1;

        static void ParseAchievements(List<Dictionary<int, string>> rows, QuestCatalog cat)
        {
            cat.achievements.Clear();
            var h = HeaderIndex(rows[0]);
            foreach (var r in rows)
            {
                string id = Cell(r, Col(h, "ID"));
                if (!id.StartsWith("Q_")) continue;
                cat.achievements.Add(new Achievement
                {
                    id = id,
                    level = Mathf.Max(1, (int)Num(Cell(r, Col(h, "Level mở")))),
                    group = Cell(r, Col(h, "Nhóm")),
                    text = Cell(r, Col(h, "Nhiệm vụ (hiển thị)")),
                    action = Cell(r, Col(h, "Hành động")),
                    target = Cell(r, Col(h, "Đối tượng")),
                    count = Mathf.Max(1, (int)Num(Cell(r, Col(h, "Số lượng")))),
                    condition = Cell(r, Col(h, "Điều kiện vị trí")),
                    coin = (long)Num(Cell(r, Col(h, "Thưởng tiền đồng"))),
                    gold = (int)Num(Cell(r, Col(h, "Thưởng nén vàng"))),
                });
            }
        }

        static void ParseDaily(List<Dictionary<int, string>> rows, QuestCatalog cat)
        {
            cat.daily.Clear();
            cat.dailyLevels.Clear();
            Dictionary<string, int> h = null, lh = null;
            foreach (var r in rows)
            {
                string c0 = Cell(r, 0);
                if (c0 == "ID" && Cell(r, 1) == "Ô") { h = HeaderIndex(r); lh = null; continue; }
                if (c0 == "Level" && Cell(r, 1).StartsWith("Số nhiệm vụ")) { lh = HeaderIndex(r); h = null; continue; }
                if (h != null && c0.StartsWith("DQ_"))
                {
                    var q = new DailyQuest
                    {
                        id = c0,
                        slot = Cell(r, Col(h, "Ô")).StartsWith("B") ? 1 : Cell(r, Col(h, "Ô")).StartsWith("C") ? 2 : 0,
                        text = Cell(r, Col(h, "Nhiệm vụ (hiển thị)")),
                        action = Cell(r, Col(h, "Hành động")),
                        target = Cell(r, Col(h, "Đối tượng")),
                        levelOpen = Mathf.Max(1, (int)Num(Cell(r, Col(h, "Level mở")))),
                        shovels = (int)Num(Cell(r, Col(h, "Xẻng thưởng"))),
                        amounts = new int[10],
                    };
                    for (int lv = 1; lv <= 10; lv++) q.amounts[lv - 1] = (int)Num(Cell(r, Col(h, "Lv" + lv)));
                    cat.daily.Add(q);
                }
                else if (lh != null && Num(c0) >= 1)
                {
                    cat.dailyLevels.Add(new DailyLevel
                    {
                        shovelsNeeded = Mathf.Max(1, (int)Num(Cell(r, Col(lh, "Xẻng cần để mở 1 công trình hiếm")))),
                        coinReward = (long)Num(Cell(r, Col(lh, "Thưởng hoàn thành cả 3 – tiền đồng"))),
                        goldReward = (int)Num(Cell(r, Col(lh, "Thưởng hoàn thành cả 3 – nén vàng"))),
                    });
                }
                else if (c0.Length > 0 && !c0.StartsWith("DQ_") && Num(c0) < 1) { if (h != null && c0 != "ID") h = null; if (lh != null) lh = null; }
            }
        }

        // ---------------------------------------------------------------------
        // Dựng scene
        // ---------------------------------------------------------------------

        static void BuildQuests(RectTransform safe, GameHud hud, ShopSprites shopSprites)
        {
            var s = LoadQuestSprites();
            var buildings = Object.FindFirstObjectByType<BuildingLayer>();
            var roads = Object.FindFirstObjectByType<RoadLayer>();
            var zones = Object.FindFirstObjectByType<ZoneMap>();
            var shopCatalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(ShopCatalogPath);

            var qgo = new GameObject("Quests");
            var qm = qgo.AddComponent<QuestManager>();
            qm.catalog = AssetDatabase.LoadAssetAtPath<QuestCatalog>(QuestCatalogPath);
            qm.shop = shopCatalog; qm.hud = hud; qm.buildings = buildings; qm.roads = roads; qm.zones = zones;

            var daily = BuildDailyPopup(safe, s, qm, buildings);
            var ach = BuildAchievementPopup(safe, s, qm);

            // Thành tích chỉ mở bằng nút cúp góc phải dưới (đã bỏ nút huy chương cột trái theo yêu cầu 30/11);
            // chấm "!" báo có thưởng chờ nhận gắn lên nút cúp. Cột trái chỉ còn nút lịch (Nhiệm vụ hàng ngày).
            var qh = qgo.AddComponent<QuestHud>();
            qh.quests = qm; qh.achievements = ach; qh.daily = daily; qh.trophyButton = hud.achievementButton;
            if (hud.achievementButton != null)
            {
                var badge = UI("Badge", (RectTransform)hud.achievementButton.transform);
                badge.anchorMin = badge.anchorMax = new Vector2(1f, 1f);
                badge.anchoredPosition = new Vector2(-14f, -14f);
                badge.sizeDelta = SizeForWidth(s.badge, 40f, 1f);
                AddImage(badge, s.badge, Hex("#E03A2A"));
                qh.medalBadge = badge.gameObject;
            }
            var cal = HudImage(safe, "DailyButton", s.dailyHud, TopLeft, new Vector2(110, -331), 86);
            qh.calendarButton = HudButton(cal);
            var ct = UI("Time", cal);
            ct.anchorMin = new Vector2(0f, 0.62f); ct.anchorMax = new Vector2(1f, 0.86f);
            ct.offsetMin = ct.offsetMax = Vector2.zero;
            qh.calendarText = HudText(ct, "14 giờ", 18, TextAnchor.MiddleCenter);
            var cb = UI("Badge", cal);
            cb.anchorMin = cb.anchorMax = new Vector2(1f, 0f);
            cb.anchoredPosition = new Vector2(-2f, 18f);
            cb.sizeDelta = SizeForWidth(s.badge, 36f, 1f);
            AddImage(cb, s.badge, Hex("#E03A2A"));
            qh.calendarBadge = cb.gameObject;
            Slide(cal, new Vector2(-320, 0), 0.5f);
            var shopRoot = safe.Find("Shop");                                  // nút lịch vẽ dưới shop
            if (shopRoot != null) cal.SetSiblingIndex(shopRoot.GetSiblingIndex());

            // Chạm đồng hồ trên công trình đang xây = tăng tốc
            if (buildings != null && buildings.timerTemplate != null)
            {
                var img = buildings.timerTemplate.GetComponent<Image>();
                img.raycastTarget = true;
                buildings.timerTemplate.gameObject.AddComponent<Button>().targetGraphic = img;
            }

            // Lưu tiến trình
            var save = new GameObject("SaveSystem").AddComponent<SaveSystem>();
            save.hud = hud; save.roads = roads; save.zones = zones; save.buildings = buildings; save.quests = qm; save.catalog = shopCatalog;

            daily.transform.SetAsLastSibling();
            ach.transform.SetAsLastSibling();
        }

        static RectTransform At(RectTransform parent, string name, float x, float y, float w, float h, Vector2? pivot = null)
        {
            // toạ độ tính từ góc trên-trái của parent (y âm đi xuống), (x,y) = tâm
            var rt = UI(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static ProgressBar Bar(RectTransform parent, QuestSprites s, float x, float y, float w, float h, int fontSize)
        {
            var rail = At(parent, "Bar", x, y, w, h);
            var ri = AddImage(rail, s.rail, Hex("#22304A"));
            if (s.rail) { ri.type = Image.Type.Sliced; ri.pixelsPerUnitMultiplier = s.rail.rect.height / h; }
            var area = Stretch(UI("FillArea", rail));
            float pad = h * 0.12f;
            area.offsetMin = new Vector2(pad, pad); area.offsetMax = new Vector2(-pad, -pad);
            var fill = UI("Fill", area);
            var fi = AddImage(fill, s.fill, Hex("#5BBE3A"));
            if (s.fill) { fi.type = Image.Type.Sliced; fi.pixelsPerUnitMultiplier = s.fill.rect.height / (h - 2 * pad); }
            var pb = rail.gameObject.AddComponent<ProgressBar>();
            pb.fill = fill;
            pb.minFillWidth = h;
            pb.label = HudText(Stretch(UI("Label", rail)), "0/0", fontSize, TextAnchor.MiddleCenter);
            return pb;
        }

        static RectTransform QuestWindow(RectTransform safe, string name, QuestSprites s, string title, Vector2 size, out PopupAnim anim, out Button close)
        {
            var root = Stretch(UI(name, safe));
            anim = Popup(root, out var window);
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
            window.anchoredPosition = new Vector2(0f, -30f);
            window.sizeDelta = size;
            var frame = AddImage(Stretch(UI("Frame", window)), s.frame, Hex("#FFF1CC"));
            if (s.frame) { frame.type = Image.Type.Sliced; frame.pixelsPerUnitMultiplier = 2.2f; }
            frame.raycastTarget = true;
            var t = At(window, "Title", size.x * 0.5f, -36f, size.x - 260f, 62f);
            var tt = DarkText(t, title, 44, TextAnchor.MiddleCenter, QuestBrown);
            tt.font = HudFont();
            var c = At(window, "Close", size.x - 51f, -36f, 52f, 52f);
            close = HudButton(c, s.close, Hex("#C4553B"));
            root.gameObject.SetActive(false);
            return window;
        }

        static DailyQuestPopup BuildDailyPopup(RectTransform safe, QuestSprites s, QuestManager qm, BuildingLayer buildings)
        {
            // Khung cao 981 (cũ 905): dòng đồng hồ riêng dưới dải tiêu đề, nội dung dời xuống D = 76 (mục 2, 06/12).
            // Bố cục dải tiêu đề + đồng hồ do DailyQuestPopup.SetupHeader() đặt lúc chạy (cùng code cho scene cũ lẫn mới).
            const float D = DailyQuestPopup.HeaderShift;
            var size = new Vector2(1150f, DailyQuestPopup.WindowH);
            var window = QuestWindow(safe, "DailyQuestPopup", s, "Nhiệm vụ hàng ngày", size, out var anim, out var close);
            var root = (RectTransform)window.parent;
            var p = root.gameObject.AddComponent<DailyQuestPopup>();
            p.anim = anim; p.closeButton = close; p.quests = qm; p.buildings = buildings; p.icons = s.icons;
            p.cardDoing = s.cardDoing; p.cardDone = s.cardDone; p.starOff = s.starOff; p.starOn = s.starOn;

            // Đồng hồ làm mới: vị trí / layout đặt lúc chạy bởi DailyQuestPopup.SetupHeader() (dòng riêng dưới dải tiêu đề)
            var timer = At(window, "Timer", size.x * 0.5f - 8f, -8f, 258f, 59f);
            var tbg = AddImage(timer, s.timerBg, Hex("#3E1E0E"));
            if (s.timerBg) { tbg.type = Image.Type.Sliced; tbg.pixelsPerUnitMultiplier = s.timerBg.rect.height / 59f; }
            var hg = At(timer, "Icon", 36f, -29.5f, 26f, 34f);
            AddImage(hg, s.hourglass, Color.white).preserveAspect = true;
            var tx = Stretch(UI("Text", timer)); tx.offsetMin = new Vector2(52f, 0f); tx.offsetMax = new Vector2(-12f, 2f);
            p.timerText = HudText(tx, "7 giờ 52 phút", 28, TextAnchor.MiddleCenter);

            // Thẻ hoàn thành cả 3
            var all = At(window, "AllDone", 43f + 533f, -99f - 90.5f - D, 1066f, 181f);
            AddImage(all, s.allCard, Hex("#FFF6E2"));
            var calIc = At(all, "Calendar", 98f, -86f, 100f, 119f);
            AddImage(calIc, s.calendarBig, Color.white).preserveAspect = true;
            var allT = At(all, "Title", 508f, -38f, 720f, 46f);
            DarkText(allT, "Hoàn thành tất cả nhiệm vụ hàng ngày", 32, TextAnchor.MiddleCenter, QuestBlue).font = HudFont();
            float[] sx = { 410f, 509f, 609f };
            for (int i = 0; i < 3; i++)
            {
                var st = At(all, "Star" + i, sx[i], -114f, 71f, 71f);
                p.allStars[i] = AddImage(st, s.starOff, Hex("#E8D9B0"));
                p.allStars[i].preserveAspect = true;
            }
            // Thưởng cả 3 (Excel): xu + nén vàng theo level (thay icon chìa khoá của bản mock)
            var rc = At(all, "RewardCoin", 953f, -62f, 200f, 50f);
            var rci = At(rc, "Icon", 40f, -25f, 46f, 46f); AddImage(rci, s.coin, Color.white).preserveAspect = true;
            var rct = Stretch(UI("Text", rc)); rct.offsetMin = new Vector2(68f, 0f);
            p.allCoinText = DarkText(rct, "10.000", 32, TextAnchor.MiddleLeft, ShopDark); p.allCoinText.font = HudFont();
            var rg = At(all, "RewardGold", 953f, -122f, 200f, 50f);
            var rgi = At(rg, "Icon", 40f, -25f, 52f, 38f); AddImage(rgi, s.gold, Color.white).preserveAspect = true;
            var rgt = Stretch(UI("Text", rg)); rgt.offsetMin = new Vector2(68f, 0f);
            p.allGoldText = DarkText(rgt, "1", 32, TextAnchor.MiddleLeft, ShopDark); p.allGoldText.font = HudFont();

            // 3 thẻ nhiệm vụ
            float[] cx = { 43f, 409f, 776f };
            for (int i = 0; i < 3; i++)
            {
                var card = At(window, "Card" + i, cx[i] + 165.5f, -308f - 146.5f - D, 331f, 293f);
                var c = new DailyQuestPopup.Card();
                c.background = AddImage(card, s.cardDoing, Hex("#FFF6E2"));
                c.button = MakeButton(c.background);
                card.gameObject.AddComponent<ButtonBounce>();
                c.star = AddImage(At(card, "Star", 36f, -36f, 52f, 52f), s.starOff, Hex("#E8D9B0")); c.star.preserveAspect = true;
                c.icon = AddImage(At(card, "Icon", 165.5f, -67f, 95f, 95f), null, Color.white); c.icon.preserveAspect = true;
                c.text = DarkText(At(card, "Text", 165.5f, -146f, 315f, 40f), "Chơi 30 phút trong ngày", 25, TextAnchor.MiddleCenter, QuestBlue);
                c.text.font = HudFont();
                FitText(c.text, 16, 25);
                c.bar = Bar(card, s, 165.5f, -190f, 281f, 40f, 24);
                var sh = At(card, "Shovel", 165.5f, -250f, 160f, 50f);
                var shi = At(sh, "Icon", 50f, -25f, 42f, 46f); AddImage(shi, s.shovel, Color.white).preserveAspect = true;
                var sht = Stretch(UI("Text", sh)); sht.offsetMin = new Vector2(78f, 0f);
                c.shovelText = DarkText(sht, "4", 34, TextAnchor.MiddleLeft, ShopDark); c.shovelText.font = HudFont();
                p.cards[i] = c;
            }

            // Đường kẻ + thanh xẻng + ô công trình thưởng
            var line = At(window, "Divider", size.x * 0.5f, -622f - D, 1066f, 3f);
            AddImage(line, null, Hex("#EED9B0"));
            var foot = At(window, "Footer", 448f, -695f - D, 640f, 100f);
            p.footerText = DarkText(foot, "Mở khóa công trình bằng cách\nhoàn thành các Nhiệm vụ hàng ngày", 28, TextAnchor.MiddleCenter, QuestBlue);
            p.footerText.font = HudFont();
            p.footerText.lineSpacing = 1.3f;
            p.shovelBar = Bar(window, s, 492f, -801f - D, 432f, 47f, 28);
            var bigShovel = At(window, "Shovel", 259f, -803f - D, 90f, 98f);
            AddImage(bigShovel, s.shovel, Color.white).preserveAspect = true;
            // Ô công trình thưởng: BẤM VÀO Ô để nhận (bỏ nút "Xem", chốt 02/12)
            var rare = At(window, "Rare", 893f, -763.5f - D, 220f, 180f); // giữa đường kẻ và cạnh dưới popup
            var rareImg = AddImage(rare, s.rareBox, Hex("#E2D3AE"));
            p.rareButton = MakeButton(rareImg);
            p.rareButton.transition = Selectable.Transition.None; // hiệu ứng bấm do DailyQuestPopup làm
            p.rareArt = AddImage(At(rare, "Art", 110f, -80f, 180f, 130f), null, Color.white); p.rareArt.preserveAspect = true;
            var lk = At(rare, "Lock", 110f, -75f, 64f, 84f);
            AddImage(lk, s.lockIcon, Hex("#F5C033")).preserveAspect = true;
            p.rareLock = lk.gameObject;
            return p;
        }

        static AchievementPopup BuildAchievementPopup(RectTransform safe, QuestSprites s, QuestManager qm)
        {
            var size = new Vector2(1150f, 880f);
            var window = QuestWindow(safe, "AchievementPopup", s, "Thành tích", size, out var anim, out var close);
            var root = (RectTransform)window.parent;
            var p = root.gameObject.AddComponent<AchievementPopup>();
            p.anim = anim; p.closeButton = close; p.quests = qm; p.icons = s.icons;
            p.rowDoing = s.rowDoing; p.rowDone = s.rowDone; p.iconBoxDoing = s.iconBlue; p.iconBoxDone = s.iconGreen;
            p.rewardDoing = s.rewardBeige; p.rewardDone = s.rewardGreen;

            var panel = Stretch(UI("Panel", window));
            panel.offsetMin = new Vector2(40f, 36f); panel.offsetMax = new Vector2(-40f, -100f);
            var pi = AddImage(panel, s.panel, Hex("#F5E5BA"));
            if (s.panel) { pi.type = Image.Type.Sliced; pi.pixelsPerUnitMultiplier = 2f; }

            var viewport = Stretch(UI("Viewport", panel));
            viewport.offsetMin = new Vector2(18f, 14f); viewport.offsetMax = new Vector2(-48f, -14f);
            var vi = AddImage(viewport, null, Color.clear); vi.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = UI("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
            var vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 16f; vl.padding = new RectOffset(4, 4, 6, 10);
            vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = panel.gameObject.AddComponent<ScrollRect>();
            sr.viewport = viewport; sr.content = content; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 40f; sr.decelerationRate = 0.12f;
            p.scroll = sr; p.content = content;

            // thanh cuộn dọc bên phải
            var track = UI("Scrollbar", panel);
            track.anchorMin = new Vector2(1f, 0f); track.anchorMax = new Vector2(1f, 1f); track.pivot = new Vector2(1f, 0.5f);
            track.anchoredPosition = new Vector2(-14f, 0f); track.sizeDelta = new Vector2(16f, -40f);
            var ti = AddImage(track, s.scrollTrack, Hex("#B5A69C"));
            if (s.scrollTrack) { ti.type = Image.Type.Sliced; ti.pixelsPerUnitMultiplier = s.scrollTrack.rect.width / 16f; }
            var sliding = Stretch(UI("Sliding", track));
            var handle = Stretch(UI("Handle", sliding));
            handle.offsetMin = new Vector2(-5f, 0f); handle.offsetMax = new Vector2(5f, 0f);
            var hi = AddImage(handle, s.scrollThumb, Hex("#3B86D0"));
            if (s.scrollThumb) { hi.type = Image.Type.Sliced; hi.pixelsPerUnitMultiplier = s.scrollThumb.rect.width / 26f; }
            hi.raycastTarget = true;
            var sb = track.gameObject.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop; sb.handleRect = handle; sb.targetGraphic = hi; sb.transition = Selectable.Transition.None;
            sr.verticalScrollbar = sb; sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            p.rowTemplate = BuildAchievementRow(content, s);
            var empty = Stretch(UI("Empty", panel));
            p.emptyText = DarkText(empty, "Đã nhận hết thành tích hiện có.\nLên level để mở thêm!", 30, TextAnchor.MiddleCenter, QuestBlue);
            p.emptyText.gameObject.SetActive(false);
            return p;
        }

        static AchievementRow BuildAchievementRow(RectTransform content, QuestSprites s)
        {
            const float H = 150f, RW = 175f;
            var rt = UI("RowTemplate", content);
            rt.sizeDelta = new Vector2(0f, H);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = H;
            var r = rt.gameObject.AddComponent<AchievementRow>();
            r.background = AddImage(rt, s.rowDoing, Hex("#FFF6E2"));
            if (s.rowDoing) { r.background.type = Image.Type.Sliced; r.background.pixelsPerUnitMultiplier = 2.6f; }
            r.button = MakeButton(r.background);
            rt.gameObject.AddComponent<ButtonBounce>();

            var box = UI("IconBox", rt);
            box.anchorMin = box.anchorMax = new Vector2(0f, 0.5f); box.pivot = new Vector2(0f, 0.5f);
            box.anchoredPosition = new Vector2(14f, 0f); box.sizeDelta = new Vector2(122f, 122f);
            r.iconBox = AddImage(box, s.iconBlue, Hex("#8ECFF0"));
            r.icon = AddImage(Stretch(UI("Icon", box)), null, Color.white);
            r.icon.rectTransform.offsetMin = new Vector2(12f, 12f); r.icon.rectTransform.offsetMax = new Vector2(-12f, -12f);
            r.icon.preserveAspect = true;

            var title = UI("Title", rt);
            title.anchorMin = new Vector2(0f, 1f); title.anchorMax = new Vector2(1f, 1f); title.pivot = new Vector2(0f, 1f);
            title.offsetMin = new Vector2(160f, -66f); title.offsetMax = new Vector2(-RW - 20f, -14f);
            r.title = DarkText(title, "Chơi 3 ngày liên tiếp", 32, TextAnchor.MiddleLeft, QuestBlue);
            r.title.font = HudFont();
            FitText(r.title, 20, 32);

            var barHolder = UI("BarHolder", rt);
            barHolder.anchorMin = new Vector2(0f, 0f); barHolder.anchorMax = new Vector2(1f, 0f); barHolder.pivot = new Vector2(0f, 0f);
            barHolder.offsetMin = new Vector2(160f, 26f); barHolder.offsetMax = new Vector2(-RW - 30f, 70f);
            r.bar = Bar(barHolder, s, 0f, 0f, 10f, 44f, 28);
            var barRt = (RectTransform)r.bar.transform;
            barRt.anchorMin = Vector2.zero; barRt.anchorMax = Vector2.one; barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.offsetMin = barRt.offsetMax = Vector2.zero;

            var claim = UI("Claim", rt);
            claim.anchorMin = new Vector2(0f, 0f); claim.anchorMax = new Vector2(1f, 0f); claim.pivot = new Vector2(0.5f, 0f);
            claim.offsetMin = new Vector2(160f, 14f); claim.offsetMax = new Vector2(-RW - 20f, 84f);
            r.claimText = HudText(claim, "Lấy phần thưởng!", 42, TextAnchor.MiddleCenter);
            r.claimText.gameObject.SetActive(false);

            var reward = UI("Reward", rt);
            reward.anchorMin = new Vector2(1f, 0f); reward.anchorMax = new Vector2(1f, 1f); reward.pivot = new Vector2(1f, 0.5f);
            reward.offsetMin = new Vector2(-RW, 5f); reward.offsetMax = new Vector2(-5f, -5f);
            r.rewardBox = AddImage(reward, s.rewardBeige, Hex("#F5E2B4"));
            var ri = UI("Icon", reward);
            ri.anchorMin = ri.anchorMax = new Vector2(0.5f, 1f); ri.anchoredPosition = new Vector2(0f, -44f); ri.sizeDelta = new Vector2(66f, 66f);
            r.rewardIcon = AddImage(ri, s.coin, Color.white); r.rewardIcon.preserveAspect = true;
            var rtxt = UI("Text", reward);
            rtxt.anchorMin = new Vector2(0f, 0f); rtxt.anchorMax = new Vector2(1f, 0f); rtxt.pivot = new Vector2(0.5f, 0f);
            rtxt.anchoredPosition = new Vector2(0f, 8f); rtxt.sizeDelta = new Vector2(0f, 44f);
            r.rewardText = DarkText(rtxt, "10.000", 32, TextAnchor.MiddleCenter, ShopDark);
            r.rewardText.font = HudFont();
            FitText(r.rewardText, 18, 32);
            return r;
        }
    }
}
