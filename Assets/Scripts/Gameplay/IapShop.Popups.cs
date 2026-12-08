using System;
using System.Collections;
using LangCo.Analytics;
using LangCo.Shop;
using LangCo.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Các popup mua hàng còn lại theo "IAP – Popups mua hàng (xem trước)":
    /// 09–10 Nén vàng (thiếu nén / nút + vàng), 11–12 Tiền đồng (đổi nén lấy đồng / nút + xu), 13–15 Tăng tốc.
    /// </summary>
    public partial class IapShop
    {
        static readonly Color RedText = Hex("#9E2B17"), GreenText = Hex("#3F8A3E");

        GameObject goldPopup, coinPopup, speedPopup;
        RectTransform speedButton;
        // Cho hướng dẫn chơi: popup Tăng tốc (chạm đồng hồ) đang mở + nút Miễn phí / trả nén của nó
        public GameObject SpeedPopupRoot => speedPopup;
        public bool SpeedPopupOpen => speedPopup != null;
        public RectTransform SpeedButton => speedPopup != null ? speedButton : null;

        // =====================================================================
        // 09–10 Nén vàng
        // =====================================================================

        /// <summary>need = số nén cần (0 = mở từ nút + trên HUD, không có 3 ô Cần / Đang có / Thiếu).</summary>
        public void ShowNotEnoughGold(int need)
        {
            if (goldPopup != null) return;
            var root = NewRoot(out var rt);
            goldPopup = root;
            BuildGoldWindow(rt, root, need);
            StartCoroutine(PopIn(root));
        }

        /// <summary>Khung "Nén vàng" — dùng cho popup riêng và cho thẻ trong băng chuyền cửa hàng.</summary>
        RectTransform BuildGoldWindow(RectTransform parent, GameObject root, int need)
        {
            var win = NewWindow(parent, "Nén vàng", new Vector2(1000f, 600f), root);
            int have = hud != null ? hud.gold : 0;
            bool first = !state.goldFirstDone;

            // 06/12: chữ to hơn → câu dẫn được 2 dòng (tự co 38 → 28), các ô Cần/Đang có/Thiếu và gói lùi xuống
            UiFont.Fit(Label(win, need > 0 ? "Bạn cần thêm nén vàng để hoàn tất. Nạp nhanh gói đề xuất bên dưới:" : "Nạp nhanh nén vàng bằng gói bên dưới:",
                             UiFont.Body, Brown, TextAnchor.MiddleCenter, new Vector2(0f, 196f), new Vector2(920f, 110f)),
                       UiFont.Body, UiFont.MinReadable);
            if (need > 0)
            {
                StatBox(win, -300f, 100f, "Cần:", S("ic_gold"), ShopFormat.Number(need), Brown);
                StatBox(win, 0f, 100f, "Đang có:", S("ic_gold"), ShopFormat.Number(have), Brown);
                StatBox(win, 300f, 100f, "Thiếu:", S("ic_gold"), ShopFormat.Number(Math.Max(0, need - have)), RedText);
            }

            // Gói đề xuất: Túi nén
            float py = need > 0 ? -45f : 30f;
            var panel = Sliced(win, "Pack", S("box_balance"), new Vector2(0f, py), new Vector2(900f, 220f)).rectTransform;
            var circle = Img(panel, "Circle", LangCo.UI.ProceduralSprites.Dot, new Vector2(-350f, 0f), new Vector2(170f, 170f));
            circle.color = new Color(1f, 0.96f, 0.88f, 0.8f);
            Img(panel, "Bag", S("ic_bag"), new Vector2(-350f, -4f), Size("ic_bag") * 0.75f);
            if (first)
            {
                var rib = Sliced(panel, "Ribbon", S("badge_ribbon"), new Vector2(-370f, 88f), new Vector2(190f, 48f));
                rib.rectTransform.localEulerAngles = new Vector3(0f, 0f, -8f);
                Label(rib.rectTransform, "x2 LẦN ĐẦU", UiFont.Badge, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(190f, 48f));
            }
            Label(panel, "GÓI ĐỀ XUẤT", UiFont.Caption, Muted, TextAnchor.MiddleLeft, new Vector2(-240f, 72f), new Vector2(380f, 52f), pivotLeft: true);
            UiFont.Fit(Label(panel, $"Túi nén — {GoldAmount} nén vàng", UiFont.Body, Brown, TextAnchor.MiddleLeft, new Vector2(-240f, 16f), new Vector2(420f, 62f), pivotLeft: true),
                       UiFont.Body, UiFont.Caption);
            if (first)
                UiFont.Fit(Label(panel, $"Lần nạp đầu nhân đôi: nhận {GoldAmount * 2} nén vàng!", UiFont.Caption, GreenText, TextAnchor.UpperLeft,
                                 new Vector2(-240f, -62f), new Vector2(400f, 96f), pivotLeft: true),
                           UiFont.Caption, UiFont.MinReadable);
            string price = IapStore.LocalizedPrice(GoldProductId) ?? GoldPrice;
            var buy = PillButton(panel, "btn_red", price, new Vector2(270f, 0f), new Vector2(290f, 96f), UiFont.Button);
            buy.onClick.AddListener(() =>
            {
                buy.interactable = false;
                BuyWithLogin(GoldProductId, error =>
                {
                    if (buy != null) buy.interactable = true;
                    if (!string.IsNullOrEmpty(error)) Toast(error);
                });
            });

            // Xem tất cả gói → băng chuyền gói ưu đãi
            var all = PillButton(win, "btn_cream", "Xem tất cả gói", new Vector2(0f, -215f), new Vector2(320f, 86f), UiFont.Button);
            all.GetComponentInChildren<Text>().color = Brown;
            UiFont.Fit(all.GetComponentInChildren<Text>(), UiFont.Button, UiFont.Caption);
            all.GetComponentInChildren<Outline>().enabled = false;
            if (root == carousel) all.onClick.AddListener(() => target = 0);   // trong cửa hàng: lướt về gói đầu
            else all.onClick.AddListener(() => Close(root, OnCartButton));
            return win;
        }

        bool OnGoldPurchased(string orderId)
        {
            if (!string.IsNullOrEmpty(orderId) && state.grantedOrders.Contains(orderId)) return true; // đã trao rồi
            if (!string.IsNullOrEmpty(orderId)) state.grantedOrders.Add(orderId);
            int amount = state.goldFirstDone ? GoldAmount : GoldAmount * 2;
            state.goldFirstDone = true;
            hud.SetGold(hud.gold + amount);
            IapStore.TryGetPrice(GoldProductId, out double trkPrice, out string trkCur);
            Tracking.IapGoldPack(GoldProductId, trkPrice, trkCur, amount);
            Tracking.Earn(TrkCurrency.Gold, amount, TrkReason.Iap, GoldProductId, hud.gold);
            Debug.Log($"[Cửa hàng] Nạp Túi nén: +{amount} nén vàng (giao dịch {orderId})");
            var save = FindFirstObjectByType<SaveSystem>();
            if (save != null) save.Save();
            var rewards = new[] { new Reward(RewardKind.Gold, amount) };
            if (goldPopup != null) Close(goldPopup, () => ShowSuccess(rewards));
            else if (carousel != null) Close(carousel, () => ShowSuccess(rewards));
            else ShowSuccess(rewards);
            return true;
        }

        // =====================================================================
        // 11–12 Tiền đồng (đổi nén lấy tiền đồng — không qua store)
        // =====================================================================

        static readonly (int gold, long coin, string bonus, int coins)[] Exchanges =
        {
            (10, 100000, null, 3), (50, 550000, "+10%", 6), (200, 2400000, "+20%", 10),
        };

        /// <summary>need = số tiền đồng cần (0 = mở từ nút + trên HUD).</summary>
        public void ShowNotEnoughCoin(long need)
        {
            if (coinPopup != null) return;
            var root = NewRoot(out var rt);
            coinPopup = root;
            BuildCoinWindow(rt, root, need);
            StartCoroutine(PopIn(root));
        }

        /// <summary>Khung "Tiền đồng" (đổi nén lấy tiền đồng) — popup riêng hoặc thẻ trong băng chuyền.</summary>
        RectTransform BuildCoinWindow(RectTransform parent, GameObject root, long need)
        {
            var win = NewWindow(parent, "Tiền đồng", new Vector2(1000f, 620f), root);
            long have = hud != null ? hud.coins : 0;
            int gold = hud != null ? hud.gold : 0;

            if (need > 0)
            {
                StatBox(win, -300f, 210f, "Cần:", S("ic_coin"), ShopFormat.Number(need), Brown);
                StatBox(win, 0f, 210f, "Đang có:", S("ic_coin"), ShopFormat.Number(have), Brown);
                StatBox(win, 300f, 210f, "Thiếu:", S("ic_coin"), ShopFormat.Number(Math.Max(0, need - have)), RedText);
            }

            bool anyLocked = false;
            float cy = need > 0 ? -15f : 20f;
            for (int i = 0; i < Exchanges.Length; i++)
            {
                var ex = Exchanges[i];
                float x = (i - 1) * 300f;
                bool mid = i == 1;
                var card = Sliced(win, "Card", S(mid ? "card_pack_hl" : "card_item"), new Vector2(x, cy), new Vector2(280f, 300f)).rectTransform;
                CoinPile(card, ex.coins, new Vector2(0f, 80f)); // 08/12: đồng nhỏ lại (46 → 34), không đè lên số
                Label(card, ShopFormat.Number(ex.coin), UiFont.Number, Brown, TextAnchor.MiddleCenter, new Vector2(0f, 10f), new Vector2(270f, 52f));
                Label(card, "tiền đồng", UiFont.Caption, Muted, TextAnchor.MiddleCenter, new Vector2(0f, -34f), new Vector2(270f, 44f));
                bool can = gold >= ex.gold;
                anyLocked |= !can;
                var btn = PillButton(card, can ? "btn_red" : "btn_locked", "", new Vector2(0f, -104f), new Vector2(260f, 90f), UiFont.Button);
                IconText(btn.GetComponent<RectTransform>(), S("ic_gold"), ShopFormat.Number(ex.gold), UiFont.Button);
                int k = i;
                btn.onClick.AddListener(() => Exchange(root, k));
                if (mid)
                {
                    var tag = Sliced(card, "Suggest", S("badge_green"), new Vector2(-50f, 152f), new Vector2(150f, 44f));
                    Label(tag.rectTransform, "ĐỀ XUẤT", UiFont.Badge, Hex("#FFF4E0"), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(150f, 44f));
                }
                if (ex.bonus != null)
                {
                    var rib = Sliced(card, "Bonus", S("badge_ribbon"), new Vector2(80f, 128f), new Vector2(120f, 48f));
                    rib.rectTransform.localEulerAngles = new Vector3(0f, 0f, -8f);
                    Label(rib.rectTransform, ex.bonus, UiFont.Badge, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(120f, 48f));
                }
            }

            // Chân popup: nén đang có (+ "Nạp thêm nén vàng" khi có gói chưa đủ nén)
            var foot = new GameObject("Footer", typeof(RectTransform)).GetComponent<RectTransform>();
            foot.SetParent(win, false);
            foot.anchoredPosition = new Vector2(0f, -218f); // 08/12: nâng lên, không đè vạch viền dưới khung
            float shift = anyLocked ? -150f : 0f;
            Label(foot, "Nén vàng đang có:", UiFont.Caption, Brown, TextAnchor.MiddleRight, new Vector2(shift - 40f, 0f), new Vector2(300f, 52f)).rectTransform.pivot = new Vector2(1f, 0.5f);
            Img(foot, "Gold", S("ic_gold"), new Vector2(shift - 10f, 0f), Size("ic_gold") * 0.3f);
            UiFont.Fit(Label(foot, ShopFormat.Number(gold), UiFont.Body, Brown, TextAnchor.MiddleLeft, new Vector2(shift + 20f, 0f), new Vector2(120f, 62f), pivotLeft: true),
                       UiFont.Body, UiFont.MinReadable);
            if (anyLocked)
            {
                var link = Label(foot, "<b>Nạp thêm nén vàng</b>", UiFont.Caption, RedText, TextAnchor.MiddleLeft, new Vector2(shift + 150f, 0f), new Vector2(320f, 52f), pivotLeft: true);
                link.supportRichText = true;
                link.raycastTarget = true;
                var underline = Img(link.rectTransform, "Underline", null, new Vector2(0f, -21f), new Vector2(300f, 3f));
                underline.rectTransform.anchorMin = underline.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                underline.rectTransform.pivot = new Vector2(0f, 0.5f);
                underline.color = RedText; underline.raycastTarget = false;
                var lb = link.gameObject.AddComponent<Button>();
                if (root == carousel && goldCardIndex >= 0) lb.onClick.AddListener(() => target = goldCardIndex);
                else lb.onClick.AddListener(() => Close(root, () => ShowNotEnoughGold(Exchanges[0].gold)));
            }
            return win;
        }

        void Exchange(GameObject root, int i)
        {
            var ex = Exchanges[i];
            if (hud.gold < ex.gold)
            {
                if (root == carousel && goldCardIndex >= 0) target = goldCardIndex;
                else Close(root, () => ShowNotEnoughGold(ex.gold));
                return;
            }
            hud.SetGold(hud.gold - ex.gold);
            hud.SetCoins(hud.coins + ex.coin);
            Tracking.Spend(TrkCurrency.Gold, ex.gold, TrkReason.Exchange, "exchange_" + i, hud.gold);
            Tracking.Earn(TrkCurrency.Coin, ex.coin, TrkReason.Exchange, "exchange_" + i, hud.coins);
            Debug.Log($"[Cửa hàng] Đổi {ex.gold} nén → {ShopFormat.Number(ex.coin)} tiền đồng");
            Close(root, () => ShowSuccess(new[] { new Reward(RewardKind.Coin, ex.coin) }));
        }

        void CoinPile(RectTransform parent, int count, Vector2 center)
        {
            var s = S("ic_coin");
            const float d = 34f;
            // hàng từ dưới lên: 3 = 1 hàng; 6 = 3-2-1; 10 = 4-3-2-1
            int rows = count == 3 ? 1 : count == 6 ? 3 : 4;
            int idx = 0;
            for (int r = 0; r < rows && idx < count; r++)
            {
                int n = count == 3 ? 3 : rows - r;
                for (int c = 0; c < n && idx < count; c++, idx++)
                    Img(parent, "Coin", s, center + new Vector2((c - (n - 1) * 0.5f) * d * 0.95f, -30f + r * d * 0.62f + (count == 3 ? 20f : 0f)), new Vector2(d, d));
            }
        }

        // =====================================================================
        // 13–15 Tăng tốc
        // =====================================================================

        /// <summary>
        /// secondsLeft / total: thời gian còn lại & tổng thời gian xây. freeSeconds: dưới mức này miễn phí.
        /// onSpeedUp(costGold): người chơi đồng ý (đã trừ nén nếu có) → công trình xong ngay.
        /// </summary>
        public void ShowSpeedUp(string name, Sprite art, Func<double> secondsLeft, double total, int freeSeconds, Action<int> onSpeedUp)
        {
            if (speedPopup != null) return;
            var root = NewRoot(out var rt);
            speedPopup = root;
            BuildSpeedWindow(rt, root, name, art, secondsLeft, total, freeSeconds, onSpeedUp);
            StartCoroutine(PopIn(root));
        }

        /// <summary>Thẻ "Tăng tốc" khi không có công trình nào đang xây (trong cửa hàng).</summary>
        RectTransform BuildSpeedEmpty(RectTransform parent, GameObject root)
        {
            var win = NewWindow(parent, "Tăng tốc", new Vector2(900f, 560f), root);
            Img(win, "Hourglass", S("ic_hourglass"), new Vector2(0f, 60f), Size("ic_hourglass") * 0.9f);
            Label(win, "Chưa có công trình nào đang xây", UiFont.Body, Brown, TextAnchor.MiddleCenter, new Vector2(0f, -50f), new Vector2(800f, 62f));
            UiFont.Fit(Label(win, "Khi xây hoặc nâng cấp, quay lại đây để tăng tốc — dưới 5 phút miễn phí,\ncòn lâu hơn trả 1 nén vàng cho mỗi 10 phút.",
                             UiFont.Caption, Muted, TextAnchor.UpperCenter, new Vector2(0f, -170f), new Vector2(840f, 170f)),
                       UiFont.Caption, UiFont.MinReadable);
            return win;
        }

        /// <summary>Khung "Tăng tốc" cho 1 công trình — popup riêng (chạm đồng hồ) hoặc thẻ trong cửa hàng.</summary>
        RectTransform BuildSpeedWindow(RectTransform parent, GameObject root, string name, Sprite art, Func<double> secondsLeft, double total,
                                       int freeSeconds, Action<int> onSpeedUp)
        {
            var win = NewWindow(parent, "Tăng tốc", new Vector2(900f, 560f), root);

            // Bên trái: công trình đang xây (mờ) đứng trên bục hình thoi cùng góc nhìn
            var pic = PlaceOnPedestal(win, art, -250f, -60f, 220f, 230f);
            pic.color = new Color(1f, 1f, 1f, 0.7f);
            Label(win, "ĐANG XÂY", UiFont.Caption, Muted, TextAnchor.MiddleCenter, new Vector2(-250f, 192f), new Vector2(230f, 52f));

            // Bên phải: tên, thanh tiến độ, ghi chú
            UiFont.Fit(Label(win, name, UiFont.Body, Brown, TextAnchor.MiddleLeft, new Vector2(-70f, 134f), new Vector2(460f, 62f), pivotLeft: true),
                       UiFont.Body, UiFont.Caption);
            var rail = Sliced(win, "Rail", S("bar_rail"), new Vector2(160f, 72f), new Vector2(460f, 52f)).rectTransform;
            var fill = Sliced(rail, "Fill", S("bar_fill"), Vector2.zero, new Vector2(100f, 40f)).rectTransform;
            fill.anchorMin = fill.anchorMax = new Vector2(0f, 0.5f); fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = new Vector2(6f, 0f);
            var time = Label(rail, "", UiFont.Caption, Cream, TextAnchor.MiddleCenter, new Vector2(0f, 2f), new Vector2(440f, 52f));
            var to = time.gameObject.AddComponent<Outline>(); to.effectColor = Brown; to.effectDistance = new Vector2(2f, -2f);
            var hint = Label(win, "", UiFont.Caption, Brown, TextAnchor.UpperLeft, new Vector2(-70f, -12f), new Vector2(460f, 110f), pivotLeft: true);
            UiFont.Fit(hint, UiFont.Caption, UiFont.MinReadable);

            // Nút: Miễn phí (xanh) / [nén] n (đỏ)
            var btn = PillButton(win, "btn_red", "", new Vector2(0f, -160f), new Vector2(300f, 96f), UiFont.Button);
            if (root == speedPopup) speedButton = (RectTransform)btn.transform;
            var btnImg = btn.GetComponent<Image>();
            var btnLabel = btn.GetComponentInChildren<Text>();
            var icon = IconText(btn.GetComponent<RectTransform>(), S("ic_gold"), "", UiFont.Button);
            int cost = 0;
            btn.onClick.AddListener(() =>
            {
                if (cost == 0) { Close(root, () => onSpeedUp(0)); return; }
                if (hud.gold < cost) { Close(root, () => ShowNotEnoughGold(cost)); return; }
                hud.SetGold(hud.gold - cost);
                Close(root, () => onSpeedUp(cost));
            });
            StartCoroutine(SpeedUpTick(root, secondsLeft, total, freeSeconds, fill, time, hint, btn, btnImg, btnLabel, icon, c => cost = c));
            return win;
        }

        /// <summary>Đặt ảnh công trình lên bục hình thoi; groundY = chân công trình. Trả về Image công trình.</summary>
        Image PlaceOnPedestal(RectTransform win, Sprite art, float x, float groundY, float maxW, float maxH)
        {
            float hw = maxW, hh = art != null ? hw * art.rect.height / art.rect.width : hw;
            if (hh > maxH) { hw *= maxH / hh; hh = maxH; }
            var iso = IsoPedestal();
            float bw = hw * 1.2f, bh = bw * iso.rect.height / iso.rect.width;
            var ped = Img(win, "Base", iso, Vector2.zero, new Vector2(bw, bh));
            ped.rectTransform.pivot = IsoPedestalTopCenter;
            ped.rectTransform.anchoredPosition = new Vector2(x, groundY + hw * 0.25f);
            var pic = Img(win, "Art", art, Vector2.zero, new Vector2(hw, hh));
            pic.rectTransform.pivot = new Vector2(0.5f, 0f);
            pic.rectTransform.anchoredPosition = new Vector2(x, groundY);
            return pic;
        }

        /// <summary>1 nén cho mỗi 10 phút còn lại (làm tròn lên); dưới freeSeconds = miễn phí.</summary>
        public static int SpeedUpCost(double left, int freeSeconds) => left <= freeSeconds ? 0 : Math.Max(1, (int)Math.Ceiling(left / 600.0));

        IEnumerator SpeedUpTick(GameObject root, Func<double> secondsLeft, double total, int freeSeconds, RectTransform fill, Text time, Text hint,
                                Button btn, Image btnImg, Text btnLabel, (Image icon, Text text) icon, Action<int> setCost)
        {
            while (root != null)
            {
                double left = Math.Max(0, secondsLeft());
                if (left <= 0)
                {
                    if (root != carousel) { Close(root, null); yield break; } // popup riêng: xây xong thì tự đóng
                    // thẻ trong cửa hàng: báo đã xong, không đóng cả cửa hàng
                    time.text = "Đã xong"; fill.sizeDelta = new Vector2(448f, 40f);
                    hint.text = "Công trình đã xây xong"; hint.color = GreenText;
                    btn.interactable = false; icon.icon.enabled = false; icon.text.text = ""; btnLabel.text = "ĐÃ XONG";
                    yield break;
                }
                int s = (int)Math.Ceiling(left);
                time.text = s >= 3600 ? $"Còn {s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"Còn {s / 60}:{s % 60:00}";
                float k = total > 0 ? Mathf.Clamp01((float)(1.0 - left / total)) : 0f;
                fill.sizeDelta = new Vector2(Mathf.Lerp(60f, 448f, k), 40f);

                int cost = SpeedUpCost(left, freeSeconds);
                setCost(cost);
                bool free = cost == 0, enough = hud != null && hud.gold >= cost;
                btnImg.sprite = S(free ? "btn_green" : "btn_red");
                btn.spriteState = new SpriteState { pressedSprite = S(free ? "btn_green_pressed" : "btn_red_pressed") };
                btnLabel.text = free ? "MIỄN PHÍ" : "";
                icon.icon.enabled = !free;
                icon.text.text = free ? "" : cost.ToString();
                if (free) { hint.text = $"Còn dưới {freeSeconds / 60} phút — tăng tốc miễn phí!"; hint.color = GreenText; }
                else if (enough) { hint.text = "1 nén cho mỗi 10 phút còn lại"; hint.color = Brown; }
                else { hint.text = $"Bạn đang có {hud.gold} nén — bấm để nạp thêm nén vàng"; hint.color = RedText; }
                yield return new WaitForSecondsRealtime(0.25f);
            }
        }

        // ---------- tiện ích ----------

        /// <summary>Ô "Cần: [icon] 40" trên đầu popup thiếu tiền.</summary>
        void StatBox(RectTransform parent, float x, float y, string label, Sprite icon, string value, Color valueColor)
        {
            var box = Sliced(parent, "Stat", S("box_balance"), new Vector2(x, y), new Vector2(290f, 70f)).rectTransform;
            var l = Label(box, label, UiFont.Caption, Brown, TextAnchor.MiddleRight, new Vector2(-28f, 0f), new Vector2(116f, 52f));
            l.rectTransform.pivot = new Vector2(1f, 0.5f);
            UiFont.Fit(l, UiFont.Caption, UiFont.MinReadable);
            Img(box, "Icon", icon, new Vector2(-8f, 0f), new Vector2(34f, 30f)).preserveAspect = true;
            UiFont.Fit(Label(box, value, UiFont.Body, valueColor, TextAnchor.MiddleLeft, new Vector2(14f, 0f), new Vector2(124f, 62f), pivotLeft: true),
                       UiFont.Body, UiFont.MinReadable);
        }

        /// <summary>Icon + số căn giữa trong nút (vd. [nén] 50).</summary>
        (Image icon, Text text) IconText(RectTransform button, Sprite icon, string text, int size)
        {
            var img = Img(button, "Icon", icon, new Vector2(-28f, 2f), new Vector2(54f, 38f));
            img.preserveAspect = true; img.raycastTarget = false;
            var t = Label(button, text, size, Cream, TextAnchor.MiddleLeft, new Vector2(4f, 4f), new Vector2(120f, 50f), pivotLeft: true);
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = Brown; o.effectDistance = new Vector2(2f, -2f);
            return (img, t);
        }
    }
}
