using System.Collections.Generic;
using LangCo.Gameplay;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Help
{
    /// <summary>
    /// Manh mối phân biệt các nhà giống hệt nhau (người dùng 07/12: "có mấy nhà sân phơi thóc liền — mô tả thêm
    /// cạnh suối, sau nhà có cây mít, ở giữa 2 nhà gì"). Chỉ thêm khi trên map có từ 2 căn cùng loại, và chỉ nhận
    /// manh mối mà KHÔNG căn cùng loại nào khác cũng có. Thứ tự thử: cây gần nhà → cạnh suối → giữa 2 công trình →
    /// cạnh 1 công trình → căn ngoài cùng (trên / dưới / trái / phải) trong số các căn giống nhau.
    /// Hướng trên map iso: +a = xuống-trái, +b = xuống-phải → a+b lớn = phía trước (dưới màn hình), b−a lớn = bên phải.
    /// </summary>
    public static class HelpClues
    {
        const int Near = 2; // khoảng cách ô tính là "gần / cạnh"

        static bool IsTree(ShopItem it) => it != null && it.id != null && it.id.StartsWith("cay_");

        /// <summary>Khoảng trống (ô) giữa 2 khung chân móng; 1 = sát nhau.</summary>
        static int Gap(RectInt p, RectInt q)
        {
            int dx = p.xMax <= q.xMin ? q.xMin - p.xMax + 1 : q.xMax <= p.xMin ? p.xMin - q.xMax + 1 : 0;
            int dy = p.yMax <= q.yMin ? q.yMin - p.yMax + 1 : q.yMax <= p.yMin ? p.yMin - q.yMax + 1 : 0;
            return Mathf.Max(dx, dy);
        }

        /// <summary>
        /// Nhà khác mã nhưng ảnh gần như y hệt (người dùng 07/12: phải luôn có dữ kiện phụ) → coi như cùng 1 kiểu nhà.
        /// Nhà ngói chuồng trâu và nhà ngói cổng gạch: cùng tường gạch, chuồng trâu, cổng vòm, 2 cây góc sau.
        /// </summary>
        static readonly Dictionary<string, string> LookAlike = new Dictionary<string, string>
        {
            { "nha_ngoi_cong_gach", "nha_ngoi_chuong_trau" },
        };

        public static string Look(string id) => id != null && LookAlike.TryGetValue(id, out var k) ? k : id;

        static bool Same(BuildingLayer.MapBuilding m, BuildingLayer.MapBuilding t) => m.item != null && t.item != null && Look(m.item.id) == Look(t.item.id);

        static Vector2 Center(BuildingLayer.MapBuilding m) => new Vector2(m.a + m.size.x * 0.5f, m.b + m.size.y * 0.5f);

        /// <summary>"cây mít" từ "Cây mít con".</summary>
        static string TreeName(ShopItem it)
        {
            string n = (it.displayName ?? "cây").Trim();
            if (n.EndsWith(" con")) n = n.Substring(0, n.Length - 4);
            return n.Length > 0 ? char.ToLowerInvariant(n[0]) + n.Substring(1) : n;
        }

        /// <summary>Có bao nhiêu căn cùng loại với nhà này trên map (kể cả chính nó).</summary>
        public static int Copies(BuildingLayer.MapBuilding target, List<BuildingLayer.MapBuilding> all) =>
            all.FindAll(m => Same(m, target)).Count;

        /// <summary>Manh mối cho đúng căn này; "" nếu không có căn nào giống; null nếu không tìm được manh mối riêng.</summary>
        public static string For(BuildingLayer.MapBuilding target, List<BuildingLayer.MapBuilding> all, RoadLayer roads)
        {
            var twins = all.FindAll(m => Same(m, target) && !(m.a == target.a && m.b == target.b));
            if (twins.Count == 0) return "";

            // 0) sạp: ngoại hình người đứng bán (người dùng 08/12)
            if (target.vendor != null && HelpTexts.Seller.TryGetValue(target.vendor, out var seller) &&
                !twins.Exists(w => w.vendor != null && HelpTexts.Seller.TryGetValue(w.vendor, out var s2) && s2 == seller))
                return "có " + seller + " đứng bán";

            // 1) cây ngay gần nhà (sau / trước / cạnh)
            var tc = Center(target);
            foreach (var t in Sorted(target, all, m => IsTree(m.item)))
            {
                string name = TreeName(t.item);
                if (twins.Exists(w => HasNear(w, all, m => IsTree(m.item) && TreeName(m.item) == name))) continue;
                var c = Center(t);
                float depth = (c.x + c.y) - (tc.x + tc.y);
                return depth < -0.5f ? "sau nhà có " + name : depth > 0.5f ? "trước nhà có " + name : "cạnh nhà có " + name;
            }

            // 2) cạnh suối
            if (roads != null && NearStream(target, roads) && !twins.Exists(w => NearStream(w, roads)))
                return "nằm sát bờ suối";

            // 3) giữa 2 công trình (ở hai phía đối nhau)
            var nb = Sorted(target, all, m => !IsTree(m.item) && !Same(m, target));
            for (int i = 0; i < nb.Count; i++)
            for (int j = i + 1; j < nb.Count; j++)
            {
                if (Look(nb[i].item.id) == Look(nb[j].item.id)) continue;
                if (Vector2.Dot(Center(nb[i]) - tc, Center(nb[j]) - tc) >= 0f) continue; // không ở hai phía
                string x = nb[i].item.id, y = nb[j].item.id;
                if (twins.Exists(w => HasNear(w, all, m => m.item.id == x) && HasNear(w, all, m => m.item.id == y))) continue;
                return "nằm giữa " + nb[i].item.displayName + " và " + nb[j].item.displayName;
            }

            // 4) cạnh 1 công trình
            foreach (var n in nb)
            {
                string x = n.item.id;
                if (twins.Exists(w => HasNear(w, all, m => m.item.id == x))) continue;
                return "ngay cạnh " + n.item.displayName;
            }

            // 5) căn ngoài cùng trong số các căn giống nhau
            float depthT = tc.x + tc.y, sideT = tc.y - tc.x;
            if (twins.TrueForAll(w => Center(w).x + Center(w).y > depthT + 0.5f)) return "là căn ở phía trên cùng trong mấy căn giống nhau";
            if (twins.TrueForAll(w => Center(w).x + Center(w).y < depthT - 0.5f)) return "là căn ở phía dưới cùng trong mấy căn giống nhau";
            if (twins.TrueForAll(w => Center(w).y - Center(w).x > sideT + 0.5f)) return "là căn ngoài cùng bên trái trong mấy căn giống nhau";
            if (twins.TrueForAll(w => Center(w).y - Center(w).x < sideT - 0.5f)) return "là căn ngoài cùng bên phải trong mấy căn giống nhau";
            return null;
        }

        /// <summary>Công trình gần nhà (≤ 2 ô) thoả điều kiện, gần nhất trước.</summary>
        static List<BuildingLayer.MapBuilding> Sorted(BuildingLayer.MapBuilding h, List<BuildingLayer.MapBuilding> all, System.Predicate<BuildingLayer.MapBuilding> ok)
        {
            var foot = h.Foot;
            var list = all.FindAll(m => m.item != null && !(m.a == h.a && m.b == h.b) && ok(m) && Gap(foot, m.Foot) <= Near);
            list.Sort((p, q) => Gap(foot, p.Foot).CompareTo(Gap(foot, q.Foot)));
            return list;
        }

        static bool HasNear(BuildingLayer.MapBuilding h, List<BuildingLayer.MapBuilding> all, System.Predicate<BuildingLayer.MapBuilding> ok) =>
            Sorted(h, all, ok).Count > 0;

        static bool NearStream(BuildingLayer.MapBuilding h, RoadLayer roads)
        {
            var f = h.Foot;
            for (int a = f.xMin - Near; a < f.xMax + Near; a++)
            for (int b = f.yMin - Near; b < f.yMax + Near; b++)
            {
                if (a < 0 || b < 0 || a >= RoadLayer.GridSize || b >= RoadLayer.GridSize) continue;
                if (roads.StyleName(roads.GetCell(a, b)) == "suoi") return true;
            }
            return false;
        }
    }
}
