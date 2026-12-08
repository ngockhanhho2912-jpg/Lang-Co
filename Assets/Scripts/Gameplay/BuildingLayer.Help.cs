using System;
using System.Collections.Generic;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Móc cho hệ Giúp dân làng (Scripts/Help, 07/12): liệt kê công trình trên map, chặn cú chạm khi đang làm
    /// lời nhờ, giảm giá nâng cấp (lời nhờ "Nâng cấp"), làm sáng công trình đích, hệ số lợi nhuận theo Hạnh phúc.
    /// </summary>
    public partial class BuildingLayer
    {
        /// <summary>Công trình trên map nhìn từ ngoài (chỉ đọc).</summary>
        public struct MapBuilding
        {
            public ShopItem item;
            public int a, b, level;
            public Vector2Int size;
            public bool built;      // đã xây xong, không đang xây / nâng cấp
            public bool upgrading;  // đang nâng cấp (đã trả tiền)
            public bool ready;      // đang có tiền chờ thu (08/12: HELP_36)
            public Bounds bounds;   // khung ảnh trên map (toạ độ thế giới)
            public object handle;   // chính công trình đó (so sánh "cùng 1 căn" kể cả khi đã dời chỗ)
            public string vendor;   // ảnh người bán đứng ở sạp (vd. nhanvat_03), null nếu không có
            public RectInt Foot => new RectInt(a, b, size.x, size.y);
        }

        /// <summary>Hạnh phúc ≥ gốc: ×1,1; tụt quá 30%: ×0,9 (HelpManager đặt). Nhân vào lợi nhuận mỗi lượt thu.</summary>
        public static float profitMultiplier = 1f;

        /// <summary>Hạnh phúc từ Giúp dân làng: % cộng thêm vào chỉ số mặt cười (HelpManager đặt, rồi gọi RecalcStats).</summary>
        public static float happinessBonusPct;

        /// <summary>Đang làm lời nhờ cần chạm công trình: trả true = đã xử lý, không mở popup nâng cấp / thu tiền.</summary>
        [NonSerialized] public Func<MapBuilding, bool> helpTapInterceptor;

        /// <summary>Đang vẽ đường / kéo dân / chạm nhanh: chạm vào công trình không mở gì cả.</summary>
        [NonSerialized] public bool helpBlockTaps;

        /// <summary>Hệ số giá nâng cấp (lời nhờ "Nâng cấp": 0,8 = giảm 20%) cho công trình này; null = giá thường.</summary>
        [NonSerialized] public Func<MapBuilding, float> helpUpgradeFactor;

        static long ScaledProfit(long profit) => profit <= 0 ? profit : (long)Math.Round(profit * (double)profitMultiplier);

        float UpgradeFactor(Building b) => helpUpgradeFactor != null && b != null ? Mathf.Clamp(helpUpgradeFactor(ToMap(b)), 0.05f, 1f) : 1f;

        public List<MapBuilding> HelpBuildings()
        {
            var list = new List<MapBuilding>(buildings.Count);
            foreach (var b in buildings) if (b.item != null && b != ghost) list.Add(ToMap(b));
            if (moving && ghost != null && ghost.item != null) list.Add(ToMap(ghost)); // đang dời chỗ: vẫn là công trình trên map
            return list;
        }

        MapBuilding ToMap(Building b) => new MapBuilding
        {
            item = b.item, a = b.a, b = b.b, level = b.level, size = b.Size, handle = b,
            built = b.built && !b.constructing && b.upgradeTo <= 0,
            upgrading = b.upgradeTo > 0,
            ready = b.harvestReady && b.built && !b.constructing,
            vendor = b.vendor != null && b.vendor.sprite != null ? b.vendor.sprite.name : null,
            bounds = b.renderer != null ? b.renderer.bounds : new Bounds(roads.CellCorner(b.a + b.Size.x * 0.5f, b.b + b.Size.y * 0.5f), Vector3.one),
        };

        /// <summary>Công trình dưới điểm màn hình (cùng cách chọn như khi chạm mở popup).</summary>
        public MapBuilding? HelpBuildingAt(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return null;
            var b = BuildingAt(cam, screen);
            return b != null ? ToMap(b) : (MapBuilding?)null;
        }

        /// <summary>Tô màu công trình (làm sáng công trình đích); Color.white = trả lại như cũ.</summary>
        public void HelpTint(object handle, Color c)
        {
            if (handle is Building b && b.renderer != null && b != ghost) b.renderer.color = c;
        }

        /// <summary>Thử (cửa sổ Giúp dân): mọi công trình thương mại đã xây xong có tiền chờ thu ngay. Trả số công trình.</summary>
        public int HelpMakeShopsReady()
        {
            int n = 0;
            foreach (var b in buildings)
            {
                if (b.item == null || b == ghost || !b.built || b.constructing || b.item.category != ShopCategory.ThuongMai) continue;
                if (!b.harvestReady)
                {
                    if (HasGrowth(b)) continue; // ruộng: chờ lúa chín
                    b.nextProfitUtc = DateTime.UtcNow;
                    UpdateProfit(b);
                }
                if (b.harvestReady) n++;
            }
            return n;
        }

        /// <summary>Đang cầm công trình để đặt / dời chỗ (chưa bấm xác nhận).</summary>
        public bool HelpPlacing => ghost != null;

        /// <summary>Ô (a, b) thuộc đất đã mở và không có công trình nào đứng trên.</summary>
        public bool HelpCellFree(int a, int b) => roads != null && roads.IsLand(a, b) && !occupied.ContainsKey(Key(a, b));

        /// <summary>Ô (a, b) có công trình đứng trên (không tính cây / đồ trang trí nếu ignoreDecor).</summary>
        public bool HelpCellBlocked(int a, int b, bool ignoreDecor)
        {
            if (!occupied.TryGetValue(Key(a, b), out var o)) return false;
            return !(ignoreDecor && o.item != null && o.item.category == ShopCategory.TrangTri);
        }
    }
}
