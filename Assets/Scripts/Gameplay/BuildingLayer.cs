using System;
using System.Collections.Generic;
using LangCo.Analytics;
using LangCo.Shop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Công trình trên map + chế độ đặt công trình sau khi mua ở Shop.
    /// Đặt: công trình hiện mờ trên map, dưới chân là lưới ô xanh (đặt được) / đỏ (không được).
    /// Kéo công trình để di chuyển (kéo chỗ khác = di map như thường), chạm 1 ô = dời công trình tới đó.
    /// Nút Xoay = lật hướng (ảnh lật gương, chân móng đổi chiều). V = xây (trừ tiền), X = huỷ.
    /// Luật: trong khu đất, không đè công trình khác; Thương mại phải nằm trọn trên ô đường rơm / ô đất,
    /// các loại khác không được đè lên đường.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public partial class BuildingLayer : MonoBehaviour
    {
        public RoadLayer roads;
        public PlaceBar bar;
        public GameHud hud;
        [Tooltip("Sprite-Unlit-Default (không cần đèn 2D)")]
        public Material spriteMaterial;

        [Tooltip("Ảnh trong Assets/Art/Buildings được xuất theo tỉ lệ: bao nhiêu pixel = bề ngang 1 ô")]
        public float artPixelsPerCell = 320f;
        [Tooltip("Phóng to chung mọi công trình Dân cư + Cộng đồng trên map (nhân thêm với Map Scale riêng của từng nhà). " +
                 "1 = ảnh rộng đúng chân móng; >1 nhà cao lên, đáy vẫn chạm góc dưới chân móng. Không đổi số ô chiếm.")]
        [Range(1f, 1.5f)] public float residentialScale = 1.2f;
        [Tooltip("Tên loại đường mà công trình Thương mại và Trang trí được đặt lên (theo RoadLayer.styles)")]
        public string[] commerceGround = { "rom", "dat" };
        [Tooltip("Trừ xu / nén vàng khi đặt xong")]
        public bool chargeMoney = true;

        [Header("Lúc đang đặt")]
        [Tooltip("Hiện lưới ô xanh/đỏ dưới chân khi đặt công trình (người chơi tắt 02/12; vẫn có hình ngả đỏ + lý do khi đặt sai)")]
        public bool showPlacementGrid = false;
        public Color okColor = new Color(0.298f, 0.82f, 0.216f, 0.7f);   // #4CD137 — ô đặt được
        public Color badColor = new Color(0.91f, 0.255f, 0.094f, 0.7f); // #E84118 — ô không đặt được
        public Color ghostTint = new Color(1f, 1f, 1f, 0.85f);
        public Color ghostBadTint = new Color(1f, 0.6f, 0.55f, 0.85f);
        public int ghostSortingOrder = 30000;

        [Header("Thời gian xây")]
        [Tooltip("Khung thời gian (\"54 giây\") hiện trên công trình đang xây — bản mẫu, tắt sẵn trong Canvas")]
        public RectTransform timerTemplate;
        [Tooltip("Khoảng cách từ nóc công trình tới đáy khung thời gian (đơn vị canvas)")]
        public float timerGap = 8f;
        [Tooltip("Mỗi công trình đang xây giữ 1 thợ xây (thanh 3/3 trên HUD); hết thợ thì không xây thêm được")]
        public bool useBuilders = true;
        [Tooltip("Shader LangCo/BuildingGray: công trình đang xây / nâng cấp chuyển xám")]
        public Shader constructionShader;
        [Range(0f, 1f)] public float constructionGray = 0.85f;
        [Tooltip("Độ trong của công trình đang xây (1 = rõ hẳn)")]
        [Range(0.2f, 1f)] public float constructionAlpha = 0.6f;
        Material constructionMaterial;

        [Header("Chỉ số làng + lợi nhuận")]
        [Tooltip("Độ hài lòng gốc lúc vào game (chưa có công trình)")]
        public int baseHappiness = 100;
        [Tooltip("true = hết chu kỳ tự cộng thẳng vào xu (không cần chạm). false = hiện bong bóng xu, chạm để thu")]
        public bool autoCollectProfit = false;

        [Header("Cư dân / nhân viên đến (+1 bay lên)")]
        [Tooltip("Mẫu icon + \"+1\" (tắt sẵn trong Canvas)")]
        public RectTransform gainTemplate;
        public Sprite residentIcon, workerIcon;
        [Tooltip("Mỗi bao nhiêu giây thêm 1 người vào 1 công trình")]
        public float gainInterval = 0.8f;
        [Tooltip("Thời gian icon bay lên rồi mờ đi (giây)")]
        public float gainDuration = 1.1f;
        [Tooltip("Icon bay lên cao bao nhiêu (đơn vị canvas)")]
        public float gainRise = 70f;

        [Header("Lớn dần + thu hoạch (Ruộng)")]
        [Tooltip("Bong bóng xu (thu lợi nhuận) hiện trên công trình thương mại / ruộng chín — bản mẫu, tắt sẵn trong Canvas")]
        public RectTransform harvestTemplate;
        [Tooltip("Icon xu bay lên khi thu hoạch")]
        public Sprite coinIcon;
        [Tooltip("Thời gian ảnh giai đoạn mới hiện dần đè lên ảnh cũ (giây)")]
        public float growthFade = 1.5f;

        [Header("Nâng cấp")]
        [Tooltip("Popup hiện khi chạm vào công trình đã xây")]
        public UpgradePopup upgradePopup;

        /// <summary>Vừa đặt 1 công trình (đã trừ tiền, bắt đầu xây).</summary>
        public event Action<ShopItem> Built;
        /// <summary>Công trình xây xong (hết thời gian xây).</summary>
        public event Action<ShopItem> Finished;
        /// <summary>Nâng cấp xong: (công trình, cấp mới).</summary>
        public event Action<ShopItem, int> Upgraded;
        /// <summary>Bấm nâng cấp (đã trừ tiền).</summary>
        public event Action<ShopItem> UpgradeStarted;
        /// <summary>Thu lợi nhuận: (công trình, số xu).</summary>
        public event Action<ShopItem, long> Collected;
        /// <summary>Thêm 1 cư dân / nhân viên.</summary>
        public event Action<ShopItem> PeopleGained;
        /// <summary>Tăng tốc xây xong ngay.</summary>
        public event Action SpedUp;

        class Building
        {
            public ShopItem item;
            public int a, b;
            public bool flipped;
            public int level = 1;
            public bool built;              // đã xây xong (tính vào chỉ số làng, có lợi nhuận)
            public int occupants;           // cư dân đã đến (Dân cư) / nhân viên đã đến (Thương mại)
            public float nextGainTime;      // lúc có thêm 1 người
            public int stage;               // giai đoạn lớn dần (Ruộng: 0 gieo mạ .. 3 lúa chín)
            public DateTime nextStageUtc;
            public SpriteRenderer fade;     // ảnh giai đoạn mới đang hiện dần lên trên
            public float fadeT;
            public bool harvestReady;       // lúa chín, chờ thu
            public RectTransform harvestUI;
            public DateTime nextProfitUtc;  // lượt lợi nhuận tiếp theo (Thương mại)
            public SpriteRenderer renderer;
            public bool constructing;
            public bool holdsBuilder;
            public bool noXp;               // công trình thưởng: xây xong không cộng XP
            public float flashUntil;        // đang hiện chữ báo trên đồng hồ
            public int upgradeTo; // > 0: đang nâng lên cấp này
            public DateTime doneAtUtc;
            public RectTransform timer;
            public Text timerText;
            public RectTransform timerFill;                 // phần xanh vơi dần trong khung thời gian (BuildingLayer.TimerBar.cs)
            public RectTransform growthTimer, growthFill;   // Ruộng: khung đếm ngược tới lúc lúa chín
            public Text growthTimerText;
            public SpriteRenderer vendor;   // người bán ở sạp (BuildingLayer.Vendor.cs)
            public Transform vendorBody;
            public float vendorPhase;
            public Sprite vendorEyesOpen, vendorEyesClosed; // chớp mắt
            public float vendorNextBlink;
            public Vector2Int Size => flipped ? new Vector2Int(item.footprint.y, item.footprint.x) : item.footprint;
        }

        // Di chuyển công trình đã xây: ghost chính là công trình đó, nhớ chỗ cũ để huỷ
        bool moving;
        int moveFromA, moveFromB;
        bool moveFromFlipped;
        Building selected;
        float demolishArmedUntil;

        readonly List<Building> buildings = new List<Building>();
        readonly Dictionary<int, Building> occupied = new Dictionary<int, Building>();

        Building ghost;
        bool ghostPaidWithGold;
        Mesh gridMesh;
        MeshRenderer gridRenderer;
        readonly List<Vector3> gridVerts = new List<Vector3>();
        readonly List<Color> gridColors = new List<Color>();
        readonly List<int> gridTris = new List<int>();

        MapCameraController camCtrl;
        bool pressOnMap, dragging, moved;
        Vector2 pressPos;
        int grabA, grabB;
        readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

        public bool IsPlacing => ghost != null;

        static int Key(int a, int b) => (a + 1000) * 4096 + (b + 1000);

        void Awake()
        {
            if (spriteMaterial == null) spriteMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            if (constructionShader == null) constructionShader = Shader.Find("LangCo/BuildingGray");
            if (constructionShader != null)
            {
                constructionMaterial = new Material(constructionShader) { name = "BuildingUnderConstruction" };
                constructionMaterial.SetFloat("_Gray", constructionGray);
            }
            if (roads != null) roads.cellLocked = (a, b) => occupied.ContainsKey(Key(a, b));
            if (roads != null) roads.cellRule = (a, b, type) =>
                occupied.TryGetValue(Key(a, b), out var o) && o.item != null && IsDecor(o.item) && !CommerceGround(type)
                    ? "Dưới cây / đồ trang trí chỉ được là nền đất hoặc nền rơm" : null;
            if (roads != null) roads.padAreas = PadAreas; // lót ô đường dưới chân công trình (hở đất do ảnh nghiêng dốc hơn ô)
            if (bar != null)
            {
                bar.RotatePressed += Rotate;
                bar.ConfirmPressed += Confirm;
                bar.CancelPressed += Cancel;
            }
            if (upgradePopup != null)
            {
                upgradePopup.UpgradePressed += Upgrade;
                upgradePopup.MovePressed += MoveSelected;
                upgradePopup.DemolishPressed += DemolishSelected;
                upgradePopup.StorePressed += StoreSelected;
                upgradePopup.Closed += () => selected = null;
            }

            var g = new GameObject("PlacementGrid");
            g.transform.SetParent(transform, false);
            gridMesh = new Mesh { name = "PlacementGrid" };
            gridMesh.MarkDynamic();
            g.AddComponent<MeshFilter>().sharedMesh = gridMesh;
            gridRenderer = g.AddComponent<MeshRenderer>();
            // Shader riêng chỉ tô màu theo đỉnh: shader sprite trên MeshRenderer có thể ra trong suốt (lưới lúc có lúc không)
            var gridShader = Resources.Load<Shader>("Shaders/LangCoVertexColor");
            gridRenderer.sharedMaterial = gridShader != null ? new Material(gridShader) { name = "PlacementGrid" } : spriteMaterial;
            gridRenderer.sortingOrder = ghostSortingOrder + 1; // ĐÈ lên công trình đang đặt (02/12: nhà to che mất lưới)
            gridRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gridRenderer.receiveShadows = false;
            gridRenderer.enabled = false;
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        // ---------- Đặt công trình ----------

        /// <summary>Bắt đầu đặt công trình vừa mua. paidWithGold = mua bằng nén vàng (nút vàng).</summary>
        public bool BeginPlacement(ShopItem item, bool paidWithGold)
        {
            if (item == null || roads == null) return false;
            if (item.mapSprite == null)
            {
                Debug.LogWarning($"[Công trình] {item.displayName} chưa có ảnh trên map (Assets/Art/Buildings) — chưa đặt được");
                return false;
            }
            if (ghost != null) DestroyGhost();

            ghost = new Building { item = item };
            ghostPaidWithGold = paidWithGold;
            ghostFree = false;
            freePlaced = null;
            ghostRestoreLevel = 0;
            ghost.renderer = NewRenderer(item);
            ghost.renderer.sortingOrder = ghostSortingOrder;

            // Đặt giữa màn hình
            var size = ghost.Size;
            var cam = Camera.main;
            int ca = 0, cb = 0;
            if (cam != null) roads.CellAt(cam.transform.position, out ca, out cb);
            // giữa màn hình là khu chưa mở -> đưa công trình về ô đất đã mở gần nhất
            if (!roads.IsLand(ca, cb) && roads.NearestLand(ca, cb, out int la, out int lb)) { ca = la; cb = lb; }
            ghost.a = ca - (size.x - 1) / 2;
            ghost.b = cb - (size.y - 1) / 2;

            gridRenderer.enabled = showPlacementGrid;
            RefreshGhost();
            if (bar != null) bar.Open(item, paidWithGold);
            Debug.Log($"[Công trình] Đặt {item.displayName} ({item.footprint.x}x{item.footprint.y} ô)");
            return true;
        }

        public void Rotate()
        {
            if (ghost == null) return;
            // xoay quanh tâm chân móng
            var before = ghost.Size;
            ghost.flipped = !ghost.flipped;
            var after = ghost.Size;
            ghost.a += (before.x - after.x) / 2;
            ghost.b += (before.y - after.y) / 2;
            RefreshGhost();
        }

        public void Cancel()
        {
            if (ghost == null) return;
            if (moving)
            {
                // trả công trình về chỗ cũ
                var b = ghost;
                b.a = moveFromA; b.b = moveFromB; b.flipped = moveFromFlipped;
                EndMove(b);
                Debug.Log($"[Công trình] Huỷ di chuyển {b.item.displayName}");
                return;
            }
            Debug.Log($"[Công trình] Huỷ đặt {ghost.item.displayName}");
            freePlaced = null; // công trình lấy từ Kho: huỷ thì vẫn nằm trong kho
            DestroyGhost();
            if (bar != null) bar.Close();
        }

        public void Confirm()
        {
            if (ghost == null) return;
            string why = Problem(ghost);
            if (why != null) { Warn(why); return; }
            if (moving)
            {
                var mb = ghost;
                EndMove(mb);
                Tracking.MoveObject(mb.item.id);
                Debug.Log($"[Công trình] Di chuyển {mb.item.displayName} tới ô ({mb.a},{mb.b})");
                return;
            }

            var item = ghost.item;
            int restoreLevel = ghostFree ? ghostRestoreLevel : 0; // > 0: công trình đã xây, lấy lại từ Kho
            bool needsBuilder = useBuilders && hud != null && item.buildSeconds > 0 && restoreLevel == 0;
            if (needsBuilder && hud.builders <= 0) { Warn("Không còn thợ xây rảnh"); return; }
            bool tutorialGift = tutorialFreeNext && !ghostFree; // hướng dẫn: căn đầu tiên miễn phí, không trừ lượt
            tutorialFreeNext = false;
            // Firebase: ghi lại cách trả tiền để gửi build_object sau khi đặt xong
            string trkCurrency = "";
            long trkPrice = 0;
            int trkQuotaLeft = -1;
            string trkSource = restoreLevel > 0 ? TrkSource.Storage : ghostFree ? TrkSource.Reward : tutorialGift ? "tutorial" : TrkSource.Buy;
            if (chargeMoney && hud != null && !ghostFree && !tutorialGift)
            {
                if (ghostPaidWithGold)
                {
                    int cost = ShopRules.GoldCost(item); // nhà vàng / nhà thường hết lượt (cột K) / mua ngay
                    if (hud.gold < cost) { Warn("Không đủ nén vàng"); IapShop.Instance?.ShowNotEnoughGold(cost); return; }
                    string reason = item.PaidWithGold ? TrkReason.BuildGoldBuilding
                                  : ShopRules.UsesQuotaGold(item) ? TrkReason.HouseAfterQuota : TrkReason.BuildInstant;
                    hud.SetGold(hud.gold - cost);
                    trkCurrency = TrkCurrency.Gold; trkPrice = cost;
                    Tracking.Spend(TrkCurrency.Gold, cost, reason, item.id, hud.gold);
                }
                else
                {
                    if (hud.coins < item.price) { Warn("Không đủ xu"); IapShop.Instance?.ShowNotEnoughCoin(item.price); return; }
                    hud.SetCoins(hud.coins - item.price);
                    trkCurrency = TrkCurrency.Coin; trkPrice = item.price;
                    Tracking.Spend(TrkCurrency.Coin, item.price, TrkReason.Build, item.id, hud.coins);
                    // nhà dân cư thường mua bằng tiền đồng trừ 1 lượt của level (nhà vàng / thưởng không trừ)
                    if (item.category == ShopCategory.DanCu && !item.PaidWithGold) { hud.UseHouseQuota(); trkQuotaLeft = hud.HousesLeft; }
                }
            }

            var b = ghost;
            b.noXp = ghostFree; // công trình thưởng (đổi xẻng): không XP
            var placedCb = ghostFree ? freePlaced : null;
            freePlaced = null;
            ghost = null;
            gridRenderer.enabled = false;
            b.renderer.color = Color.white;
            b.renderer.sortingOrder = SortingOrder(b);
            b.renderer.gameObject.name = $"{item.id} ({b.a},{b.b})";
            Occupy(b);
            buildings.Add(b);
            if (bar != null) bar.Close();
            Tracking.Build(item.id, TrkGame.Category(item.category), trkCurrency, trkPrice, b.noXp ? 0 : item.xp, trkSource, "", trkQuotaLeft);
            Debug.Log($"[Công trình] Đặt {item.displayName} tại ô ({b.a},{b.b}){(b.flipped ? " (đã xoay)" : "")}, " +
                      (item.buildSeconds > 0 ? $"xây trong {ShopFormat.Duration(item.buildSeconds, false)}" : "xong ngay"));
            if (restoreLevel > 0)
            {
                // Lấy lại từ Kho: giữ cấp cũ, xong ngay; không XP, không tính lại nhiệm vụ "xây" (chống cất ra cất vào để cày)
                b.level = Mathf.Clamp(restoreLevel, 1, item.MaxLevel);
                placedCb?.Invoke();
                Finish(b);
                return;
            }
            Built?.Invoke(item);
            placedCb?.Invoke();

            if (item.buildSeconds > 0) StartTimer(b, item.buildSeconds, needsBuilder);
            else Finish(b);
        }

        void Occupy(Building b)
        {
            var size = b.Size;
            for (int i = 0; i < size.x; i++)
                for (int j = 0; j < size.y; j++)
                    occupied[Key(b.a + i, b.b + j)] = b;
            if (roads != null) roads.RefreshPads(); // sân lót dưới chân công trình
            decorOrderDirty = true;
        }

        bool decorOrderDirty;

        /// <summary>Đặt lại lớp vẽ của mọi cây / đồ trang trí đã đặt (xem DecorOrder).</summary>
        void RefreshDecorOrder()
        {
            decorOrderDirty = false;
            foreach (var t in buildings)
                if (t != ghost && t.renderer != null && IsDecor(t.item)) t.renderer.sortingOrder = DecorOrder(t);
        }

        /// <summary>
        /// Lớp vẽ của cây / đồ trang trí (06/12). Nhà Dân cư / Cộng đồng phóng to (Map Scale > 1) nên ảnh tràn ra ô bên cạnh:
        /// xếp lớp theo tâm chân móng thì cây ở ô PHÍA SAU nhưng chéo cạnh hông nhà bị vẽ đè lên nhà.
        /// Luật: cây nằm phía sau công trình theo ít nhất 1 trục lưới (hết hẳn về phía -a hoặc -b) và gốc nằm trong bề ngang ảnh
        /// công trình đó → cây luôn vẽ SAU công trình (nhà luôn đứng trước). Ô mà rễ cây rơi vào hình công trình thì không cho đặt
        /// (xem RootsOnBuilding) nên rễ luôn chạm đất.
        /// </summary>
        int DecorOrder(Building t)
        {
            int order = SortingOrder(t);
            var ts = t.Size;
            float baseX = t.renderer.transform.position.x;
            var tb = t.renderer.bounds;
            foreach (var o in buildings)
            {
                if (o == t || o == ghost || o.renderer == null || IsDecor(o.item)) continue;
                var ob = o.renderer.bounds;
                if (!ob.Intersects(tb)) continue;
                bool behind = (t.a + ts.x <= o.a || t.b + ts.y <= o.b) && baseX >= ob.min.x && baseX <= ob.max.x;
                if (behind) order = Mathf.Min(order, o.renderer.sortingOrder - 1);
            }
            return order;
        }

        void Vacate(Building b)
        {
            var size = b.Size;
            for (int i = 0; i < size.x; i++)
                for (int j = 0; j < size.y; j++)
                {
                    int k = Key(b.a + i, b.b + j);
                    if (occupied.TryGetValue(k, out var o) && o == b) occupied.Remove(k);
                }
            if (roads != null) roads.RefreshPads();
            decorOrderDirty = true;
        }

        /// <summary>Chân móng các công trình đang đứng trên map (không tính cái đang cầm đặt / di chuyển) — RoadLayer lót đường dưới đó.</summary>
        IEnumerable<RectInt> PadAreas()
        {
            foreach (var b in buildings)
            {
                if (b == ghost || b.renderer == null) continue;
                if (b.item.category == ShopCategory.TrangTri) continue; // cây / đồ trang trí đứng thẳng trên đất, không lót
                var s = b.Size;
                yield return new RectInt(b.a, b.b, s.x, s.y);
            }
        }

        // ---------- Nâng cấp / di chuyển / phá dỡ (popup nâng cấp) ----------

        RectTransform floatLabel;
        Coroutine floatLabelFx;

        /// <summary>Dòng chữ nổi trên công trình (vd "Công trình đang xây"), bay lên nhẹ rồi mờ đi.</summary>
        void FloatLabel(Building b, string text)
        {
            if (timerTemplate == null) return;
            if (floatLabel == null)
            {
                var go = new GameObject("FloatLabel", typeof(RectTransform), typeof(Text), typeof(Outline), typeof(CanvasGroup));
                floatLabel = (RectTransform)go.transform;
                floatLabel.SetParent(timerTemplate.parent, false);
                floatLabel.pivot = new Vector2(0.5f, 0f);
                floatLabel.sizeDelta = new Vector2(600f, 60f);
                var t = go.GetComponent<Text>();
                var src = timerTemplate.GetComponentInChildren<Text>(true);
                t.font = src != null ? src.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                t.fontSize = 34; t.alignment = TextAnchor.MiddleCenter; t.color = new Color32(0xFF, 0xF3, 0xDC, 0xFF);
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.raycastTarget = false;
                var o = go.GetComponent<Outline>(); o.effectColor = new Color32(0x3E, 0x1E, 0x0E, 0xFF); o.effectDistance = new Vector2(2.5f, -2.5f);
                go.GetComponent<CanvasGroup>().blocksRaycasts = false;
            }
            floatLabel.SetAsLastSibling();
            floatLabel.GetComponent<Text>().text = text;
            if (floatLabelFx != null) StopCoroutine(floatLabelFx);
            floatLabelFx = StartCoroutine(FloatLabelRoutine(b));
        }

        System.Collections.IEnumerator FloatLabelRoutine(Building b)
        {
            var g = floatLabel.GetComponent<CanvasGroup>();
            floatLabel.gameObject.SetActive(true);
            const float dur = 1.6f;
            for (float t = 0f; t < dur && b.renderer != null; t += Time.unscaledDeltaTime)
            {
                // bám trên khung thời gian của công trình (cao hơn khung ~1 dòng), bay lên dần
                PlaceAbove(b, floatLabel, timerGap + 110f + t * 40f);
                g.alpha = t < 0.15f ? t / 0.15f : t > dur - 0.5f ? (dur - t) / 0.5f : 1f;
                yield return null;
            }
            floatLabel.gameObject.SetActive(false);
            floatLabelFx = null;
        }

        void OpenPopup(Building b)
        {
            if (upgradePopup == null) return;
            // Đang xây / nâng cấp: không mở popup, chỉ hiện dòng chữ trên công trình rồi mờ đi (chốt 02/12)
            if (b.constructing) { FloatLabel(b, "Công trình đang xây"); return; } // cả xây mới lẫn nâng cấp
            selected = b;
            demolishArmedUntil = 0f;
            UpgradePopup.priceFactor = UpgradeFactor(b); // lời nhờ "Nâng cấp": giảm giá
            upgradePopup.Show(b.item, b.level, b.constructing, b.occupants);
            upgradePopup.SetProfitTimer(ProfitTimer(b));
        }

        /// <summary>Chữ đếm ngược tới lần có lợi nhuận kế tiếp (chỉ Thương mại đã xây, không tính Ruộng).</summary>
        Func<string> ProfitTimer(Building b)
        {
            if (b == null || !b.built || b.constructing || b.item.category != ShopCategory.ThuongMai || HasGrowth(b)) return null;
            return () =>
            {
                if (b.harvestReady) return "Đã có, chạm để thu";
                int left = (int)Math.Ceiling((b.nextProfitUtc - DateTime.UtcNow).TotalSeconds);
                return ShopFormat.Duration(Math.Max(0, left), true);
            };
        }

        void Upgrade(bool instant)
        {
            var b = selected;
            if (b == null || b.constructing || b.level >= b.item.MaxLevel) return;
            long cost = (long)Math.Round(b.item.Level(b.level + 1).cost * (double)UpgradeFactor(b)); // lời nhờ "Nâng cấp": giảm 20%
            if (instant) return; // Excel chưa có giá nâng cấp ngay bằng nén vàng (nút vàng đang ẩn)
            bool needsBuilder = useBuilders && hud != null;
            if (needsBuilder && hud.builders <= 0) { upgradePopup.Flash("Không còn thợ xây rảnh"); return; }
            if (chargeMoney && hud != null)
            {
                if (hud.coins < cost) { upgradePopup.Flash("Không đủ xu"); IapShop.Instance?.ShowNotEnoughCoin(cost); return; }
                hud.SetCoins(hud.coins - cost);
                Tracking.Spend(TrkCurrency.Coin, cost, TrkReason.Upgrade, b.item.id, hud.coins);
            }
            Tracking.Upgrade(b.item.id, TrkGame.Category(b.item.category), b.level, b.level + 1, TrkCurrency.Coin, cost, UpgradeFactor(b) < 0.999f);
            b.upgradeTo = b.level + 1;
            UpgradeStarted?.Invoke(b.item);
            int seconds = ShopRules.UpgradeSeconds(cost);
            Debug.Log($"[Công trình] Nâng cấp {b.item.displayName} lên cấp {b.upgradeTo} ({ShopFormat.Number(cost)} xu, {ShopFormat.Duration(seconds, false)})");
            upgradePopup.Close();
            StartTimer(b, seconds, needsBuilder);
        }

        void MoveSelected()
        {
            var b = selected;
            if (b == null || b.constructing || ghost != null) return;
            upgradePopup.Close();
            moving = true;
            moveFromA = b.a; moveFromB = b.b; moveFromFlipped = b.flipped;
            Vacate(b);
            ghost = b;
            b.renderer.sortingOrder = ghostSortingOrder;
            gridRenderer.enabled = showPlacementGrid;
            RefreshGhost();
            if (bar != null) bar.Open(b.item, false, true);
        }

        void EndMove(Building b)
        {
            ghost = null;
            moving = false;
            dragging = false;
            if (camCtrl != null) camCtrl.paintMode = false;
            gridRenderer.enabled = false;
            Layout(b);
            b.renderer.color = Color.white;
            b.renderer.sortingOrder = SortingOrder(b);
            b.renderer.gameObject.name = $"{b.item.id} ({b.a},{b.b})";
            Occupy(b);
            if (bar != null) bar.Close();
        }

        // Nút bom: xoá luôn công trình đang chọn (người dùng 02/12: không cần bấm 2 lần), không hoàn tiền
        void DemolishSelected()
        {
            var b = selected;
            if (b == null) return;
            upgradePopup.Close();
            RemoveFromMap(b);
            Debug.Log($"[Công trình] Phá dỡ {b.item.displayName} (không hoàn tiền)");
        }

        // Nút Cất vào kho: công trình (giữ cấp) bay vào nút Kho, nằm trong Kho lưu trữ chờ đặt lại
        void StoreSelected()
        {
            var b = selected;
            if (b == null) return;
            var storage = StoragePopup.Instance;
            if (storage == null) { upgradePopup.Flash("Kho chưa mở"); return; }
            if (b.constructing || !b.built) { upgradePopup.Flash("Công trình đang xây"); return; }
            upgradePopup.Close();
            var sprite = b.renderer != null ? b.renderer.sprite : b.item.icon;
            Vector3 from = b.renderer != null ? b.renderer.bounds.center : Vector3.zero;
            float screenH = 0f;
            var cam = Camera.main;
            if (cam != null && b.renderer != null)
                screenH = Mathf.Abs(cam.WorldToScreenPoint(b.renderer.bounds.max).y - cam.WorldToScreenPoint(b.renderer.bounds.min).y);
            storage.AddStored(b.item, b.level);   // vào kho ngay (an toàn khi tắt game giữa chừng)
            Tracking.StoreObject(b.item.id);
            storage.FlyIn(sprite, from, screenH);  // hiệu ứng bay vào nút Kho
            RemoveFromMap(b);
            Debug.Log($"[Công trình] Cất {b.item.displayName} (cấp {b.level}) vào kho");
        }

        void RemoveFromMap(Building b)
        {
            if (b.constructing) ReleaseTimer(b);
            if (b.harvestUI != null) Destroy(b.harvestUI.gameObject);
            DestroyGrowthTimer(b);
            Vacate(b);
            buildings.Remove(b);
            if (selected == b) selected = null;
            Destroy(b.renderer.gameObject);
            RecalcStats();
        }

        // ---------- Đang xây / đang nâng cấp ----------

        void StartTimer(Building b, int seconds, bool holdBuilder)
        {
            b.constructing = true;
            b.holdsBuilder = holdBuilder;
            b.doneAtUtc = DateTime.UtcNow.AddSeconds(seconds);
            if (holdBuilder) hud.SetBuilders(hud.builders - 1, hud.maxBuilders);
            ShowTimer(b);
        }

        /// <summary>Hình đang xây (xám + mờ) + khung đếm ngược. Dùng khi bắt đầu xây và khi nạp lại game.</summary>
        void ShowTimer(Building b)
        {
            // Đang xây: xám + mờ (không có shader xám thì tô xám bằng màu)
            if (constructionMaterial != null)
            {
                b.renderer.sharedMaterial = constructionMaterial;
                b.renderer.color = new Color(1f, 1f, 1f, constructionAlpha);
            }
            else b.renderer.color = new Color(0.65f, 0.65f, 0.65f, constructionAlpha);
            if (timerTemplate != null)
            {
                b.timer = Instantiate(timerTemplate, timerTemplate.parent);
                // Instantiate xếp bản sao xuống cuối (vẽ đè lên shop/popup) -> đặt ngay sau bản mẫu,
                // tức là dưới mọi HUD, shop, popup.
                b.timer.SetSiblingIndex(timerTemplate.GetSiblingIndex() + 1);
                b.timer.name = "BuildTimer_" + b.item.id;
                b.timer.gameObject.SetActive(true);
                var tb = b.timer.GetComponent<Button>();
                if (tb != null) { var bb = b; tb.onClick.AddListener(() => SpeedUp(bb)); } // chạm đồng hồ = tăng tốc
                b.timerText = b.timer.GetComponentInChildren<Text>();
                b.timerFill = AddTimerFill(b.timer);
            }
            UpdateConstruction(b);
        }

        /// <summary>Bỏ khung thời gian + trả thợ xây.</summary>
        void ReleaseTimer(Building b)
        {
            b.constructing = false;
            if (b.timer != null) Destroy(b.timer.gameObject);
            b.timer = null;
            b.timerText = null;
            b.timerFill = null;
            if (b.holdsBuilder && hud != null) hud.SetBuilders(Mathf.Min(hud.maxBuilders, hud.builders + 1), hud.maxBuilders);
            b.holdsBuilder = false;
            if (b.renderer != null)
            {
                b.renderer.sharedMaterial = spriteMaterial;
                b.renderer.color = Color.white;
            }
        }

        // ---------- Đang xây ----------

        void UpdateConstruction(Building b)
        {
            double left = (b.doneAtUtc - DateTime.UtcNow).TotalSeconds;
            if (left <= 0) { Finish(b); return; }
            if (b.timer == null) return;
            if (b.timerText != null && Time.unscaledTime > b.flashUntil) b.timerText.text = ShopFormat.Duration((int)Math.Ceiling(left), false);
            SetTimerFill(b.timer, b.timerFill, (float)(left / Math.Max(1.0, ConstructionTotal(b)))); // xanh vơi dần

            // Khung thời gian bám trên nóc công trình
            var cam = Camera.main;
            var parent = (RectTransform)b.timer.parent;
            var canvas = parent.GetComponentInParent<Canvas>();
            if (cam == null || canvas == null) return;
            var bounds = b.renderer.bounds;
            Vector3 screen = cam.WorldToScreenPoint(new Vector3(bounds.center.x, bounds.max.y, 0f));
            var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            // khung có pivot giữa-đáy; localPosition cùng hệ toạ độ với điểm vừa đổi
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out var local))
                b.timer.localPosition = new Vector3(local.x, local.y + timerGap, 0f);
        }

        void Finish(Building b)
        {
            bool wasConstructing = b.constructing;
            ReleaseTimer(b);
            AudioManager.PlayBuildComplete();
            if (b.upgradeTo > 0)
            {
                b.level = b.upgradeTo;
                b.upgradeTo = 0;
                Debug.Log($"[Công trình] {b.item.displayName} đã lên cấp {b.level}");
                Upgraded?.Invoke(b.item, b.level);
                if (selected == b && upgradePopup != null && upgradePopup.IsOpen)
                {
                    upgradePopup.Show(b.item, b.level, false, b.occupants);
                    upgradePopup.SetProfitTimer(ProfitTimer(b));
                }
                RecalcStats();
                return;
            }
            if (wasConstructing) Debug.Log($"[Công trình] {b.item.displayName} đã xây xong (+{b.item.xp} XP)");
            b.built = true;
            b.nextProfitUtc = DateTime.UtcNow.AddSeconds(ProfitSeconds(b));
            b.nextGainTime = Time.time + gainInterval;
            if (HasGrowth(b)) { b.stage = 0; b.nextStageUtc = DateTime.UtcNow.AddSeconds(Mathf.Max(1, b.item.growthStageSeconds)); }
            if (hud != null && !b.noXp) Tracking.AddXp(TrkXpSource.Build, b.item.xp); // Firebase: tính vào XP xây của level
            if (hud != null && !b.noXp) hud.AddXp(b.item.xp); // XP (sao) khi xây xong; nâng cấp + công trình thưởng không cho XP (Excel)
            Finished?.Invoke(b.item);
            RecalcStats();
        }

        // ---------- Lớn dần theo giai đoạn (Ruộng) ----------

        static bool HasGrowth(Building b) => b.item.growthStages != null && b.item.growthStages.Count > 1;

        /// <summary>Hết mỗi chặng thì sang ảnh kế: ảnh mới hiện dần lên trên ảnh cũ (không đổi phụt). Tới ảnh cuối thì dừng.</summary>
        void UpdateGrowth(Building b)
        {
            if (!b.built || !HasGrowth(b)) return;
            if (b.fade != null)
            {
                b.fadeT += Time.deltaTime / Mathf.Max(0.05f, growthFade);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(b.fadeT));
                var c = b.renderer.color;
                b.fade.color = new Color(c.r, c.g, c.b, c.a * k);
                b.fade.flipX = b.renderer.flipX;
                b.fade.sortingOrder = b.renderer.sortingOrder + 1; // luôn ngay trên ảnh cũ (kể cả lúc đang kéo di chuyển)
                if (b.fadeT >= 1f)
                {
                    b.renderer.sprite = b.fade.sprite;
                    Destroy(b.fade.gameObject);
                    b.fade = null;
                }
                return;
            }
            int last = b.item.growthStages.Count - 1;
            if (b.stage >= last)
            {
                // Lúa chín: hiện nút thu hoạch, chờ người chơi chạm
                if (!b.harvestReady) ShowHarvest(b);
                return;
            }
            if (DateTime.UtcNow < b.nextStageUtc) return;
            GoToStage(b, b.stage + 1);
        }

        /// <summary>Sang giai đoạn i: ảnh mới hiện dần đè lên ảnh cũ.</summary>
        void GoToStage(Building b, int i)
        {
            int last = b.item.growthStages.Count - 1;
            b.stage = Mathf.Clamp(i, 0, last);
            b.nextStageUtc = DateTime.UtcNow.AddSeconds(Mathf.Max(1, b.item.growthStageSeconds));
            if (b.fade != null) { b.renderer.sprite = b.fade.sprite; Destroy(b.fade.gameObject); b.fade = null; }
            var next = b.item.growthStages[b.stage];
            if (next == null) return;
            // lớp ảnh mới: con của công trình (cùng vị trí, tỉ lệ, chiều lật), vẽ ngay trên ảnh cũ
            var go = new GameObject("GrowthFade");
            go.transform.SetParent(b.renderer.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = next;
            sr.sharedMaterial = b.renderer.sharedMaterial;
            sr.sortingOrder = b.renderer.sortingOrder + 1;
            sr.sortingLayerID = b.renderer.sortingLayerID;
            sr.flipX = b.renderer.flipX;
            sr.color = new Color(1f, 1f, 1f, 0f);
            b.fade = sr;
            b.fadeT = 0f;
            Debug.Log($"[Công trình] {b.item.displayName}: sang giai đoạn {b.stage + 1}/{last + 1}");
        }

        void ShowHarvest(Building b)
        {
            b.harvestReady = true;
            if (harvestTemplate == null) return;
            b.harvestUI = Instantiate(harvestTemplate, harvestTemplate.parent);
            b.harvestUI.SetSiblingIndex(harvestTemplate.GetSiblingIndex() + 1); // dưới HUD / shop / popup
            b.harvestUI.name = "Harvest_" + b.item.id;
            b.harvestUI.gameObject.SetActive(true);
            var t = b.harvestUI.GetComponentInChildren<Text>();
            if (t != null) t.text = ShopFormat.Number(ScaledProfit(b.item.Level(b.level).profit)); // × Hạnh phúc (07/12)
            var btn = b.harvestUI.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.AddListener(() => Harvest(b));
                var cs = btn.GetComponent<LangCo.UI.ButtonClickSound>();
                if (cs == null) cs = btn.gameObject.AddComponent<LangCo.UI.ButtonClickSound>();
                cs.mute = true;                                                     // đã có tiếng thu tiền riêng
            }
            PlaceAbove(b, b.harvestUI, timerGap);
        }

        /// <summary>Thu hoạch: nhận lợi nhuận mỗi lượt (theo cấp), ruộng quay về gieo mạ và lớn lại.</summary>
        void Harvest(Building b)
        {
            if (!b.harvestReady) return;
            b.harvestReady = false;
            if (b.harvestUI != null) Destroy(b.harvestUI.gameObject);
            b.harvestUI = null;
            long profit = ScaledProfit(b.item.Level(b.level).profit); // Hạnh phúc 100% +10%, dưới 70% −10% (07/12)
            // Firebase: thu tiền + số phút tiền nằm chờ (gửi trước AddXp để XP thu tiền tính cho level hiện tại)
            Tracking.Collect(b.item.id, profit, b.item.profitXp, Math.Max(0, (DateTime.UtcNow - b.nextProfitUtc).TotalMinutes), false);
            if (hud != null) hud.SetCoins(hud.coins + profit);
            if (hud != null && b.item.profitXp > 0) hud.AddXp(b.item.profitXp); // "Lợi nhuận XP mỗi lượt" (Excel, tab Thương mại)
            Collected?.Invoke(b.item, profit);
            SpawnGain(b, coinIcon, "+" + ShopFormat.Number(profit));
            // Xu bay từ nóc công trình vào ô xu trên HUD; sao XP (nếu có) bay vào ngôi sao level
            if (b.renderer != null)
            {
                var bb = b.renderer.bounds;
                RewardFx.FromWorld(hud, new Vector3(bb.center.x, bb.max.y, 0f), profit, b.item.profitXp);
            }
            AudioManager.PlayHarvest();
            Debug.Log($"[Lợi nhuận] Thu {b.item.displayName} +{ShopFormat.Number(profit)} xu");
            if (HasGrowth(b)) GoToStage(b, 0);                                       // Ruộng: về gieo mạ, lớn lại
            else b.nextProfitUtc = DateTime.UtcNow.AddSeconds(ProfitSeconds(b));    // chu kỳ mới tính từ lúc thu
        }

        /// <summary>Đặt 1 phần tử UI (pivot giữa-đáy) ngay trên nóc công trình.</summary>
        void PlaceAbove(Building b, RectTransform ui, float gap)
        {
            var cam = Camera.main;
            var parent = (RectTransform)ui.parent;
            var canvas = parent.GetComponentInParent<Canvas>();
            if (cam == null || canvas == null || b.renderer == null) return;
            var bounds = b.renderer.bounds;
            float top = bounds.max.y;
            // Người bán đứng sau quầy có thể cao hơn đỉnh ảnh sạp: bong bóng nằm trên đầu người bán, không che mặt
            if (b.vendor != null && b.vendor.gameObject.activeInHierarchy) top = Mathf.Max(top, b.vendor.bounds.max.y);
            Vector3 screen = cam.WorldToScreenPoint(new Vector3(bounds.center.x, top, 0f));
            var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out var local))
                ui.localPosition = new Vector3(local.x, local.y + gap, 0f);
        }

        // ---------- Cư dân / nhân viên đến dần (+1 bay lên) ----------

        /// <summary>Sức chứa ở cấp hiện tại: dân số (Dân cư) hoặc nhân viên (Thương mại), 0 với loại khác.</summary>
        static int Capacity(Building b)
        {
            var s = b.item.Level(b.level);
            return b.item.category == ShopCategory.DanCu ? s.population
                 : b.item.category == ShopCategory.ThuongMai ? s.jobs : 0;
        }

        /// <summary>Có ô đường (rơm / gạch / đất — trừ suối) chạm cạnh hoặc góc với chân móng.</summary>
        bool HasRoadAccess(Building b)
        {
            int suoi = roads.StyleIndex("suoi");
            var s = b.Size;
            for (int i = -1; i <= s.x; i++)
                for (int j = -1; j <= s.y; j++)
                {
                    bool inside = i >= 0 && j >= 0 && i < s.x && j < s.y;
                    if (inside) continue;
                    int t = roads.GetCell(b.a + i, b.b + j);
                    if (t != 0 && t != suoi) return true;
                }
            return false;
        }

        int totalPop, totalJobs, totalHappy;

        void UpdateOccupants(Building b)
        {
            if (!b.built || Time.time < b.nextGainTime) return;
            int cap = Capacity(b);
            if (b.occupants >= cap) return;
            b.nextGainTime = Time.time + gainInterval;
            if (b.item.category == ShopCategory.DanCu)
            {
                // Dân cư: chỉ cần có đường (trừ suối) dẫn tới nhà là dân vào đủ sức chứa trong popup.
                // (02/12 người dùng: bỏ giới hạn "tổng dân không vượt độ hài lòng" — do mình tự suy từ Excel, không phải luật game)
                if (!HasRoadAccess(b)) return;
                b.occupants++;
                PeopleGained?.Invoke(b.item);
                SpawnGain(b, residentIcon);
            }
            else
            {
                // Thương mại: nhân viên lấy từ dân cư -> tổng nhân viên không vượt tổng dân
                if (totalJobs >= totalPop) return;
                b.occupants++;
                PeopleGained?.Invoke(b.item);
                SpawnGain(b, workerIcon);
            }
            RecalcStats();
        }

        class Gain { public RectTransform rt; public CanvasGroup group; public Building b; public float t; }
        readonly List<Gain> gains = new List<Gain>();

        void SpawnGain(Building b, Sprite icon, string text = "+1")
        {
            if (gainTemplate == null) return;
            var rt = Instantiate(gainTemplate, gainTemplate.parent);
            rt.SetSiblingIndex(gainTemplate.GetSiblingIndex() + 1); // dưới HUD / shop / popup
            rt.gameObject.SetActive(true);
            var img = rt.GetComponentInChildren<Image>();
            if (img != null && icon != null) img.sprite = icon;
            var label = rt.GetComponentInChildren<Text>();
            if (label != null) label.text = text;
            var g = rt.GetComponent<CanvasGroup>();
            if (g == null) g = rt.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            gains.Add(new Gain { rt = rt, group = g, b = b, t = 0f });
            UpdateGain(gains[gains.Count - 1], 0f);
        }

        void UpdateGain(Gain g, float dt)
        {
            g.t += dt / Mathf.Max(0.1f, gainDuration);
            var cam = Camera.main;
            var parent = (RectTransform)g.rt.parent;
            var canvas = parent.GetComponentInParent<Canvas>();
            if (cam != null && canvas != null && g.b.renderer != null)
            {
                var bounds = g.b.renderer.bounds;
                Vector3 screen = cam.WorldToScreenPoint(new Vector3(bounds.center.x, bounds.max.y, 0f));
                var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out var local))
                    g.rt.localPosition = new Vector3(local.x, local.y + Ease.OutCubic(Mathf.Clamp01(g.t)) * gainRise, 0f);
            }
            // hiện nhanh, giữ, rồi mờ dần ở 40% cuối
            g.group.alpha = Mathf.Clamp01(g.t / 0.12f) * Mathf.Clamp01((1f - g.t) / 0.4f);
        }

        void UpdateGains()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = gains.Count - 1; i >= 0; i--)
            {
                var g = gains[i];
                if (g.rt == null) { gains.RemoveAt(i); continue; }
                UpdateGain(g, dt);
                if (g.t >= 1f) { Destroy(g.rt.gameObject); gains.RemoveAt(i); }
            }
        }

        // ---------- Chỉ số làng + lợi nhuận ----------

        /// <summary>
        /// Thanh bên phải HUD theo luật "Cân bằng làng" trong Excel:
        /// hài lòng = gốc + hài lòng của Cộng đồng/Trang trí; dân cư tối đa = tổng dân số các nhà;
        /// dân cư thực = không vượt hài lòng; nhân viên tối đa = tổng nhân viên Thương mại; nhân viên thực = không vượt dân cư.
        /// Công trình đang xây chưa tính; đang nâng cấp tính theo cấp hiện tại.
        /// </summary>
        public void RecalcStats()
        {
            int happy = baseHappiness, pop = 0, popMax = 0, jobs = 0, jobsMax = 0;
            foreach (var b in buildings)
            {
                if (!b.built) continue;
                var s = b.item.Level(b.level);
                switch (b.item.category)
                {
                    case ShopCategory.DanCu: popMax += s.population; pop += b.occupants; break;
                    case ShopCategory.ThuongMai: jobsMax += s.jobs; jobs += b.occupants; break;
                    default: happy += s.happiness; break;
                }
            }
            totalPop = pop; totalJobs = jobs; totalHappy = happy;
            // Giúp dân làng (07/12, phương án 1a): Hạnh phúc ±% lên chính con số mặt cười (chỉ hiển thị, không đụng dân số)
            int shown = happinessBonusPct != 0f ? Mathf.Max(0, Mathf.RoundToInt(happy * (1f + happinessBonusPct / 100f))) : happy;
            if (hud != null) hud.SetStats(shown, pop, popMax, jobs, jobsMax);
        }

        int ProfitSeconds(Building b)
        {
            var s = b.item.Level(b.level);
            int sec = s.profitMinutes > 0 ? s.profitMinutes * 60 : b.item.profitSeconds;
            return Mathf.Max(10, sec);
        }

        /// <summary>
        /// Lợi nhuận Thương mại: hết mỗi chu kỳ thì cộng thẳng vào xu (TẠM, chưa có thiết kế icon thu tiền —
        /// khi có thiết kế sẽ đổi thành hiện icon trên công trình, chạm để thu).
        /// </summary>
        void UpdateProfit(Building b)
        {
            if (hud == null || !b.built || b.item.category != ShopCategory.ThuongMai) return;
            if (HasGrowth(b)) return; // Ruộng: bong bóng hiện khi lúa chín (UpdateGrowth)
            var now = DateTime.UtcNow;
            if (now < b.nextProfitUtc) return;
            // Hết chu kỳ: hiện bong bóng xu trên công trình, chạm để thu (chưa thu thì không tính lượt mới)
            if (!autoCollectProfit) { if (!b.harvestReady) ShowHarvest(b); return; }
            long profit = ScaledProfit(b.item.Level(b.level).profit);
            int cycles = 0;
            while (now >= b.nextProfitUtc && cycles < 1000) { b.nextProfitUtc = b.nextProfitUtc.AddSeconds(ProfitSeconds(b)); cycles++; }
            if (profit <= 0) return;
            hud.SetCoins(hud.coins + profit * cycles);
            Tracking.AddXp(TrkXpSource.Commerce, b.item.profitXp * cycles); // tự thu (đang tắt): chỉ cộng XP vào số liệu level
            if (b.item.profitXp > 0) hud.AddXp(b.item.profitXp * cycles);
            Debug.Log($"[Lợi nhuận] {b.item.displayName} +{ShopFormat.Number(profit * cycles)} xu");
        }

        void Warn(string text)
        {
            if (bar != null) bar.ShowMessage(text);
            Debug.Log("[Công trình] " + text);
        }

        void DestroyGhost()
        {
            if (ghost != null && ghost.renderer != null) Destroy(ghost.renderer.gameObject);
            ghost = null;
            dragging = false;
            if (camCtrl != null) camCtrl.paintMode = false;
            gridRenderer.enabled = false;
        }

        // ---------- Luật đặt ----------

        bool IsCommerce(ShopItem item) => item.category == ShopCategory.ThuongMai;
        bool IsDecor(ShopItem item) => item.category == ShopCategory.TrangTri;

        bool CommerceGround(int roadType)
        {
            foreach (var n in commerceGround)
                if (roadType != 0 && roads.StyleIndex(n) == roadType) return true;
            return false;
        }

        /// <summary>0 = được, 1 = ngoài khu đất, 2 = vướng công trình, 3 = vướng đường, 4 = thương mại thiếu nền, 5 = trang trí thiếu nền.</summary>
        int CellProblem(Building bld, int a, int b)
        {
            if (!roads.IsLand(a, b)) return 1;
            if (occupied.TryGetValue(Key(a, b), out var other) && other != bld) return 2;
            int road = roads.GetCell(a, b);
            if (IsCommerce(bld.item)) return CommerceGround(road) ? 0 : 4;
            if (IsDecor(bld.item)) return CommerceGround(road) ? 0 : 5; // trang trí: chỉ trên nền đất / rơm (không gạch, suối)
            return road == 0 ? 0 : 3;
        }

        string Problem(Building bld)
        {
            var size = bld.Size;
            int worst = 0;
            for (int i = 0; i < size.x; i++)
                for (int j = 0; j < size.y; j++)
                {
                    int p = CellProblem(bld, bld.a + i, bld.b + j);
                    if (p != 0 && (worst == 0 || p < worst)) worst = p;
                }
            switch (worst)
            {
                case 1: return "Chỉ xây được trong khu đất đã mở";
                case 2: return "Vướng công trình khác";
                case 3: return "Không xây đè lên đường";
                case 4: return "Thương mại phải xây trên ô đường rơm hoặc ô đất";
                case 5: return "Trang trí phải đặt trên nền đất hoặc nền rơm";
            }
            // 06/12: người dùng muốn đặt được cây ở MỌI ô trống phía sau nhà (cây tự nằm lớp sau nhà, xem DecorOrder)
            // → không chặn theo rễ cây nữa (BuildingLayer.Roots.cs giữ lại, không dùng).
            return null;
        }

        // ---------- Hiển thị ----------

        SpriteRenderer NewRenderer(ShopItem item)
        {
            var go = new GameObject(item.id);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = item.mapSprite;
            sr.sharedMaterial = spriteMaterial;
            return sr;
        }

        static int SortingOrder(Building b)
        {
            var s = b.Size;
            // Theo TÂM chân móng (02/12): trước đây dùng góc dưới → cây 1x1 đứng cạnh hông nhà 3x3 (gần camera hơn)
            // vẫn bị nhà che. Với tâm, công trình / người đi đường nằm sát bất kỳ cạnh nào đều xếp đúng trước-sau.
            // 1x1 giữ nguyên số cũ (10 + (a+b)*4). Tâm lệch nửa ô (2x1) dùng +3: trên người đi ở ô phía sau (+2),
            // dưới người đi ở ô phía trước (+4 trở lên).
            int twice = 2 * (b.a + b.b) + s.x + s.y - 2; // = 2 × (tổng toạ độ tâm)
            int whole = Mathf.FloorToInt(twice * 0.5f);
            return 10 + whole * 4 + ((twice & 1) != 0 ? 3 : 0);
        }

        void Layout(Building bld)
        {
            var size = bld.Size;
            Vector3 top = roads.CellCorner(bld.a, bld.b);
            Vector3 left = roads.CellCorner(bld.a + size.x, bld.b);
            Vector3 right = roads.CellCorner(bld.a, bld.b + size.y);
            Vector3 bottom = roads.CellCorner(bld.a + size.x, bld.b + size.y);
            float cw = roads.CellWidth;

            // Cây (Trang trí): gốc cây ở giữa ô. Công trình: đáy ảnh chạm góc dưới của chân móng.
            Vector3 p = bld.item.category == ShopCategory.TrangTri
                ? (top + bottom) * 0.5f
                : new Vector3((left.x + right.x) * 0.5f, bottom.y, 0f);
            var off = bld.item.mapOffset;
            p += new Vector3(bld.flipped ? -off.x : off.x, off.y, 0f) * cw;
            float ms = bld.item.mapScale > 0f ? bld.item.mapScale : 1f;
            if (bld.item.category == ShopCategory.DanCu || bld.item.category == ShopCategory.CongDong)
                ms *= Mathf.Max(1f, residentialScale);
            // Thu nhỏ (vd sạp thương mại cho đúng tỉ lệ người): giữ công trình ở GIỮA chân móng, không dồn về góc dưới
            // Phóng to (ms > 1, vd nhà ao vịt / nhà ngói chữ L 06/12): đáy vẫn chạm góc dưới chân móng, nhà chỉ cao lên phía trên
            if (bld.item.category != ShopCategory.TrangTri && ms < 1f) p.y += (1f - ms) * (top.y - bottom.y) * 0.5f;
            p.z = 0f;

            var sr = bld.renderer;
            float scale = cw * sr.sprite.pixelsPerUnit / Mathf.Max(1f, artPixelsPerCell) * ms;
            sr.transform.position = p;
            sr.transform.localScale = new Vector3(scale, scale, 1f);
            sr.flipX = bld.flipped;
        }

        /// <summary>1 ô thoi của lưới đặt công trình, thu vào <paramref name="inset"/> (phần ô) mỗi cạnh.</summary>
        void GridQuad(int a, int b, float inset, Color c)
        {
            int v = gridVerts.Count;
            gridVerts.Add(transform.InverseTransformPoint(roads.CellCorner(a + inset, b + inset)));
            gridVerts.Add(transform.InverseTransformPoint(roads.CellCorner(a + 1 - inset, b + inset)));
            gridVerts.Add(transform.InverseTransformPoint(roads.CellCorner(a + 1 - inset, b + 1 - inset)));
            gridVerts.Add(transform.InverseTransformPoint(roads.CellCorner(a + inset, b + 1 - inset)));
            for (int k = 0; k < 4; k++) gridColors.Add(c);
            gridTris.Add(v); gridTris.Add(v + 2); gridTris.Add(v + 1);
            gridTris.Add(v); gridTris.Add(v + 3); gridTris.Add(v + 2);
        }

        void RefreshGhost()
        {
            if (ghost == null) return;
            Layout(ghost);
            string problem = Problem(ghost);
            bool ok = problem == null;
            ghost.renderer.color = ok ? ghostTint : ghostBadTint;
            // Cây đang kéo: hiện NGAY đúng lớp như khi đã trồng (sau nhà nếu ở ô phía sau nhà); lưới ô vẫn nằm trên cùng
            if (IsDecor(ghost.item)) ghost.renderer.sortingOrder = DecorOrder(ghost);
            // Ô hợp lệ nhưng rễ cây vướng hình nhà → cả chân móng báo đỏ
            bool allBad = !ok && (problem == RootsMessage || problem.StartsWith("Vướng gốc cây"));

            gridVerts.Clear(); gridColors.Clear(); gridTris.Clear();
            var size = ghost.Size;
            for (int i = 0; i < size.x; i++)
                for (int j = 0; j < size.y; j++)
                {
                    int a = ghost.a + i, b = ghost.b + j;
                    var c = !allBad && CellProblem(ghost, a, b) == 0 ? okColor : badColor;
                    // viền ô sáng (cùng màu, pha trắng) rồi ruột ô màu đậm; khe mảnh giữa các ô
                    var rim = Color.Lerp(c, Color.white, 0.55f); rim.a = Mathf.Min(1f, c.a + 0.2f);
                    GridQuad(a, b, 0.035f, rim);
                    GridQuad(a, b, 0.11f, c);
                }
            gridMesh.Clear();
            gridMesh.SetVertices(gridVerts);
            gridMesh.SetColors(gridColors);
            gridMesh.SetTriangles(gridTris, 0);
            gridMesh.RecalculateBounds();
        }

        // ---------- Chạm ----------

        // Chạy sau camera (DefaultExecutionOrder) để khung thời gian bám đúng vị trí map frame này
        void LateUpdate()
        {
            if (decorOrderDirty) RefreshDecorOrder(); // sau khi đặt / dời / cất / nạp công trình
            for (int i = buildings.Count - 1; i >= 0; i--)
            {
                if (buildings[i].constructing) UpdateConstruction(buildings[i]);
                UpdateProfit(buildings[i]);
                UpdateOccupants(buildings[i]);
                UpdateGrowth(buildings[i]);
                UpdateGrowthTimer(buildings[i]);
                UpdateVendor(buildings[i]);
                if (buildings[i].harvestUI != null) PlaceAbove(buildings[i], buildings[i].harvestUI, timerGap);
            }
            UpdateGains();
        }

        void Start() => RecalcStats(); // vào game: hài lòng 100, dân cư 0/0, nhân viên 0/0

        bool tapValid;
        Vector2 tapStart;

        /// <summary>Không đặt/di chuyển: chạm (không kéo) vào công trình đã xây -> mở popup nâng cấp.</summary>
        void HandleTapSelect()
        {
            if (upgradePopup == null || upgradePopup.IsOpen) { tapValid = false; return; }
            if (roads != null && roads.bar != null && roads.bar.IsOpen) { tapValid = false; return; } // đang làm đường
            if (helpBlockTaps) { tapValid = false; return; } // Giúp dân làng: đang vẽ đường / kéo dân / chạm nhanh
            var pointer = Pointer.current;
            var cam = Camera.main;
            if (pointer == null || cam == null) return;
            Vector2 pos = pointer.position.ReadValue();
            if (pointer.press.wasPressedThisFrame)
            {
                tapValid = !IsOverUI(pos) && Touch.activeTouches.Count <= 1;
                tapStart = pos;
            }
            if (pointer.press.isPressed && tapValid)
            {
                float slop = Screen.dpi > 0 ? Screen.dpi * 0.1f : 15f;
                if ((pos - tapStart).sqrMagnitude > slop * slop || Touch.activeTouches.Count > 1) tapValid = false;
            }
            if (!pointer.press.wasReleasedThisFrame || !tapValid) return;
            tapValid = false;
            var b = BuildingAt(cam, pos);
            if (b != null && helpTapInterceptor != null && helpTapInterceptor(ToMap(b))) return; // đang làm lời nhờ "chạm đúng nhà"
            if (b != null && b.harvestReady) { Harvest(b); return; } // lúa chín: chạm = thu hoạch
            if (b != null) OpenPopup(b);
        }

        /// <summary>Công trình dưới ngón tay: ưu tiên ảnh vẽ trên cùng (nóc nhà, tán cây), rồi tới ô chân móng.</summary>
        Building BuildingAt(Camera cam, Vector2 screen)
        {
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
            Building best = null;
            foreach (var b in buildings)
            {
                var r = b.renderer;
                if (r == null || !r.bounds.Contains(new Vector3(w.x, w.y, r.bounds.center.z))) continue;
                if (!OpaqueAt(r, w)) continue;
                if (best == null || r.sortingOrder > best.renderer.sortingOrder) best = b;
            }
            if (best != null) return best;
            return roads.CellAt(w, out int a, out int cb) && occupied.TryGetValue(Key(a, cb), out var o) ? o : null;
        }

        /// <summary>Điểm w có rơi vào phần có hình của ảnh không (bỏ qua vùng trong suốt quanh công trình).</summary>
        static bool OpaqueAt(SpriteRenderer r, Vector3 w)
        {
            var s = r.sprite;
            var tex = s.texture;
            if (tex == null || !tex.isReadable) return true; // không đọc được pixel -> coi như trúng khung ảnh
            Vector3 local = r.transform.InverseTransformPoint(w);
            if (r.flipX) local.x = -local.x;
            float px = local.x * s.pixelsPerUnit + s.pivot.x, py = local.y * s.pixelsPerUnit + s.pivot.y;
            int x = Mathf.FloorToInt(s.textureRect.x + px), y = Mathf.FloorToInt(s.textureRect.y + py);
            if (x < 0 || y < 0 || x >= tex.width || y >= tex.height) return false;
            return tex.GetPixel(x, y).a > 0.2f;
        }

        void Update()
        {
            if (ghost == null) { HandleTapSelect(); return; }
            if (camCtrl == null && Camera.main != null) camCtrl = Camera.main.GetComponent<MapCameraController>();
            var pointer = Pointer.current;
            var cam = Camera.main;
            if (pointer == null || cam == null) return;

            Vector2 pos = pointer.position.ReadValue();
            bool multi = Touch.activeTouches.Count > 1;

            if (pointer.press.wasPressedThisFrame)
            {
                pressOnMap = !IsOverUI(pos) && !multi;
                moved = false;
                pressPos = pos;
                if (pressOnMap && OnGhost(cam, pos) && CellUnder(cam, pos, out int a, out int b))
                {
                    // Nhấn trúng công trình: kéo công trình, map đứng yên
                    dragging = true;
                    grabA = a - ghost.a;
                    grabB = b - ghost.b;
                    if (camCtrl != null) camCtrl.paintMode = true;
                }
            }

            if (pointer.press.isPressed)
            {
                if (multi)
                {
                    StopDrag();
                    pressOnMap = false; // đang zoom
                }
                float slop = Screen.dpi > 0 ? Screen.dpi * 0.1f : 15f;
                if ((pos - pressPos).sqrMagnitude > slop * slop) moved = true;
                if (dragging && CellUnder(cam, pos, out int a, out int b))
                {
                    int na = a - grabA, nb = b - grabB;
                    if (na != ghost.a || nb != ghost.b)
                    {
                        ghost.a = na; ghost.b = nb;
                        RefreshGhost();
                    }
                }
            }

            if (pointer.press.wasReleasedThisFrame)
            {
                bool wasDragging = dragging;
                StopDrag();
                // Chạm (không kéo) vào ô trống = dời công trình tới đó
                if (!wasDragging && pressOnMap && !moved && CellUnder(cam, pos, out int a, out int b))
                {
                    var size = ghost.Size;
                    ghost.a = a - (size.x - 1) / 2;
                    ghost.b = b - (size.y - 1) / 2;
                    RefreshGhost();
                }
                pressOnMap = false;
            }
        }

        void StopDrag()
        {
            if (!dragging) return;
            dragging = false;
            if (camCtrl != null) camCtrl.paintMode = false;
        }

        bool OnGhost(Camera cam, Vector2 screen)
        {
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
            var bounds = ghost.renderer.bounds;
            if (w.x >= bounds.min.x && w.x <= bounds.max.x && w.y >= bounds.min.y && w.y <= bounds.max.y) return true;
            if (!roads.CellAt(w, out int a, out int b)) return false;
            var s = ghost.Size;
            return a >= ghost.a && a < ghost.a + s.x && b >= ghost.b && b < ghost.b + s.y;
        }

        bool CellUnder(Camera cam, Vector2 screen, out int a, out int b) =>
            roads.CellAt(cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f)), out a, out b);

        bool IsOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            raycastResults.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, raycastResults);
            return raycastResults.Count > 0;
        }
    }
}
