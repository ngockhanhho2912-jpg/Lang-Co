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
    /// Cửa hàng nén vàng (nút giỏ hàng) theo "IAP – Popups mua hàng (xem trước)":
    /// băng chuyền các gói — gói giữa to nhất, 2 gói 2 bên nhỏ + mờ hơn, vuốt ngang để chọn, thanh xám báo vị trí.
    /// Bấm giá → IapStore (CH Play / App Store; trong Editor là bảng thanh toán giả lập) → thành công thì nhận thưởng,
    /// popup "Nhận thưởng!" → công trình trong gói lần lượt đặt lên map (miễn phí, không XP).
    /// Giao diện dựng bằng code từ ảnh trong Resources/IAP, không cần dựng lại scene.
    /// </summary>
    public partial class IapShop : MonoBehaviour
    {
        [Serializable]
        public class State
        {
            public List<string> bought = new List<string>();
            public List<string> seenIds = new List<string>();      // gói có hạn: lúc thấy lần đầu (UTC ticks)
            public List<long> seenAt = new List<long>();
            public List<string> pendingItems = new List<string>(); // công trình đã mua, chờ đặt lên map
            public List<string> grantedOrders = new List<string>(); // mã giao dịch đã trao thưởng (chống trao 2 lần)
            public bool goldFirstDone;                              // đã nạp Túi nén lần đầu (lần đầu nhân đôi)
            public int cursor;
        }

        public State state = new State();
        public GameHud hud;
        public BuildingLayer buildings;

        // ---------- Dữ liệu gói (số liệu từ bản xem trước) ----------

        enum RewardKind { Gold, Coin, Building, Builder }

        class Reward
        {
            public RewardKind kind; public long amount; public string item;
            public Reward(RewardKind k, long a, string it = null) { kind = k; amount = a; item = it; }
        }

        class Pack
        {
            public string id, productId, title, price, hero; // hero = công trình hiển thị lớn bên trái
            public int hours;                                // 0 = không giới hạn thời gian
            public int badge;                                // 0 không, 1 con dấu "GẤP 4 LẦN", 2 ruy băng "VĨNH VIỄN"
            public int valueGold;
            public Reward[] rewards;
        }

        static readonly Pack[] Packs =
        {
            new Pack { id = "TanTruongLang", productId = "langco.pack.tantruonglang", title = "Gói Tân trưởng làng", price = "25.000đ", hours = 72, badge = 1, valueGold = 80, hero = "Nhà tranh ao vịt",
                rewards = new[] { new Reward(RewardKind.Gold, 50), new Reward(RewardKind.Coin, 100000), new Reward(RewardKind.Building, 1, "Nhà tranh ao vịt") } },
            new Pack { id = "AoSen", productId = "langco.pack.aosen", title = "Gói Ao sen", price = "49.000đ", hours = 48, valueGold = 80, hero = "Nhà ngói hàng cau",
                rewards = new[] { new Reward(RewardKind.Building, 1, "Nhà ngói hàng cau"), new Reward(RewardKind.Gold, 20), new Reward(RewardKind.Coin, 200000) } },
            new Pack { id = "ChuaLang", productId = "langco.pack.chualang", title = "Gói Chùa làng", price = "249.000đ", hours = 72, valueGold = 320, hero = "Chùa làng",
                rewards = new[] { new Reward(RewardKind.Building, 1, "Chùa làng"), new Reward(RewardKind.Building, 1, "Dinh cơ nhà quan"), new Reward(RewardKind.Gold, 50) } },
            new Pack { id = "ThoXay", productId = "langco.pack.thoxay", title = "Gói Thợ xây", price = "49.000đ", hours = 0, badge = 2, valueGold = 120, hero = null,
                rewards = new[] { new Reward(RewardKind.Builder, 1), new Reward(RewardKind.Gold, 20) } },
        };

        /// <summary>Túi nén vàng (mua nhiều lần — Consumable). Lần nạp đầu nhân đôi.</summary>
        public const string GoldProductId = "langco.gold.42", GoldPrice = "49.000đ";
        public const int GoldAmount = 42;

        /// <summary>Cho bảng thử mua trong Editor: (mã gói, tên, mã sản phẩm).</summary>
        public static IEnumerable<(string id, string title, string productId)> PackList
        {
            get { foreach (var p in Packs) yield return (p.id, p.title, p.productId); }
        }

        /// <summary>Thử: bán lại 1 gói (id null = tất cả gói + x2 lần đầu Túi nén). Phần thưởng đã nhận vẫn giữ.</summary>
        public static void ResellInState(State s, string id)
        {
            if (s == null) return;
            if (id == null) { s.bought.Clear(); s.seenIds.Clear(); s.seenAt.Clear(); s.grantedOrders.Clear(); s.goldFirstDone = false; return; }
            s.bought.Remove(id);
            int i = s.seenIds.IndexOf(id);
            if (i >= 0) { s.seenIds.RemoveAt(i); if (i < s.seenAt.Count) s.seenAt.RemoveAt(i); } // đồng hồ gói chạy lại từ đầu
        }

        /// <summary>Mọi sản phẩm khai báo trên Google Play Console / App Store Connect: (mã, mua nhiều lần?).</summary>
        public static IEnumerable<(string id, bool consumable)> Products
        {
            get
            {
                foreach (var p in Packs) yield return (p.productId, false);
                yield return (GoldProductId, true);
            }
        }

        public static IapShop Instance { get; private set; }
        void Awake() => Instance = this;

        // ---------- Màu / chữ theo thiết kế ----------

        static readonly Color Cream = Hex("#F1CA85"), Brown = Hex("#4A2410"), Muted = Hex("#B86C4A");
        const float K = 2.2f;              // ảnh cắt lớn gấp ~2,2 lần kích thước thiết kế (màn 1920×1080)
        const float Spacing = 980f;        // khoảng cách tâm 2 gói kề nhau trong băng chuyền
        const float SideScale = 0.7f, SideAlpha = 0.55f;

        Font font;
        ShopCatalog catalog;

        void Start()
        {
            if (hud == null) hud = GetComponent<GameHud>();
            if (buildings == null) buildings = FindFirstObjectByType<BuildingLayer>();
            if (hud != null && hud.shopButton != null) hud.shopButton.onClick.AddListener(OnCartButton);
            if (buildings != null) buildings.Built += OnBuilt;
            if (hud != null && hud.goldPlus != null) hud.goldPlus.onClick.AddListener(() => ShowNotEnoughGold(0));
            if (hud != null && hud.coinPlus != null) hud.coinPlus.onClick.AddListener(() => ShowNotEnoughCoin(0));
            font = hud != null && hud.levelText != null ? hud.levelText.font : null;
            IapStore.Purchased += OnStorePurchased; // giao dịch thành công (kể cả giao dịch dở dang từ lần mở trước)
        }

        void OnDestroy() => IapStore.Purchased -= OnStorePurchased;

        // =====================================================================
        // Luồng
        // =====================================================================

        void OnCartButton()
        {
            if (state.pendingItems.Count > 0) { PlaceNext(); return; } // còn công trình đã mua chưa đặt
            if (carousel != null) return;
            // Thẻ trong cửa hàng: các gói ưu đãi còn bán (tiền thật) → Nén vàng (nạp Túi nén) → Tiền đồng (đổi nén lấy đồng)
            var cardsToBuild = new List<Func<RectTransform, GameObject, RectTransform>>();
            foreach (var p in Packs)
            {
                if (state.bought.Contains(p.id) || SecondsLeft(p) == 0) continue;
                var pk = p;
                cardsToBuild.Add((parent, root) => { MarkSeen(pk); return BuildOfferWindow(parent, pk, root); });
            }
            goldCardIndex = -1; // thẻ Nén vàng không nằm trong cửa hàng (người dùng bỏ 01/12) — chỉ hiện khi thiếu nén / nút + vàng
            // Tăng tốc: mỗi công trình đang xây / nâng cấp 1 thẻ; không có thì 1 thẻ báo trống
            var speed = buildings != null ? buildings.SpeedTargets() : new List<BuildingLayer.SpeedTarget>();
            int free = buildings != null ? buildings.freeSpeedupSeconds : 300;
            if (speed.Count == 0) cardsToBuild.Add((parent, root) => BuildSpeedEmpty(parent, root));
            foreach (var s in speed)
            {
                var st = s;
                cardsToBuild.Add((parent, root) => BuildSpeedWindow(parent, root, st.name, st.art, st.secondsLeft, st.total, free, st.finish));
            }
            cardsToBuild.Add((parent, root) => BuildCoinWindow(parent, root, 0));
            ShowCarousel(cardsToBuild);
        }

        int goldCardIndex;

        /// <summary>-1 = không giới hạn, 0 = hết hạn, còn lại = số giây.</summary>
        long SecondsLeft(Pack p)
        {
            if (p.hours <= 0) return -1;
            int i = state.seenIds.IndexOf(p.id);
            if (i < 0) return p.hours * 3600L;
            long left = p.hours * 3600L - (long)(DateTime.UtcNow - new DateTime(state.seenAt[i], DateTimeKind.Utc)).TotalSeconds;
            return Math.Max(0, left);
        }

        void MarkSeen(Pack p)
        {
            if (p.hours > 0 && !state.seenIds.Contains(p.id)) { state.seenIds.Add(p.id); state.seenAt.Add(DateTime.UtcNow.Ticks); }
        }

        void OnBuyPressed(Pack p, Button btn)
        {
            if (state.bought.Contains(p.id)) return;
            btn.interactable = false; // chờ popup đăng nhập / bảng thanh toán
            BuyWithLogin(p.productId, error =>
            {
                if (btn != null) btn.interactable = true;
                if (!string.IsNullOrEmpty(error)) Toast(error);
            });
        }

        /// <summary>Store báo giao dịch thành công: trao thưởng 1 lần cho mỗi mã giao dịch, lưu game, rồi mới xác nhận.</summary>
        bool OnStorePurchased(string productId, string orderId)
        {
            if (productId == GoldProductId) return OnGoldPurchased(orderId);
            var p = Array.Find(Packs, x => x.productId == productId);
            if (p == null) return false;
            if (!string.IsNullOrEmpty(orderId) && state.grantedOrders.Contains(orderId)) return true; // đã trao rồi
            if (state.bought.Contains(p.id)) return true;                                             // gói 1 lần: không trao lại

            state.bought.Add(p.id);
            if (!string.IsNullOrEmpty(orderId)) state.grantedOrders.Add(orderId);
            foreach (var r in p.rewards)
            {
                switch (r.kind)
                {
                    case RewardKind.Gold: hud.SetGold(hud.gold + (int)r.amount); break;
                    case RewardKind.Coin: hud.SetCoins(hud.coins + r.amount); break;
                    case RewardKind.Builder: hud.SetBuilders(hud.builders + 1, hud.maxBuilders + 1); break;
                    case RewardKind.Building: // công trình trong gói: chuyển vào Kho lưu trữ (bản cũ: chờ đặt ngay)
                        if (StoragePopup.Instance != null) StoragePopup.Instance.Add(r.item);
                        else state.pendingItems.Add(r.item);
                        break;
                }
            }
            Debug.Log($"[Cửa hàng] Đã mua {p.title} ({productId}, giao dịch {orderId})");
            // Firebase: gói ưu đãi + từng phần thưởng tiền
            long trkGold = 0;
            foreach (var r in p.rewards)
            {
                if (r.kind == RewardKind.Gold) { trkGold += r.amount; Tracking.Earn(TrkCurrency.Gold, r.amount, TrkReason.Iap, p.id, hud.gold); }
                else if (r.kind == RewardKind.Coin) Tracking.Earn(TrkCurrency.Coin, r.amount, TrkReason.Iap, p.id, hud.coins);
            }
            IapStore.TryGetPrice(productId, out double trkPrice, out string trkCur);
            Tracking.IapGoldPack(p.id, trkPrice, trkCur, trkGold);
            var save = FindFirstObjectByType<SaveSystem>();
            if (save != null) save.Save(); // lưu trước khi xác nhận với store

            if (carousel != null) Close(carousel, () => ShowSuccess(p));
            else ShowSuccess(p);
            return true;
        }

        void PlaceNext()
        {
            while (state.pendingItems.Count > 0)
            {
                var it = FindItem(state.pendingItems[0]);
                if (it == null) { Debug.LogWarning($"[Cửa hàng] Không thấy công trình \"{state.pendingItems[0]}\" trong ShopCatalog"); state.pendingItems.RemoveAt(0); continue; }
                if (buildings != null) buildings.BeginFreePlacement(it);
                return;
            }
        }

        void OnBuilt(ShopItem it)
        {
            if (it == null || state.pendingItems.Count == 0 || !SameName(it.displayName, state.pendingItems[0])) return;
            state.pendingItems.RemoveAt(0);
            if (state.pendingItems.Count > 0) StartCoroutine(NextFrame(PlaceNext));
        }

        static IEnumerator NextFrame(Action a) { yield return null; a(); }

        ShopItem FindItem(string name)
        {
            if (catalog == null)
            {
                var all = Resources.FindObjectsOfTypeAll<ShopCatalog>();
                if (all.Length > 0) catalog = all[0];
            }
            return catalog != null ? catalog.items.Find(x => x != null && SameName(x.displayName, name)) : null;
        }

        static bool SameName(string a, string b) =>
            string.Equals(a?.Trim().Normalize(), b?.Trim().Normalize(), StringComparison.OrdinalIgnoreCase);

        // =====================================================================
        // Băng chuyền gói
        // =====================================================================

        GameObject carousel;
        readonly List<RectTransform> cards = new List<RectTransform>();
        readonly List<CanvasGroup> cardGroups = new List<CanvasGroup>();
        RectTransform barThumb; float barTrackW;
        float pos, target;           // vị trí băng chuyền (đơn vị = gói), đích để trượt tới
        bool dragging;

        void ShowCarousel(List<Func<RectTransform, GameObject, RectTransform>> packs)
        {
            var root = NewRoot(out var rt);
            carousel = root;
            cards.Clear(); cardGroups.Clear();

            var input = root.AddComponent<CarouselInput>();
            input.owner = this;

            var strip = new GameObject("Strip", typeof(RectTransform)).GetComponent<RectTransform>();
            strip.SetParent(rt, false);
            for (int i = 0; i < packs.Count; i++)
            {
                var card = packs[i](strip, root);
                var g = card.gameObject.AddComponent<CanvasGroup>();
                cards.Add(card); cardGroups.Add(g);
            }

            // Thanh xám báo có thể vuốt (ẩn khi chỉ có 1 gói)
            if (packs.Count > 1)
            {
                barTrackW = 320f;
                var track = Sliced(rt, "SwipeTrack", S("btn_locked"), new Vector2(0f, -440f), new Vector2(barTrackW, 22f));
                track.color = new Color(1f, 1f, 1f, 0.45f);
                track.raycastTarget = false;
                var thumb = Sliced(track.rectTransform, "Thumb", S("btn_locked"), Vector2.zero, new Vector2(barTrackW / packs.Count, 22f));
                thumb.raycastTarget = false;
                barThumb = thumb.rectTransform;
            }
            else barThumb = null;

            if (IapStore.UseRealStore) AddRestoreButton(rt);

            // Mở ở gói kế tiếp theo lượt (lần trước xem gói nào thì lần này lệch 1)
            pos = target = 0; // luôn mở ở gói đầu, vuốt sang để xem Nén vàng / Tiền đồng
            Layout();
            StartCoroutine(PopIn(root));
        }

        /// <summary>
        /// Nút "Khôi phục giao dịch" ở góc dưới phải cửa hàng nạp (Apple bắt buộc cho gói mua 1 lần; chốt 08/12).
        /// Gói khôi phục đi qua OnStorePurchased như giao dịch mới; gói đã có trong máy thì không trao lại.
        /// </summary>
        void AddRestoreButton(RectTransform rt)
        {
            var b = PillButton(rt, "btn_cream", "Khôi phục giao dịch", Vector2.zero, new Vector2(380f, 80f), UiFont.Caption);
            var brt = (RectTransform)b.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(1f, 0f);
            brt.anchoredPosition = new Vector2(-120f, 40f); // chừa tai thỏ / góc bo bên phải màn hình ngang
            var t = b.GetComponentInChildren<Text>();
            t.color = Brown;
            t.GetComponent<Outline>().enabled = false;
            UiFont.Fit(t, UiFont.Caption, UiFont.MinReadable);
            b.onClick.AddListener(() =>
            {
                b.interactable = false;
                IapStore.Restore((ok, err) =>
                {
                    if (b != null) b.interactable = true;
                    Toast(ok ? "Đã khôi phục xong các gói bạn từng mua"
                             : string.IsNullOrEmpty(err) ? "Chưa khôi phục được, bạn thử lại sau nhé" : err);
                });
            });
        }

        void Update()
        {
            if (carousel == null || cards.Count == 0) return;
            if (!dragging && Mathf.Abs(pos - target) > 0.0005f) { pos = Mathf.Lerp(pos, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime)); Layout(); }
        }

        void Layout()
        {
            int center = Mathf.Clamp(Mathf.RoundToInt(pos), 0, cards.Count - 1);
            for (int i = 0; i < cards.Count; i++)
            {
                float f = i - pos, a = Mathf.Min(1f, Mathf.Abs(f));
                var c = cards[i];
                c.anchoredPosition = new Vector2(f * Spacing, 0f);
                c.localScale = Vector3.one * Mathf.Lerp(1f, SideScale, a);
                cardGroups[i].alpha = Mathf.Abs(f) > 1.6f ? 0f : Mathf.Lerp(1f, SideAlpha, a);
                cardGroups[i].interactable = i == center && !dragging;   // chỉ bấm được gói ở giữa
                cardGroups[i].blocksRaycasts = Mathf.Abs(f) <= 1.6f;
            }
            // gói giữa vẽ trên cùng
            var order = new List<int>(); for (int i = 0; i < cards.Count; i++) order.Add(i);
            order.Sort((x, y) => Mathf.Abs(y - pos).CompareTo(Mathf.Abs(x - pos)));
            foreach (int i in order) cards[i].SetAsLastSibling();

            if (barThumb != null)
            {
                float w = barTrackW / cards.Count;
                float t = cards.Count > 1 ? Mathf.Clamp01(pos / (cards.Count - 1)) : 0f;
                barThumb.anchoredPosition = new Vector2(Mathf.Lerp(-barTrackW * 0.5f + w * 0.5f, barTrackW * 0.5f - w * 0.5f, t), 0f);
            }
        }

        internal void BeginDrag() { dragging = true; Layout(); }

        internal void Drag(float dxCanvas)
        {
            pos -= dxCanvas / Spacing;
            pos = Mathf.Clamp(pos, -0.35f, cards.Count - 0.65f); // kéo quá đầu/cuối thì dính lại
            Layout();
        }

        internal void EndDrag(float velocityCanvas)
        {
            dragging = false;
            float projected = pos - velocityCanvas * 0.12f / Spacing; // vuốt nhanh thì sang gói kế
            target = Mathf.Clamp(Mathf.Round(projected), 0, cards.Count - 1);
            if (Mathf.Abs(target - Mathf.Round(pos)) > 1f) target = Mathf.Round(pos) + Mathf.Sign(target - pos);
            Layout();
        }

        internal void TapCard(GameObject hit)
        {
            for (int i = 0; i < cards.Count; i++)
                if (hit != null && hit.transform.IsChildOf(cards[i]) && i != Mathf.RoundToInt(target)) { target = i; return; }
        }

        internal float CanvasScale => carousel != null ? carousel.GetComponentInParent<Canvas>().rootCanvas.scaleFactor : 1f;

        /// <summary>Nhận vuốt / chạm trên toàn bộ băng chuyền (sự kiện từ các khung con nổi lên đây).</summary>
        class CarouselInput : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
        {
            public IapShop owner;
            float vel, lastT;

            public void OnBeginDrag(PointerEventData e) { vel = 0f; lastT = Time.unscaledTime; owner.BeginDrag(); }

            public void OnDrag(PointerEventData e)
            {
                float dx = e.delta.x / Mathf.Max(0.01f, owner.CanvasScale);
                float dt = Mathf.Max(0.001f, Time.unscaledTime - lastT); lastT = Time.unscaledTime;
                vel = Mathf.Lerp(vel, dx / dt, 0.35f);
                owner.Drag(dx);
            }

            public void OnEndDrag(PointerEventData e) => owner.EndDrag(Time.unscaledTime - lastT > 0.1f ? 0f : vel);

            public void OnPointerClick(PointerEventData e) { if (!e.dragging) owner.TapCard(e.pointerPressRaycast.gameObject); }
        }

        // ---------- 1 khung gói ----------

        RectTransform BuildOfferWindow(RectTransform parent, Pack p, GameObject root)
        {
            var win = NewWindow(parent, p.title, new Vector2(1100f, 700f), root);

            // Bên trái: hào quang + đế gạch + công trình
            var heroItem = p.hero != null ? FindItem(p.hero) : null;
            var heroSprite = heroItem != null && heroItem.icon != null ? heroItem.icon : S("ic_hammer");
            const float hx = -270f, groundY = -100f;
            // Kích thước công trình theo đúng tỉ lệ ảnh, rộng ~290, cao tối đa 320
            float hw = 290f, hh = heroSprite != null ? hw * heroSprite.rect.height / heroSprite.rect.width : hw;
            if (hh > 320f) { hw *= 320f / hh; hh = 320f; }
            var rays = Img(win, "Rays", ProceduralRays(), new Vector2(hx, groundY + hh * 0.5f + 10f), new Vector2(560f, 560f));
            rays.color = new Color(1f, 0.96f, 0.85f, 0.55f); // hào quang dịu
            rays.raycastTarget = false;
            // Bục hình thoi cùng góc nhìn chéo (isometric) với công trình: tâm mặt bục = tâm ô đất dưới chân nhà
            var iso = IsoPedestal();
            float bw = hw * 1.2f, bh = bw * iso.rect.height / iso.rect.width;
            var ped = Img(win, "Base", iso, Vector2.zero, new Vector2(bw, bh));
            ped.rectTransform.pivot = IsoPedestalTopCenter;
            ped.rectTransform.anchoredPosition = new Vector2(hx, groundY + hw * 0.25f);
            var hero = Img(win, "Hero", heroSprite, Vector2.zero, new Vector2(hw, hh));
            hero.rectTransform.pivot = new Vector2(0.5f, 0f);           // đáy ảnh = chân công trình, đặt trên mặt bục
            hero.rectTransform.anchoredPosition = new Vector2(hx, groundY);

            // Bên phải: "Bạn nhận được"
            var panel = Sliced(win, "Rewards", S("box_balance"), new Vector2(215f, 45f), new Vector2(520f, 400f));
            // 08/12: lề trong đều 34 mỗi bên — tiêu đề / hàng thẻ / dòng giá trị không sát viền khung
            const float padX = 34f;
            Label(panel.rectTransform, "Bạn nhận được", UiFont.Body, Brown, TextAnchor.UpperLeft, new Vector2(padX, -20f), new Vector2(520f - padX * 2f, 62f), topLeft: true);
            // thẻ nằm giữa tiêu đề (dưới 82) và dòng giá trị (trên 84): cao tối đa 400 − 82 − 84 − 2×8
            RewardRow(panel.rectTransform, p.rewards, new Vector2(0f, 1f), false, 520f - padX * 2f, 400f - 82f - 84f - 16f);
            var val = new GameObject("Value", typeof(RectTransform)).GetComponent<RectTransform>();
            val.SetParent(panel.rectTransform, false);
            val.anchorMin = val.anchorMax = new Vector2(0f, 0f); val.pivot = new Vector2(0f, 0.5f);
            val.anchoredPosition = new Vector2(padX, 54f); val.sizeDelta = new Vector2(520f - padX * 2f, 52f);
            Label(val, "Giá trị khoảng", UiFont.Caption, Brown, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(250f, 52f), anchorLeft: true);
            Img(val, "Gold", S("ic_gold"), new Vector2(250f, 0f), Size("ic_gold") * 0.45f, anchorLeft: true);
            Label(val, $"{p.valueGold} nén", UiFont.Body, Brown, TextAnchor.MiddleLeft, new Vector2(305f, 0f), new Vector2(180f, 52f), anchorLeft: true);

            if (p.badge == 1)
            {
                var seal = Img(panel.rectTransform, "Seal", S("badge_seal"), new Vector2(232f, 175f), Size("badge_seal") * 0.8f);
                seal.rectTransform.localEulerAngles = new Vector3(0f, 0f, -15f);
                Label(seal.rectTransform, "GẤP 4\nLẦN", UiFont.Badge, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(110f, 80f));
            }
            else if (p.badge == 2)
            {
                var rib = Sliced(panel.rectTransform, "Ribbon", S("badge_ribbon"), new Vector2(190f, 185f), new Vector2(190f, 52f));
                rib.rectTransform.localEulerAngles = new Vector3(0f, 0f, -8f);
                Label(rib.rectTransform, "VĨNH VIỄN", UiFont.Badge, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(190f, 52f));
            }

            // Dưới trái: đồng hồ + ghi chú
            Text timerText = null;
            if (SecondsLeft(p) > 0)
            {
                var pill = Sliced(win, "Timer", S("timer_pill"), new Vector2(-370f, -220f), new Vector2(280f, 60f));
                Img(pill.rectTransform, "Hourglass", S("ic_hourglass"), new Vector2(-106f, 0f), Size("ic_hourglass") * 0.22f);
                timerText = Label(pill.rectTransform, "", UiFont.Caption, Cream, TextAnchor.MiddleLeft, new Vector2(20f, 0f), new Vector2(210f, 56f));
            }
            else if (p.id == "ThoXay")
            {
                string note = hud != null && hud.builders <= 0 ? $"Cả {hud.maxBuilders} thợ đang bận — thêm thợ để xây nhiều công trình cùng lúc"
                                                                : "Thêm thợ để xây nhiều công trình cùng lúc";
                UiFont.Fit(Label(win, note, UiFont.Caption, Brown, TextAnchor.MiddleLeft, new Vector2(-505f, -200f), new Vector2(700f, 110f), pivotLeft: true), UiFont.Caption, UiFont.MinReadable);
            }
            Label(win, "Chỉ mua được 1 lần", UiFont.Caption, Muted, TextAnchor.MiddleLeft, new Vector2(-505f, -285f), new Vector2(420f, 52f), pivotLeft: true);

            // Dưới phải: nút giá (giá thật từ store nếu đã tải được)
            string price = IapStore.LocalizedPrice(p.productId) ?? p.price;
            var btn = PillButton(win, "btn_red", price, new Vector2(370f, -232f), new Vector2(300f, 96f), UiFont.Button);
            btn.onClick.AddListener(() => OnBuyPressed(p, btn));

            if (timerText != null) StartCoroutine(Countdown(root, p, timerText));
            return win;
        }

        IEnumerator Countdown(GameObject root, Pack p, Text t)
        {
            while (root != null && t != null)
            {
                long s = SecondsLeft(p);
                t.text = $"Còn {s / 3600}:{s / 60 % 60:00}:{s % 60:00}";
                if (s == 0) yield break;
                yield return new WaitForSecondsRealtime(0.25f);
            }
        }

        // =====================================================================
        // Popup "Nhận thưởng!"
        // =====================================================================

        /// <summary>
        /// Bấm giá gói → popup "Đăng nhập tài khoản" (chốt 08/12: mỗi lần bấm mua, 2 nút Huỷ / Đăng nhập).
        /// "Đăng nhập" mở bảng thanh toán của Google Play / App Store (cửa hàng tự hỏi tài khoản); chỉ khi cửa hàng
        /// báo thanh toán xong mới trao gói. Popup chỉ có chữ + nút, không có ô nhập tài khoản / mật khẩu.
        /// Bản Web / PC (không có cửa hàng): popup báo chỉ mua được trên điện thoại.
        /// done(lỗi): "" = không mua (Huỷ / đóng), null = thành công, còn lại = thông báo lỗi.
        /// </summary>
        void BuyWithLogin(string productId, Action<string> done)
        {
            bool store = IapStore.UseRealStore;
            var root = NewRoot(out var rt);
            var win = NewWindow(rt, store ? "Đăng nhập tài khoản" : "Chỉ mua trên điện thoại", new Vector2(900f, 600f), root);
            string account = Application.platform == RuntimePlatform.IPhonePlayer ? "Apple ID" : "tài khoản Google Play";
            string text = store
                ? $"Hãy đăng nhập {account} để thanh toán gói này.\nChỉ khi thanh toán thành công bạn mới nhận được gói."
                : IapStore.NoStoreMessage + ".";
            UiFont.Fit(Label(win, text, UiFont.Body, Brown, TextAnchor.MiddleCenter, new Vector2(0f, 30f), new Vector2(780f, 240f)),
                       UiFont.Body, UiFont.Caption);

            bool buying = false;
            root.AddComponent<DestroyHook>().onDestroy = () => { if (!buying) done?.Invoke(""); }; // Huỷ / X / chạm ra ngoài

            if (!store)
            {
                var ok = PillButton(win, "btn_red", "Đã hiểu", new Vector2(0f, -190f), new Vector2(300f, 96f), UiFont.Button);
                ok.onClick.AddListener(() => Close(root, null));
            }
            else
            {
                var cancel = PillButton(win, "btn_cream", "Huỷ", new Vector2(-180f, -190f), new Vector2(300f, 96f), UiFont.Button);
                var ct = cancel.GetComponentInChildren<Text>();
                ct.color = Brown;
                ct.GetComponent<Outline>().enabled = false;
                cancel.onClick.AddListener(() => Close(root, null));

                var login = PillButton(win, "btn_red", "Đăng nhập", new Vector2(180f, -190f), new Vector2(300f, 96f), UiFont.Button);
                login.interactable = !IapStore.TestMode; // chế độ thử: chỉ xem popup, nút Đăng nhập khoá → không mua được
                login.onClick.AddListener(() =>
                {
                    if (buying) return;
                    buying = true;
                    Close(root, () => IapStore.Buy(productId, done)); // đóng popup rồi mới mở bảng thanh toán của cửa hàng
                });
            }
            StartCoroutine(PopIn(root));
        }

        /// <summary>Gọi lại khi popup bị huỷ (đóng bằng nút, X hay chạm ra ngoài).</summary>
        class DestroyHook : MonoBehaviour
        {
            public Action onDestroy;
            void OnDestroy() => onDestroy?.Invoke();
        }

        void ShowSuccess(Pack p) => ShowSuccess(p.rewards);

        void ShowSuccess(Reward[] rewards)
        {
            var root = NewRoot(out var rt);
            AudioManager.PlayReward(); // nhận gói / đổi xu: tiếng nhận thưởng (07/12)
            successPopup = root; // chạm ra ngoài = NHẬN (đóng rồi đặt công trình trong gói)
            var win = NewWindow(rt, "Nhận thưởng!", new Vector2(900f, 600f), root, showClose: false);
            var rays = Img(win, "Rays", ProceduralRays(), new Vector2(0f, 40f), new Vector2(620f, 620f));
            rays.color = new Color(1f, 0.96f, 0.85f, 0.55f);
            rays.raycastTarget = false;
            RewardRow(win, rewards, new Vector2(0f, 40f), true);
            if (StoragePopup.Instance != null && Array.Exists(rewards, x => x.kind == RewardKind.Building))
                UiFont.Fit(Label(win, "Công trình đã được chuyển vào kho lưu trữ", UiFont.Body, Brown, TextAnchor.MiddleCenter, new Vector2(0f, -108f), new Vector2(840f, 62f)), UiFont.Body, UiFont.Caption);
            var btn = PillButton(win, "btn_red", "NHẬN", new Vector2(0f, -190f), new Vector2(300f, 96f), UiFont.Button);
            btn.onClick.AddListener(() => Close(root, PlaceNext));
            StartCoroutine(PopIn(root));
            StartCoroutine(Confetti(win));
        }

        IEnumerator Confetti(RectTransform win)
        {
            var colors = new[] { Hex("#9E2B17"), Hex("#E0A23A"), Hex("#F1CA85"), Hex("#D68836"), Hex("#C0392B") };
            var bits = new List<(RectTransform rt, Vector2 v, float spin)>();
            var rng = new System.Random();
            for (int i = 0; i < 46; i++)
            {
                var im = Img(win, "Confetti", null, new Vector2((float)(rng.NextDouble() * 760 - 380), (float)(rng.NextDouble() * 120 + 180)),
                             new Vector2((float)(rng.NextDouble() * 10 + 8), (float)(rng.NextDouble() * 8 + 6)));
                im.color = colors[rng.Next(colors.Length)];
                im.raycastTarget = false;
                im.rectTransform.SetSiblingIndex(1);
                bits.Add((im.rectTransform, new Vector2((float)(rng.NextDouble() * 120 - 60), -(float)(rng.NextDouble() * 160 + 140)), (float)(rng.NextDouble() * 400 - 200)));
            }
            for (float t = 0f; t < 1.8f && win != null; t += Time.unscaledDeltaTime)
            {
                float dt = Time.unscaledDeltaTime;
                foreach (var b in bits)
                {
                    if (b.rt == null) continue;
                    b.rt.anchoredPosition += b.v * dt;
                    b.rt.localEulerAngles += new Vector3(0f, 0f, b.spin * dt);
                    var g = b.rt.GetComponent<Image>(); var c = g.color; c.a = Mathf.Clamp01(1.8f - t); g.color = c;
                }
                yield return null;
            }
            foreach (var b in bits) if (b.rt != null) Destroy(b.rt.gameObject);
        }

        // =====================================================================
        // Dựng giao diện
        // =====================================================================

        /// <summary>Lớp phủ toàn màn hình (đen 60%), nằm trên mọi lớp HUD.</summary>
        GameObject NewRoot(out RectTransform rt)
        {
            var canvas = hud != null ? hud.GetComponentInParent<Canvas>().rootCanvas : FindFirstObjectByType<Canvas>().rootCanvas;
            var root = new GameObject("IapPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(Canvas), typeof(GraphicRaycaster));
            rt = (RectTransform)root.transform;
            rt.SetParent(canvas.transform, false);
            Stretch(rt);
            // Popup mở sau luôn nằm trên popup cửa hàng đang mở (cùng 4000 thì Unity có thể vẽ cửa hàng đè lên popup Đăng nhập)
            int order = 4000;
            foreach (Transform sib in canvas.transform)
                if (sib != rt && sib.name == "IapPopup" && sib.TryGetComponent<Canvas>(out var other))
                    order = Mathf.Max(order, other.sortingOrder + 1);
            var cv = root.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = Mathf.Min(order, 4099); // dưới Cài đặt / Lên cấp (4100+)
            var dim = Img(rt, "Dim", null, Vector2.zero, Vector2.zero);
            Stretch(dim.rectTransform);
            dim.color = new Color(0.13f, 0.12f, 0.12f, 0.62f); // lớp xám tối trong suốt phía sau popup
            // Chạm ra ngoài khung (lên lớp tối) = đóng popup, không cần bấm X
            var outside = dim.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            var r = root;
            outside.onClick.AddListener(() => Close(r, OnOutsideClose(r)));
            return root;
        }

        /// <summary>Việc cần làm khi đóng bằng cách chạm ra ngoài (popup Nhận thưởng: tiếp tục đặt công trình).</summary>
        Action OnOutsideClose(GameObject root) => root == successPopup ? PlaceNext : (Action)null;
        GameObject successPopup;

        RectTransform NewWindow(RectTransform parent, string title, Vector2 size, GameObject root, bool showClose = true)
        {
            var win = Sliced(parent, "Window", S("frame"), Vector2.zero, size).rectTransform;

            // Dải tiêu đề: 2 đầu mái cong + phần giữa kéo giãn
            float bandW = size.x + 60f, bandH = 108f, y = size.y * 0.5f + 8f;
            Img(win, "TitleMid", S("title_mid"), new Vector2(0f, y), new Vector2(bandW - 150f, bandH));
            Img(win, "TitleLeft", S("title_left"), new Vector2(-bandW * 0.5f + 48f, y + 14f), Size("title_left"));
            Img(win, "TitleRight", S("title_right"), new Vector2(bandW * 0.5f - 48f, y + 14f), Size("title_right"));
            var tt = Label(win, title, UiFont.Title, Cream, TextAnchor.MiddleCenter, new Vector2(0f, y + 4f), new Vector2(bandW - 300f, bandH));
            var o = tt.gameObject.AddComponent<Outline>(); o.effectColor = Brown; o.effectDistance = new Vector2(3f, -3f);
            var sh = tt.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(Brown.r, Brown.g, Brown.b, 0.8f); sh.effectDistance = new Vector2(0f, -5f);

            if (showClose)
            {
                var close = Img(win, "Close", S("close"), new Vector2(bandW * 0.5f - 60f, y + 4f), new Vector2(80f, 85f));
                close.gameObject.AddComponent<Button>().onClick.AddListener(() => Close(root, null));
            }
            return win;
        }

        // maxW / maxH (08/12): vùng tối đa cho cả hàng thẻ (0 = không giới hạn) — gói 3 món thu nhỏ đều cho vừa khung, không tràn viền.
        void RewardRow(RectTransform parent, Reward[] rewards, Vector2 center, bool afterPurchase, float maxW = 0f, float maxH = 0f)
        {
            const float w = 160f, h = 236f;
            float gap = rewards.Length > 1 && maxW > 0f ? 22f : 14f;
            float tw = rewards.Length * w + (rewards.Length - 1) * gap;
            float s = 1f;
            if (maxW > 0f) s = Mathf.Min(s, maxW / tw);
            if (maxH > 0f) s = Mathf.Min(s, maxH / h);
            float step = (w + gap) * s;
            float x0 = center.x - (rewards.Length - 1) * step * 0.5f;
            for (int i = 0; i < rewards.Length; i++)
            {
                var r = rewards[i];
                var card = Sliced(parent, "Card", S("card_item"), new Vector2(x0 + i * step, center.y), new Vector2(w, h));
                card.rectTransform.localScale = new Vector3(s, s, 1f);
                var circle = Img(card.rectTransform, "Circle", ProceduralSprites.Dot, new Vector2(0f, 58f), new Vector2(100f, 100f));
                circle.color = new Color(1f, 0.96f, 0.88f, 0.75f);
                Sprite icon; string amount, name;
                switch (r.kind)
                {
                    case RewardKind.Gold: icon = S("ic_gold"); amount = ShopFormat.Number(r.amount); name = "Nén vàng"; break;
                    case RewardKind.Coin: icon = S("ic_coin"); amount = ShopFormat.Number(r.amount); name = "Tiền đồng"; break;
                    case RewardKind.Builder:
                        icon = S("ic_hammer"); amount = "+1";
                        name = $"Thợ xây\nthứ {(hud != null ? hud.maxBuilders + (afterPurchase ? 0 : 1) : 4)}"; break;
                    default:
                        var it = FindItem(r.item);
                        icon = it != null && it.icon != null ? it.icon : S("ic_house"); amount = "x" + r.amount; name = r.item; break;
                }
                var ic = Img(card.rectTransform, "Icon", icon, new Vector2(0f, 58f), new Vector2(88f, 80f));
                ic.preserveAspect = true;
                // 06/12: chữ to hơn → thẻ cao 230: số (tự co 40 → 28) + tên 2 dòng (tự co 32 → 28)
                var a = Label(card.rectTransform, amount, UiFont.Number, Brown, TextAnchor.MiddleCenter, new Vector2(0f, -6f), new Vector2(w - 6f, 50f));
                UiFont.Fit(a, UiFont.Number, UiFont.MinReadable);
                var ao = a.gameObject.AddComponent<Outline>(); ao.effectColor = Cream; ao.effectDistance = new Vector2(2f, -2f);
                var n = Label(card.rectTransform, name, UiFont.Caption, Brown, TextAnchor.UpperCenter, new Vector2(0f, -76f), new Vector2(w - 10f, 84f));
                n.lineSpacing = 0.85f;
                UiFont.Fit(n, UiFont.Caption, UiFont.MinReadable);
            }
        }

        Button PillButton(RectTransform parent, string sprite, string text, Vector2 pos, Vector2 size, int fontSize)
        {
            var img = Sliced(parent, "Button", S(sprite), pos, size);
            var b = img.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState { pressedSprite = S(sprite + "_pressed"), disabledSprite = S("btn_locked") };
            var t = Label(img.rectTransform, text, fontSize, Cream, TextAnchor.MiddleCenter, new Vector2(0f, 4f), size);
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = Brown; o.effectDistance = new Vector2(2f, -2f);
            return b;
        }

        void Toast(string text)
        {
            var root = NewRoot(out var rt);
            rt.Find("Dim").GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            rt.Find("Dim").GetComponent<Image>().raycastTarget = false;
            var box = Sliced(rt, "Toast", S("timer_pill"), new Vector2(0f, -300f), new Vector2(760f, 80f));
            Label(box.rectTransform, text, UiFont.Caption, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(720f, 76f));
            StartCoroutine(ToastLife(root));
        }

        IEnumerator ToastLife(GameObject root)
        {
            var g = root.GetComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            for (float t = 0f; t < 2.2f && root != null; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Clamp01(Mathf.Min(t / 0.15f, (2.2f - t) / 0.4f)); yield return null; }
            if (root != null) Destroy(root);
        }

        IEnumerator PopIn(GameObject root)
        {
            var g = root.GetComponent<CanvasGroup>();
            var tr = root.transform;
            for (float t = 0f; t < 0.22f && root != null; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.22f;
                g.alpha = k;
                tr.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, 1f - (1f - k) * (1f - k));
                yield return null;
            }
            if (root == null) yield break;
            g.alpha = 1f;
            tr.localScale = Vector3.one;
        }

        void Close(GameObject root, Action then) => StartCoroutine(CloseRoutine(root, then));

        IEnumerator CloseRoutine(GameObject root, Action then)
        {
            if (root == null) { then?.Invoke(); yield break; }
            var g = root.GetComponent<CanvasGroup>();
            g.interactable = false;
            for (float t = 0f; t < 0.15f && root != null; t += Time.unscaledDeltaTime) { g.alpha = 1f - t / 0.15f; yield return null; }
            if (root == carousel) { carousel = null; cards.Clear(); cardGroups.Clear(); }
            if (root != null) Destroy(root);
            then?.Invoke();
        }

        // ---------- tiện ích UI ----------

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static Sprite S(string name)
        {
            if (!cache.TryGetValue(name, out var s) || s == null) cache[name] = s = Resources.Load<Sprite>("IAP/" + name);
            return s;
        }

        static Vector2 Size(string name) { var s = S(name); return s != null ? s.rect.size / K : new Vector2(100f, 100f); }

        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        static Image Img(RectTransform parent, string name, Sprite s, Vector2 pos, Vector2 size, bool anchorLeft = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            if (anchorLeft) { rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0f, 0.5f); }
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

        Text Label(RectTransform parent, string text, int size, Color color, TextAnchor align, Vector2 pos, Vector2 box,
                   bool topLeft = false, bool anchorLeft = false, bool pivotLeft = false)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            if (topLeft) { rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); }
            else if (anchorLeft) { rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0f, 0.5f); }
            else if (pivotLeft) rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = go.GetComponent<Text>();
            t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        // ---------- Bục hình thoi (isometric) bằng gạch, vẽ bằng code ----------

        const int IsoW = 512, IsoA = 248, IsoB = 124, IsoT = 44, IsoPad = 6;   // nửa rộng / nửa cao mặt thoi, độ dày bục
        const int IsoH = IsoB * 2 + IsoT + IsoPad * 2;
        /// <summary>Pivot = tâm mặt trên của bục (để đặt trùng tâm ô đất dưới chân công trình).</summary>
        static readonly Vector2 IsoPedestalTopCenter = new Vector2(0.5f, (IsoH - IsoPad - IsoB) / (float)IsoH);
        static Sprite isoPedestal;

        static Sprite IsoPedestal()
        {
            if (isoPedestal != null) return isoPedestal;
            Color top = Hex("#CF8A63"), topLine = Hex("#B87350"), left = Hex("#B46A45"), right = Hex("#985335"), outline = Hex("#4A2410");
            var tex = new Texture2D(IsoW, IsoH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[IsoW * IsoH];
            float cx = IsoW * 0.5f, cy = IsoH - IsoPad - IsoB; // tâm mặt trên (toạ độ texture, y hướng lên)
            const int SS = 3;                                  // khử răng cưa: 3×3 mẫu mỗi điểm ảnh
            for (int y = 0; y < IsoH; y++)
            for (int x = 0; x < IsoW; x++)
            {
                Color acc = Color.clear;
                for (int sy = 0; sy < SS; sy++)
                for (int sx = 0; sx < SS; sx++)
                {
                    float dx = x + (sx + 0.5f) / SS - cx, dy = y + (sy + 0.5f) / SS - cy;
                    acc += IsoSample(dx, dy, top, topLine, left, right, outline);
                }
                px[y * IsoW + x] = acc / (SS * SS);
            }
            tex.SetPixels(px); tex.Apply(false, true);
            return isoPedestal = Sprite.Create(tex, new Rect(0, 0, IsoW, IsoH), new Vector2(0.5f, 0.5f), 100f);
        }

        static Color IsoSample(float dx, float dy, Color top, Color topLine, Color left, Color right, Color outline)
        {
            const float ol = 4f; // độ dày viền
            float D(float ox, float oy, float grow) => Mathf.Abs(ox) / (IsoA + grow) + Mathf.Abs(oy) / (IsoB + grow * 0.5f);
            // Mặt trên
            float dTop = D(dx, dy, 0f);
            if (dTop <= 1f)
            {
                if (D(dx, dy, -ol) > 1f) return outline;
                // vạch gạch theo 2 trục chéo
                float u = dx / IsoA + dy / IsoB, v = dx / IsoA - dy / IsoB;
                float fu = Mathf.Abs(Mathf.Repeat(u * 3f, 1f) - 0.5f), fv = Mathf.Abs(Mathf.Repeat(v * 3f, 1f) - 0.5f);
                return fu > 0.47f || fv > 0.47f ? topLine : top;
            }
            // Thân bục: mặt thoi kéo xuống IsoT
            float t = Mathf.Clamp(-dy, 0f, IsoT);
            if (D(dx, dy + t, 0f) <= 1f && dy < 0f)
            {
                bool edge = D(dx, dy + t, -ol) > 1f;
                if (edge || Mathf.Abs(dx) < ol * 0.5f) return outline; // viền ngoài + cạnh đứng phía trước
                return dx < 0f ? left : right;
            }
            if (D(dx, dy + t, ol) <= 1f && dy < ol) return outline;   // viền ngoài thân bục
            if (D(dx, dy, ol) <= 1f) return outline;                  // viền ngoài mặt trên
            return Color.clear;
        }

        static Sprite rays;
        static Sprite ProceduralRays()
        {
            if (rays != null) return rays;
            const int size = 256, count = 18;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c, d = Mathf.Sqrt(dx * dx + dy * dy) / c;
                float a = 0f;
                if (d < 1f)
                {
                    float ray = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(Mathf.Atan2(dy, dx) * count * 0.5f)), 8f);
                    a = Mathf.Clamp01(ray * Mathf.Pow(1f - d, 1.3f) + Mathf.Pow(Mathf.Clamp01(1f - d / 0.45f), 2f) * 0.85f);
                }
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            return rays = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    }
}
