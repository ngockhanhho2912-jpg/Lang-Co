using System;
using System.Collections;
using System.Collections.Generic;
using LangCo.Analytics;
using LangCo.Shop;
using LangCo.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// "Popup tiến trình Level" (nút sách / ngôi sao level) và "Popup lên cấp" theo bản xem trước + sheet UNITY.
    /// Ảnh trong Resources/Level, giao diện dựng bằng code (không cần dựng lại scene).
    /// </summary>
    public class LevelPopups : MonoBehaviour
    {
        [Serializable]
        public class State
        {
            public List<int> claimedGroups = new List<int>(); // nhóm level đã nhận thưởng "xây hết"
        }

        public State state = new State();
        public GameHud hud;
        public BuildingLayer buildings;

        /// <summary>
        /// Nhóm level + thưởng khi xây hết công trình trong nhóm (chốt 01/12):
        /// Level 1 = 100.000 tiền đồng · 2-4 = 200.000 · 5-7 = 300.000 · 8-10 = 30 nén vàng.
        /// </summary>
        static readonly (int from, int to, long coin, int gold)[] Groups =
            { (1, 1, 100000, 0), (2, 4, 200000, 0), (5, 7, 300000, 0), (8, 10, 0, 30) };

        static readonly Color Brown = Hex("#4A2410"), Cream = Hex("#FFF3CF"), Blue = Hex("#2A5BB5"), LockedText = Hex("#9A8F80"),
                              DarkBlue = Hex("#1D4E89");
        const float K = 2.2f; // ảnh cắt lớn ~2,2 lần kích thước thiết kế (màn 1920×1080)

        Font font;
        ShopCatalog catalog;
        static Material grayMat;

        void Start()
        {
            if (hud == null) hud = GetComponent<GameHud>();
            if (buildings == null) buildings = FindFirstObjectByType<BuildingLayer>();
            font = hud != null && hud.levelText != null ? hud.levelText.font : null;
            if (hud != null)
            {
                if (hud.collectionButton != null) hud.collectionButton.onClick.AddListener(() => ShowProgress(-1));
                if (hud.levelButton != null) hud.levelButton.onClick.AddListener(() => ShowProgress(-1));
                hud.LeveledUp += OnLeveledUp;
            }
        }

        // =====================================================================
        // Dữ liệu
        // =====================================================================

        ShopCatalog Catalog
        {
            get
            {
                if (catalog == null) { var all = Resources.FindObjectsOfTypeAll<ShopCatalog>(); if (all.Length > 0) catalog = all[0]; }
                return catalog;
            }
        }

        /// <summary>Công trình mở khoá trong khoảng level (không tính đồ trang trí), theo thứ tự level rồi thứ tự shop.</summary>
        List<ShopItem> ItemsFor(int from, int to)
        {
            var list = new List<ShopItem>();
            if (Catalog == null) return list;
            foreach (var it in Catalog.items)
                if (it != null && it.category != ShopCategory.TrangTri && it.icon != null && it.requiredLevel >= from && it.requiredLevel <= to) list.Add(it);
            var order = Catalog.items;
            list.Sort((a, b) => a.requiredLevel != b.requiredLevel ? a.requiredLevel.CompareTo(b.requiredLevel) : order.IndexOf(a).CompareTo(order.IndexOf(b)));
            return list;
        }

        HashSet<ShopItem> BuiltItems()
        {
            var set = new HashSet<ShopItem>();
            if (buildings != null) foreach (var p in buildings.Placed()) if (p.built && p.item != null) set.Add(p.item);
            return set;
        }

        int GroupOf(int level)
        {
            for (int i = 0; i < Groups.Length; i++) if (level <= Groups[i].to) return i;
            return Groups.Length - 1;
        }

        // =====================================================================
        // Popup tiến trình Level — cuộn dọc liền mạch qua các nhóm level
        // =====================================================================

        GameObject progressRoot;
        ScrollRect scroll;
        RectTransform content, thumb, track;
        Text titleText;
        readonly List<float> sectionTops = new List<float>(); // y (dương, tính từ đỉnh content) của từng nhóm
        int shownTitle = -1;
        const float TrackH = 815f, ThumbH = 160f, ViewH = 760f;

        // ----- Cho hướng dẫn chơi -----
        public bool ProgressOpen => progressRoot != null;
        public GameObject ProgressRootObject => progressRoot;
        public RectTransform ProgressClose => progressRoot != null ? progressRoot.transform.Find("Window/Close") as RectTransform : null;

        public void ShowProgress(int group)
        {
            if (progressRoot != null) return;
            var root = NewRoot(out var rt, new Color(0.13f, 0.12f, 0.12f, 0.62f));
            progressRoot = root;

            var win = Sliced(rt, "Window", L("lv_frame"), new Vector2(0f, -46f), new Vector2(1450f, 880f)).rectTransform;
            Img(win, "Star", L("lv_star"), new Vector2(-627f, 412f), new Vector2(110f, 106f));
            titleText = Label(win, "", UiFont.Title, Brown, TextAnchor.MiddleCenter, new Vector2(0f, 386f), new Vector2(900f, 90f));
            var close = Img(win, "Close", L("lv_close"), new Vector2(665f, 386f), new Vector2(66f, 70f));
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => Close(root));

            // Vùng cuộn: ngay dưới dải tiêu đề vàng tới đáy khung
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image)).GetComponent<RectTransform>();
            viewport.SetParent(win, false);
            viewport.sizeDelta = new Vector2(1400f, ViewH);
            viewport.anchoredPosition = new Vector2(0f, -48f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f); // nhận vuốt cả ở chỗ trống
            content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 1f);
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic; scroll.inertia = true; scroll.decelerationRate = 0.12f;
            scroll.scrollSensitivity = 45f;
            scroll.onValueChanged.AddListener(_ => SyncScroll());

            // Nút tab "Level" dưới khung
            var tab = Sliced(rt, "Tab", L("lv_tab"), new Vector2(0f, -500f), new Vector2(330f, 86f));
            var tt = Label(tab.rectTransform, "Level", 46, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 2f), new Vector2(330f, 86f));
            Outline(tt, DarkBlue, 3f);

            // Thanh cuộn dọc bên phải (kéo / chạm để cuộn)
            var tr = Img(rt, "ScrollTrack", Capsule(), new Vector2(785f, -43f), new Vector2(34f, TrackH));
            tr.type = Image.Type.Sliced; tr.color = new Color(0.36f, 0.27f, 0.2f, 0.75f);
            track = tr.rectTransform;
            thumb = Img(track, "Thumb", L("lv_scroll_thumb"), Vector2.zero, new Vector2(42f, ThumbH)).rectTransform;
            thumb.GetComponent<Image>().raycastTarget = false;
            tr.gameObject.AddComponent<TrackInput>().owner = this;

            BuildContent();
            int target = group >= 0 ? group : GroupOf(hud != null ? hud.level : 1);
            Canvas.ForceUpdateCanvases();
            ScrollToSection(target);
            SyncScroll();
            StartCoroutine(PopIn(root, win));
        }

        void BuildContent()
        {
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            sectionTops.Clear();
            var built = BuiltItems();
            float y = 0f;
            for (int gi = 0; gi < Groups.Length; gi++)
            {
                sectionTops.Add(y);
                y += BuildSection(gi, y, built);
            }
            content.sizeDelta = new Vector2(1400f, y + 30f);
            // Toạ độ các phần tử tính từ MÉP TRÊN giữa content (y âm đi xuống) → neo con vào đỉnh-giữa content
            for (int i = 0; i < content.childCount; i++)
            {
                var c = (RectTransform)content.GetChild(i);
                c.anchorMin = c.anchorMax = new Vector2(0.5f, 1f);
            }
        }

        /// <summary>Dựng 1 nhóm level bắt đầu ở toạ độ top (tính từ đỉnh content, đi xuống). Trả về chiều cao.</summary>
        float BuildSection(int gi, float top, HashSet<ShopItem> built)
        {
            var grp = Groups[gi];
            var items = ItemsFor(grp.from, grp.to);
            int done = 0; foreach (var it in items) if (built.Contains(it)) done++;
            float pct = items.Count > 0 ? (float)done / items.Count : 0f;
            Vector2 P(float x, float y) => new Vector2(x, -(top + y)); // y tính từ đỉnh nhóm, đi xuống

            // Tên nhóm (để biết đã cuộn sang nhóm nào); nhóm đầu đã có trên dải tiêu đề
            float y0 = 0f;
            if (gi > 0)
            {
                var band = Img(content, "GroupTitle", null, P(0f, 46f), new Vector2(1320f, 64f));
                band.color = Hex("#FBE3A0"); band.raycastTarget = false;
                Img(content, "Star", L("lv_star"), P(-600f, 46f), new Vector2(56f, 54f)).raycastTarget = false;
                Label(content, grp.from == grp.to ? $"Level {grp.from}" : $"Level {grp.from} - {grp.to}", 42, Brown, TextAnchor.MiddleCenter, P(0f, 46f), new Vector2(800f, 60f));
                y0 = 100f;
            }

            UiFont.Fit(Label(content, "Thu thập và xây dựng tất cả các tòa nhà để\nnhận phần thưởng này", UiFont.Body, Blue, TextAnchor.MiddleCenter, P(-70f, y0 + 60f), new Vector2(820f, 126f)),
                       UiFont.Body, UiFont.Caption);
            var rail = Sliced(content, "Rail", L("lv_bar_rail"), P(-70f, y0 + 162f), new Vector2(660f, 60f)).rectTransform;
            if (pct > 0f)
            {
                var fill = Sliced(rail, "Fill", L("lv_bar_fill"), Vector2.zero, new Vector2(Mathf.Lerp(54f, 646f, pct), 46f)).rectTransform;
                fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0f, 0.5f);
                fill.anchoredPosition = new Vector2(7f, 0f);
            }
            var pt = Label(rail, $"{Mathf.RoundToInt(pct * 100f)}%", 36, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 2f), new Vector2(640f, 56f));
            Outline(pt, Brown, 3f);

            // Ô phần thưởng (xây hết → chạm để nhận)
            bool claimed = state.claimedGroups.Contains(gi), canClaim = pct >= 1f && !claimed;
            var box = Img(content, "Reward", L("lv_reward_box"), P(451f, y0 + 100f), new Vector2(156f, 183f));
            bool isCoin = grp.coin > 0;
            if (isCoin) Img(box.rectTransform, "Coin", L("up_coin"), new Vector2(0f, 26f), new Vector2(84f, 89f));
            else Img(box.rectTransform, "Gold", L("lv_gold"), new Vector2(0f, 26f), new Vector2(106f, 75f));
            string amount = isCoin ? ShopFormat.Number(grp.coin) : grp.gold.ToString();
            var amt = Label(box.rectTransform, claimed ? "Đã nhận" : amount, claimed ? UiFont.Caption : (isCoin ? UiFont.Number : 46), Brown, TextAnchor.MiddleCenter, new Vector2(0f, -48f), new Vector2(150f, 56f));
            if (isCoin && !claimed) UiFont.Fit(amt, UiFont.Number, UiFont.Caption);
            if (claimed) box.color = new Color(1f, 1f, 1f, 0.6f);
            if (canClaim)
            {
                var tag = Sliced(box.rectTransform, "Claim", L("up_btn_green"), new Vector2(0f, -110f), new Vector2(150f, 50f));
                Label(tag.rectTransform, "NHẬN", UiFont.Caption, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 2f), new Vector2(150f, 50f));
                int g = gi;
                var boxRt = box.rectTransform;
                box.gameObject.AddComponent<Button>().onClick.AddListener(() => ClaimGroup(g, boxRt));
            }

            // Vạch ngăn
            var line = Img(content, "Line", null, P(0f, y0 + 228f), new Vector2(1300f, 3f));
            line.color = Hex("#E9D6A4"); line.raycastTarget = false;

            // Lưới công trình: 7 cột, tên dưới thẻ (2 dòng, tự co 32 → 28)
            // (06/12: chữ tên to lên nên cột rộng hơn: 8 → 7 cột, hàng cao hơn)
            const int cols = 7;
            const float cw = 151f, ch = 145f, px = 190f, nameH = 100f, py = ch + 6f + nameH + 12f;
            float gridTop = y0 + 255f, x0 = -(cols - 1) * px * 0.5f;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                bool ok = built.Contains(it);
                var pos = P(x0 + (i % cols) * px, gridTop + ch * 0.5f + (i / cols) * py);
                var card = Img(content, "Card", L(ok ? "lv_card_built" : "lv_card_locked"), pos, new Vector2(cw, ch));
                var art = Img(card.rectTransform, "Art", it.icon, new Vector2(0f, -4f), new Vector2(cw * 0.82f, ch * 0.78f));
                art.preserveAspect = true; art.raycastTarget = false;
                if (!ok) art.material = GrayMaterial();
                var info = Img(card.rectTransform, "Info", L("lv_info"), new Vector2(cw * 0.5f - 20f, ch * 0.5f - 20f), new Vector2(34f, 34f));
                var item = it;
                info.gameObject.AddComponent<Button>().onClick.AddListener(() => Toast(Describe(item, ok)));
                var name = Label(content, it.displayName, UiFont.Caption, ok ? Brown : LockedText, TextAnchor.UpperCenter, pos + new Vector2(0f, -ch * 0.5f - 6f - nameH * 0.5f), new Vector2(px - 4f, nameH));
                name.lineSpacing = 0.85f;
                UiFont.Fit(name, UiFont.Caption, UiFont.MinReadable);
            }
            int rows = Mathf.Max(1, (items.Count + cols - 1) / cols);
            return gridTop + rows * py + 20f;
        }

        void ScrollToSection(int gi)
        {
            if (scroll == null || gi < 0 || gi >= sectionTops.Count) return;
            float max = Mathf.Max(0f, content.sizeDelta.y - ViewH);
            content.anchoredPosition = new Vector2(0f, Mathf.Clamp(sectionTops[gi], 0f, max));
        }

        /// <summary>Cập nhật tiêu đề theo nhóm đang xem + vị trí nút kéo trên thanh cuộn.</summary>
        void SyncScroll()
        {
            if (content == null) return;
            float yTop = content.anchoredPosition.y + 120f; // nhóm có đỉnh đã qua mép trên (+ một chút) = nhóm đang xem
            int cur = 0;
            for (int i = 0; i < sectionTops.Count; i++) if (sectionTops[i] <= yTop) cur = i;
            if (cur != shownTitle)
            {
                shownTitle = cur;
                var g = Groups[cur];
                titleText.text = g.from == g.to ? $"Level {g.from}" : $"Level {g.from} - {g.to}";
            }
            float max = Mathf.Max(1f, content.sizeDelta.y - ViewH);
            float t = Mathf.Clamp01(content.anchoredPosition.y / max);
            thumb.anchoredPosition = new Vector2(0f, Mathf.Lerp((TrackH - ThumbH) * 0.5f, -(TrackH - ThumbH) * 0.5f, t));
        }

        void ScrollToTrackPoint(Vector2 screen, Camera cam)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(track, screen, cam, out var lp)) return;
            float t = Mathf.Clamp01(((TrackH - ThumbH) * 0.5f - lp.y) / (TrackH - ThumbH));
            float max = Mathf.Max(0f, content.sizeDelta.y - ViewH);
            scroll.StopMovement();
            content.anchoredPosition = new Vector2(0f, t * max);
            SyncScroll();
        }

        /// <summary>Chạm / kéo trên thanh cuộn bên phải.</summary>
        class TrackInput : MonoBehaviour, IPointerDownHandler, IDragHandler
        {
            public LevelPopups owner;
            public void OnPointerDown(PointerEventData e) => owner.ScrollToTrackPoint(e.position, e.pressEventCamera);
            public void OnDrag(PointerEventData e) => owner.ScrollToTrackPoint(e.position, e.pressEventCamera);
        }

        void ClaimGroup(int gi, RectTransform from = null)
        {
            if (state.claimedGroups.Contains(gi) || hud == null) return;
            state.claimedGroups.Add(gi);
            var grp = Groups[gi];
            if (grp.coin > 0) hud.SetCoins(hud.coins + grp.coin);
            if (grp.gold > 0) hud.SetGold(hud.gold + grp.gold);
            // Firebase: thưởng xây hết nhóm công trình của tiến trình
            Tracking.ProgressReward(grp.to, grp.coin, grp.gold);
            if (grp.coin > 0) Tracking.Earn(TrkCurrency.Coin, grp.coin, TrkReason.ProgressReward, $"group_{grp.from}_{grp.to}", hud.coins);
            if (grp.gold > 0) Tracking.Earn(TrkCurrency.Gold, grp.gold, TrkReason.ProgressReward, $"group_{grp.from}_{grp.to}", hud.gold);
            // Tiền bay từ ô thưởng vào ô tiền trên HUD (bộ đếm đếm dần lên) + thông báo tổng mới
            RewardFx.Play(hud, from, grp.coin, grp.gold);
            Toast(grp.coin > 0 ? $"Nhận +{ShopFormat.Number(grp.coin)} tiền đồng! Tổng: {ShopFormat.Number(hud.coins)}"
                               : $"Nhận +{grp.gold} nén vàng! Tổng: {hud.gold}");
            Debug.Log($"[Level] Nhận thưởng xây hết nhóm {grp.from}-{grp.to}: +{ShopFormat.Number(grp.coin)} tiền đồng, +{grp.gold} nén vàng");
            var save = FindFirstObjectByType<SaveSystem>();
            if (save != null) save.Save();
            float keep = content.anchoredPosition.y;
            BuildContent();
            content.anchoredPosition = new Vector2(0f, keep);
            SyncScroll();
        }

        static string Describe(ShopItem it, bool built)
        {
            string cat = it.category == ShopCategory.DanCu ? "Dân cư" : it.category == ShopCategory.ThuongMai ? "Thương mại" : "Cộng đồng";
            return $"{it.displayName} · {cat} · mở ở level {it.requiredLevel}" + (built ? " · đã xây" : "");
        }

        // =====================================================================
        // Popup lên cấp
        // =====================================================================

        readonly Queue<(int level, long coin, int gold)> levelQueue = new Queue<(int, long, int)>();
        GameObject levelUpRoot;
        /// <summary>Popup "Lên cấp" đang mở (Giúp dân làng chờ đóng xong mới mở khoá ở Lv 3).</summary>
        public bool LevelUpOpen => levelUpRoot != null;

        void OnLeveledUp(int level, long coin, int gold)
        {
            levelQueue.Enqueue((level, coin, gold));
            if (levelUpRoot == null) ShowNextLevelUp();
        }

        void ShowNextLevelUp()
        {
            if (levelQueue.Count == 0) return;
            var (level, coin, gold) = levelQueue.Dequeue();
            if (progressRoot != null) Close(progressRoot);
            var root = NewRoot(out var rt, new Color(0.27f, 0.19f, 0.12f, 0.9f));
            levelUpRoot = root;
            AudioManager.PlayLevelUp();

            // Hào quang (xoay chậm theo thiết kế) + ngôi sao số level + ruy băng
            var rays = Img(rt, "Rays", Rays(), new Vector2(0f, 330f), new Vector2(980f, 980f));
            rays.color = new Color(1f, 0.92f, 0.7f, 0.55f); rays.raycastTarget = false;
            var star = Img(rt, "Star", L("up_star"), new Vector2(0f, 360f), new Vector2(210f, 202f));
            var num = Label(star.rectTransform, level.ToString(), 120, Brown, TextAnchor.MiddleCenter, new Vector2(0f, -6f), new Vector2(210f, 160f));
            Outline(num, Cream, 4f);
            var rib = Img(rt, "Ribbon", L("up_ribbon"), new Vector2(0f, 250f), new Vector2(600f, 135f));
            var rt2 = Label(rib.rectTransform, "LÊN CẤP!", 60, Hex("#FFF4E0"), TextAnchor.MiddleCenter, new Vector2(0f, 12f), new Vector2(520f, 90f));
            Outline(rt2, Brown, 4f);

            // Dải "Bạn đã mở khóa những công trình sau:"
            var band = Sliced(rt, "Band", L("up_band"), new Vector2(0f, 122f), new Vector2(2400f, 100f));
            band.raycastTarget = false;
            Label(band.rectTransform, "Bạn đã mở khóa những công trình sau:", 38, Brown, TextAnchor.MiddleCenter, new Vector2(0f, 2f), new Vector2(1000f, 80f));
            for (int s = 0; s < 3; s++)
            {
                float sz = s == 1 ? 26f : 22f;
                Img(band.rectTransform, "Star", L("up_star_small"), new Vector2(-560f + s * 52f, 4f), new Vector2(sz, sz));
                Img(band.rectTransform, "Star", L("up_star_small"), new Vector2(560f - s * 52f, 4f), new Vector2(sz, sz));
            }

            // Băng thẻ vuốt ngang: thưởng (xanh) trước, rồi công trình mới (vàng, nhãn MỚI!)
            var strip = Sliced(rt, "Strip", L("up_strip"), new Vector2(0f, -150f), new Vector2(2400f, 446f)).rectTransform;
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image)).GetComponent<RectTransform>();
            viewport.SetParent(strip, false);
            viewport.sizeDelta = new Vector2(1920f, 430f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0f, 0.5f);

            var cards = new List<Action<RectTransform, float>>();
            Transform rewardFrom = null; // thẻ thưởng: xu / nén bay từ đây vào HUD khi bấm Tiếp tục
            if (gold > 0) cards.Add((p, x) => rewardFrom = RewardCard(p, x, L("up_gold"), gold, "Nén vàng"));
            if (coin > 0) cards.Add((p, x) => rewardFrom = RewardCard(p, x, L("up_coin"), coin, "Tiền đồng"));
            foreach (var it in ItemsFor(level, level)) { var item = it; cards.Add((p, x) => ItemCard(p, x, item)); }
            const float cardW = 300f, gap = 26f, pad = 110f;
            for (int i = 0; i < cards.Count; i++) cards[i](content, pad + cardW * 0.5f + i * (cardW + gap));
            float contentW = pad * 2f + cards.Count * cardW + Mathf.Max(0, cards.Count - 1) * gap;
            content.sizeDelta = new Vector2(contentW, 430f);
            content.anchoredPosition = new Vector2(-960f, 0f);

            var sr = viewport.gameObject.AddComponent<ScrollRect>();
            sr.content = content; sr.horizontal = true; sr.vertical = false;
            sr.movementType = ScrollRect.MovementType.Elastic; sr.inertia = true; sr.scrollSensitivity = 30f;
            sr.viewport = viewport;

            // Thanh cuộn ngang dưới băng thẻ
            var trk = Img(rt, "HTrack", Capsule(), new Vector2(0f, -398f), new Vector2(1600f, 20f));
            trk.type = Image.Type.Sliced; trk.color = Hex("#E9D8B6"); trk.raycastTarget = false;
            var hthumb = Img(trk.rectTransform, "Thumb", Capsule(), Vector2.zero, new Vector2(120f, 20f));
            hthumb.type = Image.Type.Sliced; hthumb.color = Hex("#C84A32"); hthumb.raycastTarget = false;
            float visible = Mathf.Clamp01(1920f / Mathf.Max(1f, contentW));
            hthumb.rectTransform.sizeDelta = new Vector2(Mathf.Max(90f, 1600f * visible), 20f);
            sr.onValueChanged.AddListener(v =>
            {
                float w = hthumb.rectTransform.sizeDelta.x;
                hthumb.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-800f + w * 0.5f, 800f - w * 0.5f, Mathf.Clamp01(sr.horizontalNormalizedPosition)), 0f);
            });
            hthumb.rectTransform.anchoredPosition = new Vector2(-800f + hthumb.rectTransform.sizeDelta.x * 0.5f, 0f);
            trk.gameObject.SetActive(contentW > 1920f);

            // Nút
            var share = Sliced(rt, "Share", L("lv_tab"), new Vector2(-660f, -470f), new Vector2(330f, 86f));
            var st = Label(share.rectTransform, "Chia sẻ", 40, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 2f), new Vector2(330f, 86f));
            Outline(st, DarkBlue, 3f);
            share.gameObject.AddComponent<Button>().onClick.AddListener(() => Toast("Tính năng chia sẻ sẽ có trong bản sau"));
            var cont = Sliced(rt, "Continue", L("up_btn_green"), new Vector2(640f, -470f), new Vector2(380f, 96f));
            var ct = Label(cont.rectTransform, "Tiếp tục", 46, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 4f), new Vector2(380f, 96f));
            Outline(ct, Hex("#2E5A17"), 3f);
            // Tiếp tục: thưởng lên cấp (đã cộng trong GameHud.AddXp) bay vào ô tiền + tiếng thu tiền, rồi đóng
            bool claimed = false;
            void Continue()
            {
                if (claimed) return;
                claimed = true;
                RewardFx.Play(hud, rewardFrom, coin, gold);
                Close(root, ShowNextLevelUp);
            }
            cont.gameObject.AddComponent<Button>().onClick.AddListener(Continue);
            // chạm lên vùng tối (ngoài băng thẻ / nút) = Tiếp tục
            var dimBtn = rt.Find("Dim").GetComponent<Button>();
            dimBtn.onClick.RemoveAllListeners();
            dimBtn.onClick.AddListener(Continue);

            StartCoroutine(LevelUpIntro(root, star.rectTransform, rib.rectTransform, rays.rectTransform));
        }

        IEnumerator LevelUpIntro(GameObject root, RectTransform star, RectTransform ribbon, RectTransform rays)
        {
            var g = root.GetComponent<CanvasGroup>();
            star.localScale = ribbon.localScale = Vector3.zero;
            for (float t = 0f; root != null; t += Time.unscaledDeltaTime)
            {
                g.alpha = Mathf.Clamp01(t / 0.2f);
                // sao nảy 0 → 1,1 → 1; ruy băng bung ra sau
                float s = Mathf.Clamp01((t - 0.05f) / 0.45f);
                star.localScale = Vector3.one * (s < 0.6f ? Mathf.Lerp(0f, 1.1f, s / 0.6f) : Mathf.Lerp(1.1f, 1f, (s - 0.6f) / 0.4f));
                float r = Mathf.Clamp01((t - 0.25f) / 0.3f);
                ribbon.localScale = new Vector3(Mathf.Lerp(0.3f, 1f, 1f - (1f - r) * (1f - r)), r, 1f);
                rays.localEulerAngles = new Vector3(0f, 0f, -t * 8f); // hào quang xoay chậm
                yield return null;
            }
        }

        Transform RewardCard(RectTransform parent, float x, Sprite icon, long amount, string name)
        {
            var card = Img(parent, "Reward", L("up_card_reward"), new Vector2(x, 0f), new Vector2(300f, 410f));
            card.rectTransform.anchorMin = card.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            var ic = Img(card.rectTransform, "Icon", icon, new Vector2(0f, 70f), new Vector2(190f, 150f)); ic.preserveAspect = true;
            var a = Label(card.rectTransform, "x" + ShopFormat.Number(amount), 50, Brown, TextAnchor.MiddleCenter, new Vector2(0f, -40f), new Vector2(290f, 64f));
            Outline(a, Cream, 3f);
            Label(card.rectTransform, name, UiFont.Body, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, -150f), new Vector2(290f, 64f));
            return ic.transform;
        }

        void ItemCard(RectTransform parent, float x, ShopItem it)
        {
            var card = Img(parent, "Card", L("up_card"), new Vector2(x, 0f), new Vector2(300f, 410f));
            card.rectTransform.anchorMin = card.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            var art = Img(card.rectTransform, "Art", it.icon, new Vector2(0f, 46f), new Vector2(260f, 220f)); art.preserveAspect = true;
            var tag = Img(card.rectTransform, "New", L("up_tag_new"), new Vector2(-82f, 168f), new Vector2(130f, 54f));
            Label(tag.rectTransform, "MỚI!", UiFont.Caption, Color.white, TextAnchor.MiddleCenter, new Vector2(-10f, 2f), new Vector2(120f, 50f));
            var info = Img(card.rectTransform, "Info", L("lv_info"), new Vector2(112f, 168f), new Vector2(44f, 44f));
            var item = it;
            info.gameObject.AddComponent<Button>().onClick.AddListener(() => Toast(Describe(item, false)));
            UiFont.Fit(Label(card.rectTransform, it.displayName, UiFont.Body, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, -152f), new Vector2(285f, 100f)), UiFont.Body, UiFont.MinReadable);
        }

        // =====================================================================
        // Dựng giao diện (dùng chung)
        // =====================================================================

        GameObject NewRoot(out RectTransform rt, Color dimColor)
        {
            var canvas = hud != null ? hud.GetComponentInParent<Canvas>().rootCanvas : FindFirstObjectByType<Canvas>().rootCanvas;
            var root = new GameObject("LevelPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(Canvas), typeof(GraphicRaycaster));
            rt = (RectTransform)root.transform;
            rt.SetParent(canvas.transform, false);
            Stretch(rt);
            var cv = root.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 4100;
            var dim = Img(rt, "Dim", null, Vector2.zero, Vector2.zero);
            Stretch(dim.rectTransform);
            dim.rectTransform.offsetMin = new Vector2(-1000f, -1000f); dim.rectTransform.offsetMax = new Vector2(1000f, 1000f);
            dim.color = dimColor;
            var b = dim.gameObject.AddComponent<Button>();   // chạm ra ngoài khung = đóng
            b.transition = Selectable.Transition.None;
            var r = root;
            b.onClick.AddListener(() => Close(r));
            return root;
        }

        IEnumerator PopIn(GameObject root, RectTransform win)
        {
            var g = root.GetComponent<CanvasGroup>();
            for (float t = 0f; t < 0.22f && root != null; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.22f;
                g.alpha = k;
                win.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, 1f - (1f - k) * (1f - k));
                yield return null;
            }
            if (root != null) { g.alpha = 1f; win.localScale = Vector3.one; }
        }

        void Close(GameObject root, Action then = null) => StartCoroutine(CloseRoutine(root, then));

        IEnumerator CloseRoutine(GameObject root, Action then)
        {
            if (root == null) { then?.Invoke(); yield break; }
            var g = root.GetComponent<CanvasGroup>();
            g.interactable = false;
            for (float t = 0f; t < 0.15f && root != null; t += Time.unscaledDeltaTime) { g.alpha = 1f - t / 0.15f; yield return null; }
            if (root == progressRoot) { progressRoot = null; content = null; scroll = null; thumb = null; shownTitle = -1; }
            if (root == levelUpRoot) levelUpRoot = null;
            if (root != null) Destroy(root);
            then?.Invoke();
        }

        void Toast(string text)
        {
            var canvas = hud != null ? hud.GetComponentInParent<Canvas>().rootCanvas : FindFirstObjectByType<Canvas>().rootCanvas;
            var go = new GameObject("Toast", typeof(RectTransform), typeof(CanvasGroup), typeof(Canvas));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas.transform, false);
            var cv = go.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 4200;
            var g = go.GetComponent<CanvasGroup>(); g.blocksRaycasts = false;
            var bg = Img(rt, "Bg", Capsule(), new Vector2(0f, -330f), new Vector2(980f, 76f));
            bg.type = Image.Type.Sliced; bg.color = new Color(0.29f, 0.14f, 0.06f, 0.92f);
            Label(bg.rectTransform, text, UiFont.Caption, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(940f, 70f));
            StartCoroutine(ToastLife(go));
        }

        IEnumerator ToastLife(GameObject go)
        {
            var g = go.GetComponent<CanvasGroup>();
            for (float t = 0f; t < 2.2f && go != null; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Clamp01(Mathf.Min(t / 0.15f, (2.2f - t) / 0.4f)); yield return null; }
            if (go != null) Destroy(go);
        }

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static Sprite L(string name)
        {
            if (!cache.TryGetValue(name, out var s) || s == null) cache[name] = s = Resources.Load<Sprite>("Level/" + name);
            return s;
        }

        static Material GrayMaterial()
        {
            if (grayMat == null)
            {
                var sh = Resources.Load<Shader>("Shaders/LangCoUIGray");
                if (sh != null) grayMat = new Material(sh);
            }
            return grayMat;
        }

        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        static Image Img(RectTransform parent, string name, Sprite s, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = s;
            return img;
        }

        static Image Sliced(RectTransform parent, string name, Sprite s, Vector2 pos, Vector2 size)
        {
            var img = Img(parent, name, s, pos, size);
            if (s != null && s.border != Vector4.zero) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = K; }
            return img;
        }

        Text Label(RectTransform parent, string text, int size, Color color, TextAnchor align, Vector2 pos, Vector2 box)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = go.GetComponent<Text>();
            t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Outline(Text t, Color c, float d) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = c; o.effectDistance = new Vector2(d, -d); }

        static Sprite capsule, rays;

        /// <summary>Thanh bo tròn 2 đầu (9-slice) để vẽ ray cuộn / nền thông báo.</summary>
        static Sprite Capsule()
        {
            if (capsule != null) return capsule;
            const int w = 64, h = 64; float r = 31.5f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f));
                px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f));
            }
            tex.SetPixels(px); tex.Apply(false, true);
            return capsule = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(31, 31, 31, 31));
        }

        static Sprite Rays()
        {
            if (rays != null) return rays;
            const int size = 256, count = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c, d = Mathf.Sqrt(dx * dx + dy * dy) / c, a = 0f;
                if (d < 1f)
                {
                    float ray = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(Mathf.Atan2(dy, dx) * count * 0.5f)), 10f);
                    a = Mathf.Clamp01(ray * Mathf.Pow(1f - d, 1.2f) * 0.9f + Mathf.Pow(Mathf.Clamp01(1f - d / 0.55f), 2f) * 0.7f);
                }
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            return rays = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    }
}
