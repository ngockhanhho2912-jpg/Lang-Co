using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace LangCo.Shop
{
    public enum ShopCategory { DanCu = 0, ThuongMai = 1, CongDong = 2, TrangTri = 3 }

    /// <summary>Một công trình trong Shop xây dựng. Sửa số liệu trong Inspector của ShopCatalog.</summary>
    [Serializable]
    public class ShopItem
    {
        [Tooltip("Mã không dấu, trùng tên file ảnh. Đừng đổi.")]
        public string id;
        public string displayName;
        [Tooltip("Tên ngắn trên THẺ shop (06/12: tên đầy đủ bị cắt chữ). Trống = dùng tên đầy đủ. " +
                 "Tên đầy đủ vẫn dùng ở popup mua, nhiệm vụ, Kho.")]
        public string shortName;
        public ShopCategory category;
        public Sprite icon;

        [Header("Mở khoá")]
        [Tooltip("Level người chơi cần đạt để mua")]
        public int requiredLevel = 1;
        [Tooltip("Hiện huy hiệu ngũ giác vàng trên thẻ")]
        public bool special;

        [Header("Giá")]
        [Tooltip("Giá bằng tiền đồng/xu (nút xanh, icon đồng xu). 0 = không bán bằng xu")]
        public long price;
        [Tooltip("Giá bằng nén vàng (nút vàng, icon nén vàng) — các công trình có huy hiệu ngũ giác")]
        public int goldPrice;
        [Tooltip("Giá xây ngay lập tức bằng nén vàng (popup mua). 0 = ẩn nút này")]
        public int instantPrice;
        [Tooltip("Thời gian xây khi mua bằng xu (giây). 0 = không hiện")]
        public int buildSeconds;

        /// <summary>Công trình bán bằng nén vàng (không có giá xu).</summary>
        public bool PaidWithGold => goldPrice > 0 && price <= 0;

        [Header("Chỉ số")]
        [Tooltip("Sao kinh nghiệm (Việc xây dựng)")]
        public int xp;
        [Tooltip("Cư dân (Dân cư)")]
        public int population;
        [Tooltip("Nhân viên (Thương mại)")]
        public int jobs;
        [Tooltip("Hạnh phúc (Cộng đồng, Trang trí)")]
        public int happiness;
        [Tooltip("Lợi nhuận mỗi lần thu (Thương mại)")]
        public long profit;
        [Tooltip("Thời gian đến khi có lợi nhuận (giây)")]
        public int profitSeconds;
        [Tooltip("XP (sao) nhận thêm mỗi lần thu lợi nhuận (Thương mại, Excel cột \"Lợi nhuận XP mỗi lượt\")")]
        public int profitXp;

        [Header("Hiển thị")]
        public string size = "2x2";
        public string rarity = "Thường";
        [Tooltip("Dân cư thường: giá nén vàng khi đã hết lượt mua bằng tiền đồng trong level (Excel tab Dân cư, cột K)")]
        public int outOfQuotaGold;

        [Header("Trên map")]
        [Tooltip("Ảnh công trình đặt trên map (Assets/Art/Buildings). Menu dựng scene tự gắn.")]
        public Sprite mapSprite;
        [Tooltip("Số ô theo 2 trục lưới, đúng hướng vẽ của ảnh: x = trục chéo lên-phải (\"/\"), y = trục chéo lên-trái (\"\\\"). " +
                 "Menu dựng scene tự điền theo bảng kích thước.")]
        public Vector2Int footprint = new Vector2Int(2, 2);
        [Tooltip("Phóng to/thu nhỏ ảnh trên map (1 = ảnh rộng đúng bằng chân móng)")]
        public float mapScale = 1f;
        [Tooltip("Dời ảnh trên map, đơn vị = bề ngang 1 ô (x sang phải, y lên trên)")]
        public Vector2 mapOffset;
        /// <summary>
        /// Hình dạng ảnh map (1 = có hình, alpha > 0,3), lưới thô mapMaskW × mapMaskH, hàng 0 = đáy ảnh.
        /// Editor tự tạo (LangCoMapMask) vì ảnh không bật Read/Write. Dùng để rễ cây không đè / không bị lấp trong hình công trình.
        /// </summary>
        [HideInInspector] public int mapMaskW, mapMaskH;
        [HideInInspector] public byte[] mapMask;

        [Tooltip("Các giai đoạn lớn dần trên map (vd. Ruộng: gieo mạ -> cấy -> lúa non -> lúa chín). Trống = 1 ảnh mapSprite")]
        public List<Sprite> growthStages = new List<Sprite>();
        [Tooltip("Thời gian mỗi giai đoạn (giây)")]
        public int growthStageSeconds = 120;

        [Header("Nâng cấp")]
        [Tooltip("Cấp 1..10 (phần tử 0 = cấp 1). Menu dựng scene nạp từ các tab \"Nâng cấp\" của \"Kinh tế trong Game.xlsx\".")]
        public List<ShopLevel> levels = new List<ShopLevel>();

        public int MaxLevel => Mathf.Max(1, levels != null ? levels.Count : 1);

        /// <summary>Chỉ số ở cấp (1..10); chưa có bảng nâng cấp thì dùng chỉ số cấp 1 của công trình.</summary>
        public ShopLevel Level(int level)
        {
            if (levels != null && levels.Count > 0) return levels[Mathf.Clamp(level, 1, levels.Count) - 1];
            return new ShopLevel { population = population, happiness = happiness, profit = profit, jobs = jobs,
                                   profitMinutes = profitSeconds / 60 };
        }
    }

    /// <summary>Chỉ số của công trình ở 1 cấp + giá nâng LÊN cấp này.</summary>
    [Serializable]
    public class ShopLevel
    {
        [Tooltip("Giá nâng lên cấp này (tiền đồng). Cấp 1 = 0")]
        public long cost;
        public int population;
        public int happiness;
        [Tooltip("Lợi nhuận mỗi lượt (Thương mại)")]
        public long profit;
        [Tooltip("Chu kỳ thu (phút, Thương mại)")]
        public int profitMinutes;
        [Tooltip("Nhân viên (Thương mại)")]
        public int jobs;
    }

    public static class ShopRules
    {
        /// <summary>
        /// Thời gian nâng cấp (giây). File Excel chưa có cột này -> TẠM dùng đúng công thức thời gian xây
        /// của tab "Kích thước" áp vào giá nâng cấp: &lt;50k 1 phút, &lt;100k 2, &lt;200k 4, &lt;500k 60, còn lại 120 phút.
        /// </summary>
        public static int UpgradeSeconds(long cost) =>
            60 * (cost < 50000 ? 1 : cost < 100000 ? 2 : cost < 200000 ? 4 : cost < 500000 ? 60 : 120);

        // ----- Lượt mua nhà dân cư bằng tiền đồng (Excel tab Level XP cột F; tab Đọc trước mục 12) -----

        /// <summary>Còn lượt mua nhà dân cư bằng tiền đồng trong level này không (GameHud gán).</summary>
        public static Func<bool> HouseQuotaLeft;

        /// <summary>Nhà dân cư thường đang hết lượt -> bán bằng nén vàng (cột K).</summary>
        public static bool UsesQuotaGold(ShopItem it) =>
            it != null && it.category == ShopCategory.DanCu && !it.PaidWithGold && it.outOfQuotaGold > 0
            && HouseQuotaLeft != null && !HouseQuotaLeft();

        /// <summary>Lúc này công trình bán bằng nén vàng (nhà vàng, hoặc nhà thường đã hết lượt).</summary>
        public static bool PaysGold(ShopItem it) => it != null && (it.PaidWithGold || UsesQuotaGold(it));

        /// <summary>Giá nén vàng hiện tại (nhà vàng / nhà hết lượt / mua ngay).</summary>
        public static int GoldCost(ShopItem it) => it.PaidWithGold ? it.goldPrice : UsesQuotaGold(it) ? it.outOfQuotaGold : it.instantPrice;
    }

    /// <summary>Giao diện riêng của từng mục (màu khung, nền thẻ...). Do menu dựng scene điền sẵn.</summary>
    [Serializable]
    public class ShopTheme
    {
        public string title;
        public Sprite frame;        // khung popup shop
        public Sprite frameSmall;   // khung popup mua
        public Sprite cardOpen;
        public Sprite cardLocked;   // để trống thì dùng cardOpen tô tối
        public Sprite pill;         // nhãn "Mua"
        public Color accent = Color.white; // chữ "Ngay lập tức", "1 phút"
    }

    public enum StatKind { Xp, Population, Jobs, Happiness, Profit, Time }

    [Serializable]
    public class ShopIcons
    {
        public Sprite coin, ingot, star, people, happy, work, time;
        [Tooltip("Nút giá: xanh = trả bằng xu, vàng = trả bằng nén vàng")]
        public Sprite buttonCoin, buttonGold;

        public Sprite Get(StatKind k)
        {
            switch (k)
            {
                case StatKind.Xp: return star;
                case StatKind.Population: return people;
                case StatKind.Jobs: return work;
                case StatKind.Happiness: return happy;
                case StatKind.Profit: return coin;
                default: return time;
            }
        }
    }

    public struct StatLine
    {
        public StatKind kind;
        public string label;
        public string value;
        public StatLine(StatKind k, string l, string v) { kind = k; label = l; value = v; }
    }

    public static class ShopFormat
    {
        static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        public static string Number(long v) => v.ToString("N0", Vi);

        /// <summary>2 chỉ số góc trên phải của thẻ (theo ảnh xem trước từng mục).</summary>
        public static List<StatLine> CardStats(ShopItem it)
        {
            var l = new List<StatLine>();
            switch (it.category)
            {
                case ShopCategory.DanCu:
                    l.Add(new StatLine(StatKind.Population, null, Number(it.population)));
                    l.Add(new StatLine(StatKind.Xp, null, Number(it.xp)));
                    break;
                case ShopCategory.ThuongMai:
                    l.Add(new StatLine(StatKind.Profit, null, Number(it.profit)));
                    l.Add(new StatLine(StatKind.Population, null, Number(it.jobs)));
                    break;
                case ShopCategory.CongDong:
                    l.Add(new StatLine(StatKind.Happiness, null, Number(it.happiness)));
                    l.Add(new StatLine(StatKind.Xp, null, Number(it.xp)));
                    break;
            }
            return l;
        }

        /// <summary>Các dòng chỉ số trong popup mua.</summary>
        public static List<StatLine> PopupRows(ShopItem it)
        {
            var l = new List<StatLine>();
            if (it.xp > 0) l.Add(new StatLine(StatKind.Xp, "Việc xây dựng", Number(it.xp)));
            switch (it.category)
            {
                case ShopCategory.DanCu:
                    l.Add(new StatLine(StatKind.Population, "Cư dân", Number(it.population)));
                    break;
                case ShopCategory.ThuongMai:
                    l.Add(new StatLine(StatKind.Jobs, "Nhân viên", Number(it.jobs)));
                    l.Add(new StatLine(StatKind.Profit, "Lợi nhuận", Number(it.profit)));
                    l.Add(new StatLine(StatKind.Time, "Thời gian đến khi có lợi nhuận", Duration(it.profitSeconds, true)));
                    break;
                default:
                    l.Add(new StatLine(StatKind.Happiness, "Hạnh phúc", Number(it.happiness)));
                    break;
            }
            return l;
        }

        /// <summary>65 -> "1 phút 5 giây"; full=false bỏ phần 0 ("1 phút").</summary>
        public static string Duration(int seconds, bool full)
        {
            if (seconds <= 0) return "0 giây";
            int h = seconds / 3600, m = seconds / 60 % 60, s = seconds % 60;
            var parts = new List<string>();
            if (h > 0) parts.Add(h + " giờ");
            if (m > 0 || (full && h > 0)) parts.Add(m + " phút");
            if (s > 0 || (full && parts.Count > 0) || parts.Count == 0) parts.Add(s + " giây");
            return string.Join(" ", parts);
        }
    }
}
