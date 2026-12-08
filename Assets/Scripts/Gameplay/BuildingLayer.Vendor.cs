using System.Collections.Generic;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Người bán ở sạp Thương mại (chốt với người chơi 02/12):
    /// - Mỗi sạp 1 người, dáng đứng (art chỉ có dáng đứng). Sạp có bàn: đứng SAU mặt bàn (mặt bàn che chân).
    ///   Sạp không có bàn / phía sau bị che (chum, gia cầm, hàng vải, hàng nước chè): đứng cạnh, phía trước — cạnh ghế đẩu.
    /// - Không có ở Ruộng.
    /// - Xuất hiện ngay khi sạp xây xong (đổi 02/12, trước đây chờ nhân viên đầu tiên); ẩn khi đang nâng cấp / đang di chuyển, xong thì hiện lại.
    /// - Đứng im, chỉ thở nhẹ (người chơi 02/12: "chỉ thở và chớp mắt").
    /// - Nhân vật ngẫu nhiên trong Resources/Menu/People, không trùng với người bán ở các sạp gần (trong <see cref="vendorUniqueRadius"/> ô).
    /// Điểm đứng đo trên ảnh map của từng sạp (px, gốc trên-trái, ảnh Art/Buildings/ThuongMai); Xoay thì lật theo.
    /// </summary>
    public partial class BuildingLayer
    {
        [Header("Người bán ở sạp")]
        [Tooltip("Chiều cao người bán so với bề ngang 1 ô (giống dân làng đi đường)")]
        public float vendorHeightInCells = 0.39f;
        [Tooltip("Hai sạp trong bán kính này (ô) không dùng cùng 1 nhân vật")]
        public int vendorUniqueRadius = 8;
        [Tooltip("Ảnh nhân vật quay mặt sang phải? Cả 11 nhân vật hiện tại quay sang TRÁI")]
        public bool vendorFacesRight = false;
        [Tooltip("Thời gian 1 nhịp thở (giây)")] public float vendorBreathSeconds = 3.2f;
        [Tooltip("Độ phồng khi thở (phần chiều cao người, 0,015 = 1,5%)")] public float vendorBreath = 0.015f;
        [Tooltip("Khoảng cách giữa 2 lần chớp mắt (giây, ngẫu nhiên trong khoảng)")] public Vector2 vendorBlinkEvery = new Vector2(3f, 5f);
        [Tooltip("Thời gian nhắm mắt mỗi lần chớp (giây)")] public float vendorBlinkDuration = 0.15f;

        /// <summary>Điểm đặt chân người bán trên ảnh sạp (px, gốc trên-trái) + đứng trước sạp (true) hay sau mặt bàn (false).</summary>
        static readonly Dictionary<string, (Vector2 px, bool front)> VendorSpots = new Dictionary<string, (Vector2, bool)>
        {
            { "sap_rau_tuoi", (new Vector2(225, 165), false) }, { "sap_rau_cu", (new Vector2(235, 170), false) },
            { "sap_to_he", (new Vector2(245, 185), false) },    { "sap_nong_nia", (new Vector2(215, 135), false) },
            { "sap_hoa_qua", (new Vector2(150, 160), false) },  { "quay_thit_cho", (new Vector2(215, 245), false) },
            { "sap_trau_cau", (new Vector2(225, 160), false) }, { "sap_quat", (new Vector2(225, 160), false) },
            { "sap_chieu", (new Vector2(195, 215), false) },    { "dieu_cay", (new Vector2(220, 215), false) },
            { "hang_xen", (new Vector2(225, 250), false) },     { "hang_ruou", (new Vector2(240, 210), false) },
            { "hang_vai", (new Vector2(600, 790), true) },      { "chum", (new Vector2(590, 420), true) },
            { "hang_gia_cam", (new Vector2(600, 440), true) },  { "hang_nuoc_che", (new Vector2(470, 470), true) },
        };

        static Sprite[] vendorSprites;

        void UpdateVendor(Building b)
        {
            if (b.item == null || b.item.category != ShopCategory.ThuongMai || !VendorSpots.TryGetValue(b.item.id, out var spot)) return;
            // 02/12: người bán có ngay khi sạp XÂY XONG (không cần chờ nhân viên đầu tiên)
            bool show = b.built && !b.constructing && b != ghost && b.renderer != null;
            if (!show)
            {
                if (b.vendor != null && b.vendor.gameObject.activeSelf) b.vendor.gameObject.SetActive(false);
                return;
            }
            if (b.vendor == null && !CreateVendor(b)) return;
            if (!b.vendor.gameObject.activeSelf) b.vendor.gameObject.SetActive(true);

            var sr = b.renderer;
            var art = sr.sprite;
            if (art == null) return;
            float ppu = art.pixelsPerUnit;
            // px (gốc trên-trái) → toạ độ cục bộ của ảnh sạp (đơn vị sprite, gốc = pivot)
            float lx = (spot.px.x - art.pivot.x) / ppu;
            float ly = (art.rect.height - spot.px.y - art.pivot.y) / ppu;
            if (sr.flipX) lx = -lx;
            var root = b.vendorBody.parent; // gốc "Vendor" (bàn chân); Body bên trong chỉ để thở
            root.localPosition = new Vector3(lx, ly, 0f);

            // Cỡ người bán theo ô lưới (không phụ thuộc cỡ ảnh sạp)
            var vs = b.vendor.sprite;
            float parentScale = Mathf.Max(1e-5f, sr.transform.lossyScale.y);
            float k = roads.CellWidth * vendorHeightInCells / Mathf.Max(1e-5f, vs.bounds.size.y) / parentScale;
            // Luôn quay mặt VÀO gian hàng: đứng bên trái tâm sạp → nhìn sang phải, bên phải → nhìn sang trái (Xoay sạp thì lật theo)
            bool faceRight = lx < 0f;
            root.localScale = new Vector3(faceRight == vendorFacesRight ? k : -k, k, 1f);

            // Đứng im, chỉ thở: thân phồng lên / xẹp xuống rất nhẹ quanh bàn chân, mỗi người lệch nhịp
            float h = vs.bounds.size.y;
            float breath = 0.5f - 0.5f * Mathf.Cos((Time.time / Mathf.Max(0.5f, vendorBreathSeconds) + b.vendorPhase) * Mathf.PI * 2f);
            b.vendorBody.localPosition = Vector3.zero;
            b.vendorBody.localEulerAngles = Vector3.zero;
            b.vendorBody.localScale = new Vector3(1f + vendorBreath * 0.4f * breath, 1f + vendorBreath * breath, 1f);
            b.vendor.transform.localPosition = new Vector3(0f, h * 0.5f, 0f); // ảnh tâm giữa → bàn chân tại gốc

            // Chớp mắt: đổi sang ảnh mắt nhắm (Resources/Menu/PeopleBlink, tạo từ chính ảnh nhân vật) trong chốc lát
            if (b.vendorEyesClosed != null)
            {
                if (Time.time >= b.vendorNextBlink + vendorBlinkDuration)
                    b.vendorNextBlink = Time.time + Random.Range(vendorBlinkEvery.x, vendorBlinkEvery.y);
                b.vendor.sprite = Time.time >= b.vendorNextBlink ? b.vendorEyesClosed : b.vendorEyesOpen;
            }

            // Sau mặt bàn: vẽ trước sạp (bàn che chân); đứng trước: vẽ sau sạp
            b.vendor.sortingOrder = sr.sortingOrder + (spot.front ? 1 : -1);
            var c = sr.color;
            b.vendor.color = new Color(1f, 1f, 1f, c.a);
        }

        bool CreateVendor(Building b)
        {
            if (vendorSprites == null || vendorSprites.Length == 0) vendorSprites = Resources.LoadAll<Sprite>("Menu/People");
            if (vendorSprites == null || vendorSprites.Length == 0) return false;

            // Không trùng nhân vật với người bán ở các sạp gần
            var near = new HashSet<Sprite>();
            foreach (var o in buildings)
                if (o != b && o.vendor != null
                    && Mathf.Max(Mathf.Abs(o.a - b.a), Mathf.Abs(o.b - b.b)) <= vendorUniqueRadius)
                    near.Add(o.vendorEyesOpen != null ? o.vendorEyesOpen : o.vendor.sprite);
            var pool = new List<Sprite>();
            foreach (var s in vendorSprites) if (!near.Contains(s)) pool.Add(s);
            if (pool.Count == 0) pool.AddRange(vendorSprites);
            var pick = pool[Random.Range(0, pool.Count)];

            var root = new GameObject("Vendor").transform;          // gốc = bàn chân
            root.SetParent(b.renderer.transform, false);
            var body = new GameObject("Body").transform;            // xoay quanh bàn chân
            body.SetParent(root, false);
            var go = new GameObject("Sprite");
            go.transform.SetParent(body, false);
            var vr = go.AddComponent<SpriteRenderer>();
            vr.sprite = pick;
            vr.sharedMaterial = spriteMaterial;
            vr.sortingLayerID = b.renderer.sortingLayerID;
            b.vendor = vr;
            b.vendorBody = body;
            b.vendorPhase = Random.value;
            b.vendorEyesOpen = pick;
            b.vendorEyesClosed = Resources.Load<Sprite>("Menu/PeopleBlink/" + pick.name + "_blink");
            b.vendorNextBlink = Time.time + Random.Range(vendorBlinkEvery.x, vendorBlinkEvery.y);
            return true;
        }
    }
}
