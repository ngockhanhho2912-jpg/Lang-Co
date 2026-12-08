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
    /// Mở rộng đất: mỗi khu mua được (kề khu đã mở) có 1 cột dấu "+". Chạm cột -> popup "Mở rộng"
    /// (giá theo tab "Khu đất" của Excel). Mua xong: khu sáng lên (gỡ lớp tối), được làm đường / xây,
    /// các khu kề nó thành mua được và có cột mới.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public class LandManager : MonoBehaviour
    {
        public ZoneMap zones;
        public RoadLayer roads;
        public GameHud hud;
        public LandPopup popup;
        [Tooltip("Đang đặt / di chuyển công trình thì không mở popup mua đất")]
        public BuildingLayer buildings;
        [Tooltip("Sprite-Unlit-Default")]
        public Material spriteMaterial;

        [Header("Cột dấu +")]
        public Sprite signPole, signHead;
        [Tooltip("Pixel ảnh (sheet 2x) từ đáy cột tới tâm biển")]
        public float headHeightPx = 881f;
        [Tooltip("Bề ngang biển tròn so với 1 ô")]
        public float headWidthCells = 0.8f;
        [Tooltip("Biển nhấp nhô lên xuống (theo ghi chú thiết kế). 0 = đứng yên")]
        public float bobAmplitudeCells = 0.04f;
        public float bobPeriod = 2.4f;

        [Header("Giá (Excel tab \"Khu đất\")")]
        [Tooltip("Giá tiền đồng của khu i (0 = chưa có giá)")]
        public long[] coinPrices = new long[0];
        [Tooltip("Giá nén vàng chung cho mọi khu (đã chốt 29/11: 10 vàng). 0 = ẩn nút vàng")]
        public int goldPriceAll = 10;
        [Tooltip("Giá nén vàng riêng của khu i (0 = dùng giá chung)")]
        public int[] goldPrices = new int[0];

        /// <summary>Vừa mua khu (số khu).</summary>
        public event Action<int> ZoneBought;

        class Sign { public int zone; public Transform root, head; public SpriteRenderer pole, headSr; public float phase; }
        readonly List<Sign> signs = new List<Sign>();
        int pendingZone = -1;
        bool tapValid;
        Vector2 tapStart;
        readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

        void Awake()
        {
            if (spriteMaterial == null) spriteMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            if (popup != null) popup.BuyPressed += Buy;
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        void Start()
        {
            if (zones == null) return;
            zones.StatesChanged += RebuildSigns;
            RebuildSigns();
        }

        long CoinPrice(int z) => z >= 0 && z < coinPrices.Length ? coinPrices[z] : 0;
        int GoldPrice(int z) => z >= 0 && z < goldPrices.Length && goldPrices[z] > 0 ? goldPrices[z] : goldPriceAll;

        // ---------- Cột dấu + ----------

        void RebuildSigns()
        {
            foreach (var s in signs) if (s.root != null) Destroy(s.root.gameObject);
            signs.Clear();
            if (zones == null || roads == null || signPole == null) return;
            for (int z = 0; z < zones.ZoneCount; z++)
            {
                if (zones.GetState(z) != ZoneState.Available) continue;
                signs.Add(NewSign(z));
            }
        }

        Sign NewSign(int z)
        {
            var root = new GameObject($"LandSign_{z:00}").transform;
            root.SetParent(transform, false);
            root.position = zones.ZoneCenter(z);
            // cùng tỉ lệ cho cột + biển (cắt từ 1 sheet): biển rộng headWidthCells ô
            float cw = roads.CellWidth;
            float scale = signHead != null ? cw * headWidthCells / (signHead.rect.width / signHead.pixelsPerUnit) : 1f;
            root.localScale = new Vector3(scale, scale, 1f);

            var pole = new GameObject("Pole").AddComponent<SpriteRenderer>();
            pole.transform.SetParent(root, false);
            pole.sprite = signPole;
            pole.sharedMaterial = spriteMaterial;
            // vẽ theo chiều sâu như công trình (ô càng gần người xem càng vẽ sau), trên mọi công trình cùng hàng
            roads.CellAt(root.position, out int a, out int b);
            pole.sortingOrder = 10 + (a + b) * 4 + 2;

            var head = new GameObject("Head").AddComponent<SpriteRenderer>();
            head.transform.SetParent(root, false);
            head.sprite = signHead;
            head.sharedMaterial = spriteMaterial;
            head.sortingOrder = pole.sortingOrder + 1;
            head.transform.localPosition = new Vector3(0f, HeadY(), 0f);
            return new Sign { zone = z, root = root, pole = pole, head = head.transform, headSr = head, phase = z * 0.37f };
        }

        float HeadY() => signPole != null ? headHeightPx / signPole.pixelsPerUnit : 1f;

        void Update()
        {
            // biển nhấp nhô nhẹ
            if (bobAmplitudeCells > 0f && roads != null)
                foreach (var s in signs)
                {
                    if (s.head == null) continue;
                    float amp = bobAmplitudeCells * roads.CellWidth / Mathf.Max(0.0001f, s.root.localScale.y);
                    float y = HeadY() + Mathf.Sin((Time.time / Mathf.Max(0.1f, bobPeriod) + s.phase) * Mathf.PI * 2f) * amp;
                    s.head.localPosition = new Vector3(0f, y, 0f);
                }
            HandleTap();
        }

        void HandleTap()
        {
            if (popup != null && popup.IsOpen) { tapValid = false; return; }
            if ((roads != null && roads.bar != null && roads.bar.IsOpen) || (buildings != null && buildings.IsPlacing)) { tapValid = false; return; }
            var pointer = Pointer.current;
            var cam = Camera.main;
            if (pointer == null || cam == null) return;
            Vector2 pos = pointer.position.ReadValue();
            if (pointer.press.wasPressedThisFrame) { tapValid = !IsOverUI(pos) && Touch.activeTouches.Count <= 1; tapStart = pos; }
            if (pointer.press.isPressed && tapValid)
            {
                float slop = Screen.dpi > 0 ? Screen.dpi * 0.1f : 15f;
                if ((pos - tapStart).sqrMagnitude > slop * slop || Touch.activeTouches.Count > 1) tapValid = false;
            }
            if (!pointer.press.wasReleasedThisFrame || !tapValid) return;
            tapValid = false;
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(pos.x, pos.y, 0f));
            foreach (var s in signs)
            {
                if (s.headSr == null) continue;
                var bh = s.headSr.bounds; var bp = s.pole.bounds;
                bool hit = (w.x >= bh.min.x && w.x <= bh.max.x && w.y >= bh.min.y && w.y <= bh.max.y)
                        || (w.x >= bp.min.x && w.x <= bp.max.x && w.y >= bp.min.y && w.y <= bp.max.y);
                if (hit) { Open(s.zone); return; }
            }
        }

        bool IsOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            raycastResults.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, raycastResults);
            return raycastResults.Count > 0;
        }

        // ---------- Mua ----------

        void Open(int zone)
        {
            pendingZone = zone;
            Debug.Log($"[Đất] Chạm cột khu {zone:00}: {ShopFormat.Number(CoinPrice(zone))} xu");
            if (popup != null) popup.Show(CoinPrice(zone), GoldPrice(zone));
        }

        void Buy(bool gold)
        {
            int z = pendingZone;
            if (z < 0 || zones == null || zones.IsOwned(z)) return;
            if (hud != null)
            {
                if (gold)
                {
                    int g = GoldPrice(z);
                    if (g <= 0) return;
                    if (hud.gold < g) { popup.Flash("Không đủ nén vàng"); IapShop.Instance?.ShowNotEnoughGold(g); return; }
                    hud.SetGold(hud.gold - g);
                    Tracking.Spend(TrkCurrency.Gold, g, TrkReason.Land, z.ToString("00"), hud.gold);
                    Tracking.BuyLand(z.ToString("00"), TrkCurrency.Gold, g);
                }
                else
                {
                    long c = CoinPrice(z);
                    if (hud.coins < c) { popup.Flash("Không đủ xu"); IapShop.Instance?.ShowNotEnoughCoin(c); return; }
                    hud.SetCoins(hud.coins - c);
                    Tracking.Spend(TrkCurrency.Coin, c, TrkReason.Land, z.ToString("00"), hud.coins);
                    Tracking.BuyLand(z.ToString("00"), TrkCurrency.Coin, c);
                }
            }
            popup.Close();
            pendingZone = -1;
            if (roads != null) roads.SetZoneOwned(z, true);
            zones.SetOwned(z); // khu sáng lên, khu kề thành mua được -> dựng lại cột
            Debug.Log($"[Đất] Đã mở khu {z:00}");
            ZoneBought?.Invoke(z);
        }
    }
}
