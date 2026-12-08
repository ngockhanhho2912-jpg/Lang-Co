using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using LangCo.Gameplay;
using LangCo.Shop;
using UnityEngine;
using Random = UnityEngine.Random;
using MB = LangCo.Gameplay.BuildingLayer.MapBuilding;

namespace LangCo.Help
{
    /// <summary>
    /// Chọn công trình đích, chỗ đứng nhân vật, các đường phải vẽ cho từng lời nhờ — luôn theo làng của CHÍNH người chơi:
    /// docs "Công trình nêu tên trong lời nhờ chỉ là ví dụ; game thay bằng công trình cùng loại mà người chơi đang có".
    /// Lời nhờ chỉ được sinh khi làm được thật (đủ công trình, có đường nối tới đích, đủ chỗ trống để trồng / lát...).
    /// Không bao giờ chọn công trình mua bằng nén vàng.
    /// </summary>
    public partial class HelpManager
    {
        List<MB> all;              // công trình trên map lúc lên kế hoạch
        List<Vector2Int> roadCells;
        HashSet<Vector2Int> takenCells;

        static readonly string[] FruitTrees = { "cay_khe", "cay_buoi", "cay_chuoi", "cay_mit" };

        static bool IsTree(MB m) => m.item != null && m.item.id != null && m.item.id.StartsWith("cay_");
        static bool IsFruit(string id) { if (id == null) return false; foreach (var f in FruitTrees) if (id.StartsWith(f)) return true; return false; }
        static bool Gold(MB m) => m.item != null && m.item.PaidWithGold;

        List<MB> Houses() => all.FindAll(m => m.built && m.item.category == ShopCategory.DanCu && !Gold(m));
        List<MB> Shops() => all.FindAll(m => m.built && m.item.category == ShopCategory.ThuongMai && !Gold(m) && m.item.id != "ruong");
        List<MB> Trees() => all.FindAll(m => IsTree(m));
        List<MB> Special(string id)
        {
            var l = all.FindAll(m => m.built && m.item.id == id && !Gold(m));
            if (l.Count == 0 && !missingIds.Contains(id)) missingIds.Add(id);
            return l;
        }
        /// <summary>Công trình to (thư HELP_30): mọi công trình đã xây trừ cây / trang trí.</summary>
        List<MB> Bigs() => all.FindAll(m => m.built && m.item.category != ShopCategory.TrangTri && !Gold(m));

        /// <summary>Ưu tiên đúng loại trong docs nếu người chơi có, không thì cùng nhóm.</summary>
        static List<MB> Prefer(List<MB> list, string id)
        {
            var same = list.FindAll(m => m.item.id == id);
            return same.Count > 0 ? same : list;
        }

        static T Pick<T>(List<T> l) => l[Random.Range(0, l.Count)];

        void AddTarget(Bubble b, MB m) { b.targets.Add(m.item.id); b.cells.Add(new Vector2Int(m.a, m.b)); }

        /// <summary>Căn có thể tả riêng (không lẫn với căn giống hệt).</summary>
        bool Describable(MB m) => HelpClues.For(m, all, roads) != null;

        int RoadCount() { return roadCells.Count; }

        /// <summary>Ô đất trống sát chân móng (trồng cây / lát gạch được).</summary>
        List<Vector2Int> FreeBeside(RectInt foot, bool allowRoad = false)
        {
            var l = new List<Vector2Int>();
            for (int a = foot.xMin - 1; a <= foot.xMax; a++)
            for (int c = foot.yMin - 1; c <= foot.yMax; c++)
            {
                var p = new Vector2Int(a, c);
                if (!HelpPath.Adjacent(p, foot) || !buildings.HelpCellFree(a, c)) continue;
                if (!allowRoad && roads.GetCell(a, c) != 0) continue;
                l.Add(p);
            }
            return l;
        }

        // ---------------------------------------------------------------- nhìn thấy được (người dùng 08/12)

        /// <summary>
        /// Nhân vật / con vật đứng ở ô c có bị công trình nào che không. Ảnh công trình không đọc được điểm ảnh, nên coi
        /// mỗi công trình là khối: chân móng hình thoi kéo cao tới đỉnh ảnh (cây: tán rộng bằng ảnh). Kiểm tra thân và đầu.
        /// </summary>
        bool Visible(Vector2Int c) => Visible(c, all ?? buildings.HelpBuildings());

        bool Visible(Vector2Int c, List<MB> list)
        {
            // Người dùng 08/12: phải thấy TOÀN BỘ cơ thể (cả lúc con vật nảy lên) → thử lưới 3 × 5 điểm phủ cả người,
            // từ bàn chân tới đỉnh đầu (cao 0,6 ô, rộng 0,36 ô), ô đứng có lệch nửa ô vẫn được tính.
            float w = roads.CellWidth;
            Vector3 foot = roads.CellCorner(c.x + 0.5f, c.y + 0.5f);
            float halfW = w * 0.18f, height = w * 0.6f;
            var body = Rect.MinMaxRect(foot.x - halfW, foot.y - w * 0.05f, foot.x + halfW, foot.y + height);
            int twiceN = 2 * (c.x + c.y);
            foreach (var m in list)
            {
                if (m.item == null) continue;
                // đúng cách game xếp lớp (BuildingLayer.SortingOrder theo TÂM chân móng): công trình vẽ đè lên người
                // khi tâm móng ở phía trước người
                int twiceB = 2 * (m.a + m.b) + m.size.x + m.size.y - 2;
                if (twiceB <= twiceN) continue;
                var bb = m.bounds;
                if (bb.max.x < body.xMin || bb.min.x > body.xMax || bb.max.y < body.yMin || bb.min.y > body.yMax) continue;
                for (int ix = 0; ix < 3; ix++)
                for (int iy = 0; iy < 5; iy++)
                {
                    var p = new Vector3(body.xMin + body.width * ix / 2f, body.yMin + body.height * iy / 4f, foot.z);
                    if (Covers(m, p)) return false;
                }
            }
            return true;
        }

        bool Covers(MB m, Vector3 p)
        {
            Vector3 T = roads.CellCorner(m.a, m.b), L = roads.CellCorner(m.a + m.size.x, m.b),
                    R = roads.CellCorner(m.a, m.b + m.size.y), B = roads.CellCorner(m.a + m.size.x, m.b + m.size.y);
            if (L.x > R.x) { var t = L; L = R; R = t; }
            // bề ngang: cả chân móng lẫn phần ảnh chìa ra (mái hiên, tán cây) — chỉ chừa 4% mép ảnh trong suốt
            float x0 = Mathf.Min(L.x, m.bounds.min.x + m.bounds.size.x * 0.04f);
            float x1 = Mathf.Max(R.x, m.bounds.max.x - m.bounds.size.x * 0.04f);
            if (p.x < x0 || p.x > x1) return false;
            float low, top;
            if (p.x < L.x || p.x > R.x) { low = Mathf.Min(L.y, R.y); top = m.bounds.max.y; }
            else
            {
                low = p.x <= B.x ? Mathf.Lerp(L.y, B.y, Inv(L.x, B.x, p.x)) : Mathf.Lerp(B.y, R.y, Inv(B.x, R.x, p.x));
                float edge = p.x <= T.x ? Mathf.Lerp(L.y, T.y, Inv(L.x, T.x, p.x)) : Mathf.Lerp(T.y, R.y, Inv(T.x, R.x, p.x));
                top = edge + Mathf.Max(0f, m.bounds.max.y - T.y);
            }
            return p.y >= low && p.y <= top;
        }

        /// <summary>
        /// Bong bóng đã lưu (hoặc làng vừa xây thêm nhà che mất): nhân vật / con vật đang bị che thì dời sang ô thoáng
        /// gần nhất. Ai phải vẽ đường từ đó thì chỉ dời dọc theo đường đã xây (vẫn nối được tới đích).
        /// </summary>
        void FixSpots(Bubble b)
        {
            all = buildings.HelpBuildings();
            takenCells = new HashSet<Vector2Int>();
            foreach (var o in state.bubbles)
            {
                if (o == b) continue;
                takenCells.Add(new Vector2Int(o.ca, o.cb));
                foreach (var ac in o.actors) takenCells.Add(new Vector2Int(ac.ca, ac.cb));
            }
            var moved = Relocate(new Vector2Int(b.ca, b.cb), b.legs.Exists(l => l.actor < 0));
            if (moved.HasValue) { b.ca = moved.Value.x; b.cb = moved.Value.y; takenCells.Add(moved.Value); }
            for (int i = 0; i < b.actors.Count; i++)
            {
                int k = i;
                var m2 = Relocate(new Vector2Int(b.actors[i].ca, b.actors[i].cb), b.legs.Exists(l => l.actor == k));
                if (m2.HasValue) { b.actors[i].ca = m2.Value.x; b.actors[i].cb = m2.Value.y; takenCells.Add(m2.Value); }
            }
        }

        Vector2Int? Relocate(Vector2Int c, bool road)
        {
            bool Ok(Vector2Int p) => Free(p) && (!road || (HelpPath.Walkable(roads, p.x, p.y, false) && !HelpPath.IsWater(roads, p.x, p.y)));
            if (Ok(c)) return c;
            if (road)
            {
                // tìm dọc đường đã xây (BFS) để vẫn nối được tới đích
                var seen = new HashSet<Vector2Int> { c };
                var q = new Queue<Vector2Int>();
                foreach (var s in HelpPath.Around(roads, c, false)) if (seen.Add(s)) q.Enqueue(s);
                var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
                while (q.Count > 0 && seen.Count < 4000)
                {
                    var p = q.Dequeue();
                    if (Ok(p)) return p;
                    foreach (var d in dirs) { var n = p + d; if (HelpPath.Walkable(roads, n.x, n.y, false) && seen.Add(n)) q.Enqueue(n); }
                }
                return null;
            }
            for (int r = 1; r <= 8; r++)
                for (int a = c.x - r; a <= c.x + r; a++)
                    for (int b2 = c.y - r; b2 <= c.y + r; b2++)
                    {
                        var p = new Vector2Int(a, b2);
                        if (Mathf.Max(Mathf.Abs(a - c.x), Mathf.Abs(b2 - c.y)) == r && Ok(p)) return p;
                    }
            return null;
        }

        static float Inv(float a, float b, float x) => Mathf.Abs(b - a) < 1e-5f ? 0f : Mathf.Clamp01((x - a) / (b - a));

        /// <summary>Ô lát gạch được quanh công trình: sát bên hoặc ngay dưới (người dùng 08/12: lát được cả dưới công trình).</summary>
        List<Vector2Int> BrickSpots(RectInt foot)
        {
            var l = new List<Vector2Int>();
            for (int a = foot.xMin - 1; a <= foot.xMax; a++)
            for (int c = foot.yMin - 1; c <= foot.yMax; c++)
            {
                if (!roads.IsLand(a, c) || HelpPath.IsWater(roads, a, c) || roads.StyleName(roads.GetCell(a, c)) == "gach") continue;
                l.Add(new Vector2Int(a, c));
            }
            return l;
        }

        // ---------------------------------------------------------------- tên + xưng hô

        /// <summary>Tên công trình; có căn giống hệt thì thêm dữ kiện phụ trong ngoặc (sạp: người đứng bán).</summary>
        string NameClue(Bubble b, int i)
        {
            var list = buildings.HelpBuildings();
            var m = Find(b, i, list);
            if (!m.HasValue) return Name(b, i);
            string clue = HelpClues.For(m.Value, list, roads);
            if (string.IsNullOrEmpty(clue)) return m.Value.item.displayName;
            if (m.Value.item.category != ShopCategory.DanCu)
                clue = clue.Replace("sau nhà", "phía sau").Replace("trước nhà", "phía trước").Replace("cạnh nhà", "bên cạnh");
            return $"{m.Value.item.displayName} ({clue})";
        }

        /// <summary>Ông cụ / bà cụ: xưng cháu với người chơi; mọi nhân vật khác xưng tôi – bạn (người dùng 08/12).</summary>
        static bool Elderly(Bubble b) => b != null && b.npc != null && (b.npc.Contains("ba_cu") || b.npc.Contains("ong_cu"));

        static string Talk(Bubble b, string s)
        {
            if (string.IsNullOrEmpty(s) || Elderly(b)) return s;
            s = Regex.Replace(s, @"(?<![Cc]on )\bcháu\b", "bạn");
            s = Regex.Replace(s, @"(?<![Cc]on )\bCháu\b", "Bạn");
            return s;
        }

        // ---------------------------------------------------------------- chỗ đứng

        bool Free(Vector2Int c) => !takenCells.Contains(c) && !buildings.HelpCellBlocked(c.x, c.y, false) && roads.IsLand(c.x, c.y) && Visible(c);

        /// <summary>Ô đứng gần công trình (≤ maxD), ưu tiên đường; dùng cho lời nhờ không cần vẽ.</summary>
        bool StandNear(Bubble b, RectInt foot, int minD, int maxD)
        {
            var road = new List<Vector2Int>();
            var land = new List<Vector2Int>();
            for (int a = foot.xMin - maxD; a < foot.xMax + maxD; a++)
            for (int c = foot.yMin - maxD; c < foot.yMax + maxD; c++)
            {
                var p = new Vector2Int(a, c);
                int d = HelpPath.Dist(p, foot);
                if (d < minD || d > maxD || !Free(p)) continue;
                if (HelpPath.Walkable(roads, a, c, false) && !HelpPath.IsWater(roads, a, c)) road.Add(p);
                else if (roads.GetCell(a, c) == 0) land.Add(p);
            }
            var pick = road.Count > 0 ? road : land;
            if (pick.Count == 0) return false;
            var s = Pick(pick);
            b.ca = s.x; b.cb = s.y; takenCells.Add(s);
            return true;
        }

        /// <summary>Ô đường bất kỳ (lời nhờ không cần công trình: đào suối, chạm nhanh khắp làng).</summary>
        bool StandAnywhere(Bubble b)
        {
            var l = roadCells.FindAll(c => Free(c) && !HelpPath.IsWater(roads, c.x, c.y));
            if (l.Count == 0)
            {
                var houses = Bigs();
                if (houses.Count == 0) return false;
                return StandNear(b, Pick(houses).Foot, 1, 3);
            }
            var s = Pick(l); b.ca = s.x; b.cb = s.y; takenCells.Add(s);
            return true;
        }

        /// <summary>
        /// Ô đường cách đích một quãng (đo theo đường đi) để vẽ: ưu tiên 6–25 ô, ít nhất 3. goal = ô kết thúc hợp lệ.
        /// Có đường nối chắc chắn (BFS ngược từ đích).
        /// </summary>
        Vector2Int? StartFar(Func<Vector2Int, bool> goal, bool brick, int min = 6, int max = 25)
        {
            var dist = new Dictionary<Vector2Int, int>();
            var q = new Queue<Vector2Int>();
            foreach (var c in roadCells) if (HelpPath.Walkable(roads, c.x, c.y, brick) && goal(c)) { dist[c] = 0; q.Enqueue(c); }
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var d in dirs)
                {
                    var n = c + d;
                    if (dist.ContainsKey(n) || !HelpPath.Walkable(roads, n.x, n.y, brick)) continue;
                    if (HelpPath.IsWater(roads, n.x, n.y)) continue; // 08/12: không lội suối giữa đường (qua suối = đi cầu)
                    dist[n] = dist[c] + 1; q.Enqueue(n);
                }
            }
            var good = new List<Vector2Int>(); var ok = new List<Vector2Int>();
            foreach (var kv in dist)
            {
                if (!Free(kv.Key) || HelpPath.IsWater(roads, kv.Key.x, kv.Key.y)) continue;
                if (kv.Value >= min && kv.Value <= max) good.Add(kv.Key);
                else if (kv.Value >= 3) ok.Add(kv.Key);
            }
            var pick = good.Count > 0 ? good : ok;
            if (pick.Count == 0) return null;
            return Pick(pick);
        }

        /// <summary>Ô đường sát công trình (nhân vật đứng ở cửa, bắt đầu vẽ từ đây).</summary>
        Vector2Int? StartBeside(MB m, bool brick)
        {
            var l = HelpPath.RoadsBeside(roads, m.Foot, brick).FindAll(c => Free(c) && !HelpPath.IsWater(roads, c.x, c.y));
            if (l.Count == 0) l = HelpPath.RoadsBeside(roads, m.Foot, brick).FindAll(Free);
            return l.Count > 0 ? Pick(l) : (Vector2Int?)null;
        }

        Func<Vector2Int, bool> Beside(MB m) { var f = m.Foot; return c => HelpPath.Adjacent(c, f); }
        Func<Vector2Int, bool> Stream() => c => HelpPath.NextToWater(roads, c);

        bool Reach(Vector2Int start, List<Func<Vector2Int, bool>> goals, bool brick) =>
            HelpPath.Chain(roads, HelpPath.Around(roads, start, brick), goals, brick) != null;

        // ---------------------------------------------------------------- kế hoạch từng lời nhờ

        /// <summary>Lên kế hoạch; null = được, còn lại là lý do chưa sinh được (ghi Console khi thử).</summary>
        string Plan(HelpQuest q, Bubble b)
        {
            missingIds.Clear();
            string why = PlanCore(q, b);
            // 08/12: nói rõ thiếu công trình cộng đồng nào (vd. HELP_48 cần Cổng làng, Đình làng, Miếu, Giếng làng)
            if (why != null && missingIds.Count > 0 && (why.StartsWith("chưa có công trình") || why.StartsWith("cần có")))
            {
                var names = new List<string>();
                foreach (var id in missingIds)
                {
                    string n = ItemName(id);
                    bool gold = all.Exists(m => m.item != null && m.item.id == id && Gold(m));
                    if (!names.Contains(n)) names.Add(gold ? n + " (căn mua bằng nén vàng không tính)" : n);
                }
                why = "cần xây " + string.Join(", ", names);
            }
            return why;
        }

        readonly List<string> missingIds = new List<string>();
        LangCo.Shop.ShopCatalog shopCat;

        string ItemName(string id)
        {
            if (shopCat == null) { var ss = FindFirstObjectByType<SaveSystem>(); if (ss != null) shopCat = ss.catalog; }
            if (shopCat != null) { var it = shopCat.items.Find(x => x != null && x.id == id); if (it != null) return it.displayName; }
            return id;
        }

        string PlanCore(HelpQuest q, Bubble b)

        {
            all = buildings.HelpBuildings();
            roadCells = new List<Vector2Int>();
            for (int a = 0; a < RoadLayer.GridSize; a++)
            for (int c = 0; c < RoadLayer.GridSize; c++)
                if (roads.GetCell(a, c) != 0 && HelpPath.Walkable(roads, a, c, false)) roadCells.Add(new Vector2Int(a, c));
            takenCells = new HashSet<Vector2Int>();
            foreach (var o in state.bubbles) { takenCells.Add(new Vector2Int(o.ca, o.cb)); foreach (var ac in o.actors) takenCells.Add(new Vector2Int(ac.ca, ac.cb)); }

            if (q.actions.Contains(HelpAction.VD) && RoadCount() < catalog.minRoadCellsForDraw)
                return $"cần ít nhất {catalog.minRoadCellsForDraw} ô đường đã xây (đang có {RoadCount()})";

            switch (q.id)
            {
                // ---------------- Kéo dân
                case "HELP_01": return PlanDrag(b, "sap_rau_tuoi", 2);
                case "HELP_20": return PlanDrag(b, "hang_ruou", 3);

                // ---------------- Trồng cây
                case "HELP_02": return PlanTrees(b, "nha_tranh_san_phoi", 1, false);
                case "HELP_09": return PlanTrees(b, "nha_ngoi_vuon_rau", 2, false);
                case "HELP_14": return PlanTrees(b, "nha_ngoi_phoi_thoc", 2, false);
                case "HELP_28": return PlanTrees(b, "nha_vuon_cay_trai", 3, true);
                case "HELP_43": return PlanTreesRoad(b);
                case "HELP_38": return PlanStreamSide(b);

                // ---------------- Lát gạch
                case "HELP_13": return PlanBricks(b, Prefer(Shops(), "chum"), 4);
                case "HELP_32": return PlanBricks(b, Special("dinh_lang"), 8);
                case "HELP_16": return PlanBrickPath(b);

                // ---------------- Đào suối
                case "HELP_06": b.count = 5; return StandAnywhere(b) ? null : "không có chỗ đứng";

                // ---------------- Nâng cấp
                case "HELP_21": return PlanUpgrade(b, 1);
                case "HELP_39": return PlanUpgrade(b, 2);

                // ---------------- Thu tiền
                case "HELP_36":
                {
                    // 08/12: chỉ xuất hiện khi đã có đủ 5 sạp đang có tiền chờ thu
                    var shops = Shops().FindAll(m => m.ready);
                    if (shops.Count < 5) return $"cần 5 công trình thương mại đang có tiền chờ thu (đang có {shops.Count})";
                    b.count = 5; b.seconds = 10f;
                    return StandNear(b, Pick(shops).Foot, 1, 3) ? null : "không có chỗ đứng";
                }

                // ---------------- Di chuyển
                case "HELP_41":
                {
                    var trees = Trees();
                    var pairs = new List<(MB house, MB tree)>();
                    foreach (var h in Houses())
                        foreach (var t in trees)
                            if (HelpPath.Dist(new Vector2Int(t.a, t.b), h.Foot) <= 1) pairs.Add((h, t));
                    if (pairs.Count == 0) return "chưa có cây nào mọc sát nhà dân";
                    var p = Pick(pairs);
                    AddTarget(b, p.house); AddTarget(b, p.tree);
                    return StandNear(b, p.house.Foot, 1, 3) ? null : "không có chỗ đứng";
                }

                // ---------------- Chạm đúng nhà
                case "HELP_04": return PlanTapHouses(b, Houses(), 1);
                case "HELP_10": return PlanTapHouses(b, Houses(), 2);
                case "HELP_30": return PlanTapHouses(b, Bigs(), 3);

                // ---------------- Chạm nhanh
                case "HELP_03": return PlanCritters(b, Prefer(Houses(), "nha_tranh_san_phoi"), 3, 15f);
                case "HELP_05": return PlanCritters(b, Prefer(Houses(), "nha_tranh_chuong_ga"), 5, 20f);
                case "HELP_23": return PlanCritters(b, Prefer(Shops(), "hang_gia_cam"), 6, 20f);
                case "HELP_27": return PlanCritters(b, Prefer(Shops(), "hang_vai"), 5, 20f);
                case "HELP_18": return PlanHiders(b, 3, 30f);
                case "HELP_44": return PlanHiders(b, 5, 45f);
                case "HELP_25":
                {
                    var trees = Trees().FindAll(t => t.built);
                    if (trees.Count == 0) return "chưa có cây nào";
                    var t0 = Pick(trees);
                    AddTarget(b, t0);
                    b.count = 5;
                    return StandNear(b, t0.Foot, 1, 3) ? null : "không có chỗ đứng";
                }

                // ---------------- Ghép
                case "HELP_35": return PlanTapThenDraw(b);
                case "HELP_37": return PlanFindThenDraw(b);

                // ---------------- Vẽ đường
                case "HELP_07": return DrawToHouse(b, "nha_tranh_gian_bau");
                case "HELP_22": return DrawToHouse(b, "nha_ngoi_chuong_trau");
                case "HELP_08": return DrawFarTo(b, Prefer(Shops(), "sap_rau_cu"), shortest: true);
                case "HELP_15": return DrawFarTo(b, Special("ao_lang"));
                case "HELP_42": return DrawFarTo(b, Special("ao_lang"));
                case "HELP_45": { var r = DrawFarTo(b, Special("dinh_lang")); b.seconds = 15f; return r; }
                case "HELP_12": return DrawToStream(b, 1);
                case "HELP_46": return DrawToStream(b, 2);
                case "HELP_11": { var r = DrawFrom(b, Special("cong_lang"), new[] { Shops() }); if (r == null) b.legs[0].anyShop = true; return r; }
                case "HELP_31": return DrawFrom(b, Special("cong_lang"), new[] { Special("dinh_lang") });
                case "HELP_19": return DrawFrom(b, Special("gieng_lang"), new[] { Prefer(Houses(), "nha_ngoi_chu_l") });
                case "HELP_17": return DrawFrom(b, Prefer(Shops(), "dieu_cay"), new[] { Prefer(Houses(), "nha_ngoi_tuong_hoa") });
                case "HELP_24": return DrawFrom(b, Houses(), new[] { Prefer(Houses(), "nha_ngoi_chu_l") });
                case "HELP_26": return DrawFrom(b, Houses(), new[] { Special("mieu") }, shortest: true);
                case "HELP_29": return DrawFrom(b, Houses(), new[] { Prefer(Houses(), "nha_ngoi_tuong_hoa") });
                case "HELP_33": return DrawFrom(b, Special("cong_lang"), new[] { Special("ao_lang"), Special("gieng_lang") });
                case "HELP_40": return DrawFarVia(b, Shops(), 3);
                case "HELP_47": return DrawFrom(b, Houses(), new[] { Prefer(Shops(), "sap_hoa_qua"), Houses() });
                case "HELP_48": return DrawFrom(b, Special("cong_lang"), new[] { Special("dinh_lang"), Special("mieu"), Special("gieng_lang") }, brick: true);
                case "HELP_34": return DrawMany(b, Special("ao_lang"), 3, "Animals/vit", true);
                case "HELP_49": return PlanBirthday(b);
                case "HELP_50": return PlanStorm(b);
            }
            return "lời nhờ chưa được làm";
        }

        // ---------------------------------------------------------------- Kéo dân

        string PlanDrag(Bubble b, string prefer, int n)
        {
            var shops = Prefer(Shops(), prefer);
            if (shops.Count == 0) return "chưa có công trình thương mại";
            var t = Pick(shops);
            AddTarget(b, t);
            b.count = n;
            return StandNear(b, t.Foot, 1, 3) ? null : "không có chỗ đứng";
        }

        // ---------------------------------------------------------------- Trồng cây

        string PlanTrees(Bubble b, string prefer, int n, bool fruit)
        {
            var houses = Prefer(Houses(), prefer).FindAll(h => FreeBeside(h.Foot).Count >= n);
            if (houses.Count == 0) return $"không có nhà dân nào còn {n} ô đất trống sát bên để trồng cây";
            var h0 = Pick(houses);
            AddTarget(b, h0);
            b.count = n; b.fruit = fruit;
            return StandNear(b, h0.Foot, 1, 3) ? null : "không có chỗ đứng";
        }

        /// <summary>Đường từ Cổng làng tới Đình làng (trên các ô đường đã xây).</summary>
        List<Vector2Int> GateToTemple()
        {
            var g = Special("cong_lang"); var d = Special("dinh_lang");
            if (g.Count == 0 || d.Count == 0) return null;
            var gf = g[0].Foot; var df = d[0].Foot;
            return HelpPath.Shortest(roads, HelpPath.RoadsBeside(roads, gf, false), c => HelpPath.Adjacent(c, df), false);
        }

        string PlanTreesRoad(Bubble b)
        {
            var g = Special("cong_lang"); var d = Special("dinh_lang");
            if (g.Count == 0 || d.Count == 0) return "cần có Cổng làng và Đình làng";
            var path = GateToTemple();
            if (path == null) return "chưa có đường nối Cổng làng tới Đình làng";
            var free = new HashSet<Vector2Int>();
            foreach (var c in path)
                for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
                {
                    var p = new Vector2Int(c.x + i, c.y + j);
                    if (buildings.HelpCellFree(p.x, p.y) && roads.GetCell(p.x, p.y) == 0) free.Add(p);
                }
            if (free.Count < 6) return "dọc đường Cổng làng – Đình làng không còn đủ 6 ô đất trống";
            AddTarget(b, g[0]); AddTarget(b, d[0]);
            b.count = 6;
            return StandNear(b, g[0].Foot, 1, 3) ? null : "không có chỗ đứng";
        }

        /// <summary>Ô bờ suối trồng cây được: nền đất / rơm (hoặc ô trống — rải đất rồi trồng), không có công trình.</summary>
        bool TreeGround(Vector2Int p)
        {
            string s = roads.StyleName(roads.GetCell(p.x, p.y));
            return s == "dat" || s == "rom" || s == "";
        }

        string PlanStreamSide(Bubble b)
        {
            // 08/12: cây chỉ trồng trên nền đất / rơm, không trên gạch → cần 2 ô bờ cho cây + 2 ô bờ khác lát gạch
            var trees = new List<Vector2Int>(); int bricks = 0;
            for (int a = 0; a < RoadLayer.GridSize; a++)
            for (int c = 0; c < RoadLayer.GridSize; c++)
            {
                var p = new Vector2Int(a, c);
                if (!buildings.HelpCellFree(a, c) || !HelpPath.NextToWater(roads, p)) continue;
                string s = roads.StyleName(roads.GetCell(a, c));
                if (s == "gach" || s == "cau_tre" || s == "bo_dat") continue;
                if (TreeGround(p)) trees.Add(p);
                bricks++;
            }
            if (trees.Count < 2 || bricks < 4) return "chưa có suối, hoặc bờ suối không còn 4 ô đất / rơm trống (2 trồng cây, 2 lát gạch)";
            b.count = 2;
            var s0 = Pick(trees);
            var foot = new RectInt(s0.x, s0.y, 1, 1);
            return StandNear(b, foot, 1, 3) ? null : "không có chỗ đứng";
        }

        // ---------------------------------------------------------------- Lát gạch

        string PlanBricks(Bubble b, List<MB> list, int n)
        {
            var ok = list.FindAll(m => BrickSpots(m.Foot).Count >= n);
            if (ok.Count == 0) return list.Count == 0 ? "chưa có công trình đích" : $"quanh công trình đích không còn {n} ô để lát gạch";
            var t = Pick(ok);
            AddTarget(b, t);
            b.count = n;
            return StandNear(b, t.Foot, 1, 3) ? null : "không có chỗ đứng";
        }

        string PlanBrickPath(Bubble b)
        {
            var ao = Special("ao_lang");
            if (ao.Count == 0) return "cần có Ao làng";
            var houses = Prefer(Houses(), "nha_ngoi_co_vai_tuong");
            houses = houses.FindAll(h => HelpPath.Dist(new Vector2Int(h.a, h.b), ao[0].Foot) >= 4 &&
                                         HelpPath.Shortest(roads, HelpPath.RoadsBeside(roads, h.Foot, true), Beside(ao[0]), true) == null);
            if (houses.Count == 0) return "không có nhà nào hợp (đã có đường gạch nối tới Ao làng, hoặc ở quá sát ao)";
            var h0 = Pick(houses);
            AddTarget(b, h0); AddTarget(b, ao[0]);
            b.count = 6;
            return StandNear(b, h0.Foot, 1, 3) ? null : "không có chỗ đứng";
        }

        // ---------------------------------------------------------------- Nâng cấp

        string PlanUpgrade(Bubble b, int n)
        {
            var houses = Houses().FindAll(h => h.built && h.level < h.item.MaxLevel);
            var ids = new List<MB>();
            while (ids.Count < n && houses.Count > 0)
            {
                var h = Pick(houses);
                houses.Remove(h);
                if (!Describable(h)) continue;
                ids.Add(h);
            }
            if (ids.Count < n) return $"cần {n} nhà dân chưa đạt cấp tối đa";
            foreach (var h in ids) AddTarget(b, h);
            b.count = n;
            return StandNear(b, ids[0].Foot, 1, 3) ? null : "không có chỗ đứng";
        }

        // ---------------------------------------------------------------- Chạm đúng nhà

        /// <summary>Chọn n công trình khác loại, mỗi căn tả riêng được (căn giống hệt: có manh mối).</summary>
        string PlanTapHouses(Bubble b, List<MB> list, int n)
        {
            var ok = list.FindAll(Describable);
            var ids = new List<string>();
            foreach (var h in ok) if (!ids.Contains(HelpClues.Look(h.item.id))) ids.Add(HelpClues.Look(h.item.id));
            if (ids.Count < n) return $"cần {n} công trình khác loại (đang có {ids.Count} loại tả được)";
            for (int i = 0; i < n; i++)
            {
                int k = Random.Range(0, ids.Count);
                var same = ok.FindAll(h => HelpClues.Look(h.item.id) == ids[k]);
                AddTarget(b, Pick(same));
                ids.RemoveAt(k);
            }
            // đứng xa nhà mình một chút (đứng ngay cửa thì lộ đáp án)
            return StandAwayFromTargets(b) ? null : "không có chỗ đứng";
        }

        bool StandAwayFromTargets(Bubble b)
        {
            var feet = new List<RectInt>();
            for (int i = 0; i < b.targets.Count; i++) { var m = Find(b, i, all); if (m.HasValue) feet.Add(m.Value.Foot); }
            var l = roadCells.FindAll(c => Free(c) && !HelpPath.IsWater(roads, c.x, c.y) && feet.TrueForAll(f => HelpPath.Dist(c, f) >= 3));
            if (l.Count == 0)
            {
                foreach (var m in all)
                {
                    for (int a = m.a - 2; a < m.a + m.size.x + 2; a++)
                    for (int c = m.b - 2; c < m.b + m.size.y + 2; c++)
                    {
                        var p = new Vector2Int(a, c);
                        if (Free(p) && roads.GetCell(a, c) == 0 && feet.TrueForAll(f => HelpPath.Dist(p, f) >= 3)) l.Add(p);
                    }
                    if (l.Count > 40) break;
                }
            }
            if (l.Count == 0) return false;
            var s = Pick(l); b.ca = s.x; b.cb = s.y; takenCells.Add(s);
            return true;
        }

        // ---------------------------------------------------------------- Chạm nhanh

        string PlanCritters(Bubble b, List<MB> list, int n, float seconds)
        {
            if (list.Count == 0) return "chưa có công trình đích";
            var t = Pick(list);
            AddTarget(b, t);
            b.count = n; b.seconds = seconds;
            return StandNear(b, t.Foot, 1, 3) ? null : "không có chỗ đứng";
        }

        /// <summary>Chỗ nấp: góc bên của nhà / cây (lộ nửa người); các chỗ cách nhau.</summary>
        List<Vector2Int> HideSpots(int n, Vector2Int? near = null)
        {
            var spots = new List<Vector2Int>();
            var hosts = all.FindAll(m => m.built && (m.item.category != ShopCategory.TrangTri || IsTree(m)));
            for (int i = hosts.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (hosts[i], hosts[j]) = (hosts[j], hosts[i]); }
            if (near.HasValue) hosts.Sort((x, y) => HelpPath.Dist(near.Value, x.Foot).CompareTo(HelpPath.Dist(near.Value, y.Foot)));
            foreach (var m in hosts)
            {
                var f = m.Foot;
                var cands = new[] { new Vector2Int(f.xMax, f.yMin - 1), new Vector2Int(f.xMin - 1, f.yMax), new Vector2Int(f.xMin - 1, f.yMin), new Vector2Int(f.xMin, f.yMin - 1) };
                foreach (var c in cands)
                {
                    if (!buildings.HelpCellFree(c.x, c.y) || HelpPath.IsWater(roads, c.x, c.y) || takenCells.Contains(c)) continue;
                    if (spots.Exists(s => Mathf.Abs(s.x - c.x) + Mathf.Abs(s.y - c.y) < 3)) continue;
                    spots.Add(c); takenCells.Add(c);
                    break;
                }
                if (spots.Count >= n) break;
            }
            return spots;
        }

        string PlanHiders(Bubble b, int n, float seconds)
        {
            if (!StandAnywhere(b)) return "không có chỗ đứng";
            var spots = HideSpots(n, new Vector2Int(b.ca, b.cb));
            if (spots.Count < n) return $"làng chưa đủ {n} chỗ nấp (góc nhà / gốc cây còn trống)";
            bool roosters = b.quest == "HELP_44";
            int k = 0;
            foreach (var s in spots)
                b.actors.Add(new Actor { sprite = roosters ? "Animals/ga_trong" : HideSprite(k++), animal = roosters, ca = s.x, cb = s.y, hidden = true });
            b.count = n; b.seconds = seconds;
            return null;
        }

        static string HideSprite(int i) => i % 2 == 0 ? "Help/Hide/tre_trai" : "Help/Hide/tre_vang";

        // ---------------------------------------------------------------- Vẽ đường

        string DrawToHouse(Bubble b, string prefer)
        {
            var houses = Prefer(Houses(), prefer);
            if (houses.Count == 0) return "chưa có nhà dân";
            for (int tries = 0; tries < 6 && houses.Count > 0; tries++)
            {
                var h = Pick(houses); houses.Remove(h);
                var s = StartFar(Beside(h), false);
                if (s == null) continue;
                AddTarget(b, h);
                Stand(b, s.Value);
                b.legs.Add(new Leg { actor = -1, end = 0 });
                return null;
            }
            return "không có nhà dân nào có đường nối tới";
        }

        string DrawFarTo(Bubble b, List<MB> list, bool shortest = false)
        {
            if (list.Count == 0) return "chưa có công trình đích";
            var cands = new List<MB>(list);
            while (cands.Count > 0)
            {
                var t = Pick(cands); cands.Remove(t);
                var s = StartFar(Beside(t), false);
                if (s == null) continue;
                AddTarget(b, t);
                Stand(b, s.Value);
                b.legs.Add(new Leg { actor = -1, end = 0, shortest = shortest });
                return null;
            }
            return "chưa có đường nối tới công trình đích";
        }

        string DrawToStream(Bubble b, int n)
        {
            var s0 = StartFar(Stream(), false, 4, 20);
            if (s0 == null) return "chưa có suối, hoặc chưa có đường dẫn tới bờ suối";
            Stand(b, s0.Value);
            b.legs.Add(new Leg { actor = -1, toStream = true });
            for (int i = 1; i < n; i++)
            {
                var s = StartFar(Stream(), false, 4, 20);
                if (s == null) return "không đủ chỗ cho con trâu thứ hai";
                takenCells.Add(s.Value);
                b.actors.Add(new Actor { sprite = b.npc, animal = b.animal, ca = s.Value.x, cb = s.Value.y });
                b.legs.Add(new Leg { actor = b.actors.Count - 1, toStream = true });
            }
            return null;
        }

        /// <summary>Đứng ở cửa 1 công trình (from), vẽ lần lượt qua các chặng (mỗi chặng chọn 1 công trình trong danh sách).</summary>
        string DrawFrom(Bubble b, List<MB> from, List<MB>[] stops, bool shortest = false, bool brick = false)
        {
            if (from.Count == 0) return "chưa có công trình xuất phát";
            foreach (var s in stops) if (s.Count == 0) return "chưa có công trình đích";
            for (int tries = 0; tries < 8; tries++)
            {
                var f = Pick(from);
                var chosen = new List<MB>();
                bool bad = false;
                foreach (var s in stops)
                {
                    var c = s.FindAll(m => !(m.a == f.a && m.b == f.b) && !chosen.Exists(x => x.a == m.a && x.b == m.b));
                    if (c.Count == 0) { bad = true; break; }
                    chosen.Add(Pick(c));
                }
                if (bad) continue;
                var start = StartBeside(f, brick);
                if (start == null) continue;
                var goals = new List<Func<Vector2Int, bool>>();
                foreach (var m in chosen) goals.Add(Beside(m));
                if (!Reach(start.Value, goals, brick)) continue;
                AddTarget(b, f);
                foreach (var m in chosen) AddTarget(b, m);
                Stand(b, start.Value);
                var leg = new Leg { actor = -1, end = chosen.Count, shortest = shortest, brick = brick };
                for (int i = 1; i < chosen.Count; i++) leg.via.Add(i);
                b.legs.Add(leg);
                return null;
            }
            return brick ? "chưa có đường gạch liền mạch nối các công trình" : "chưa có đường nối các công trình";
        }

        /// <summary>HELP_40: đi một vòng qua 3 công trình thương mại khác nhau.</summary>
        string DrawFarVia(Bubble b, List<MB> shops, int n)
        {
            var kinds = new List<string>();
            foreach (var s in shops) if (!kinds.Contains(s.item.id)) kinds.Add(s.item.id);
            if (kinds.Count < n) return $"cần {n} loại công trình thương mại";
            for (int tries = 0; tries < 8; tries++)
            {
                var pick = new List<MB>();
                var left = new List<string>(kinds);
                for (int i = 0; i < n; i++) { var id = Pick(left); left.Remove(id); pick.Add(Pick(shops.FindAll(s => s.item.id == id))); }
                var start = StartFar(Beside(pick[0]), false, 3, 15);
                if (start == null) continue;
                var goals = new List<Func<Vector2Int, bool>>();
                foreach (var m in pick) goals.Add(Beside(m));
                if (!Reach(start.Value, goals, false)) continue;
                foreach (var m in pick) AddTarget(b, m);
                Stand(b, start.Value);
                var leg = new Leg { actor = -1, end = n - 1 };
                for (int i = 0; i < n - 1; i++) leg.via.Add(i);
                b.legs.Add(leg);
                return null;
            }
            return "chưa có đường nối 3 công trình thương mại";
        }

        /// <summary>Nhiều con vật / người, mỗi con 1 đường về cùng 1 đích.</summary>
        string DrawMany(Bubble b, List<MB> list, int n, string sprite, bool animal)
        {
            if (list.Count == 0) return "chưa có công trình đích";
            var t = Pick(list);
            var s0 = StartFar(Beside(t), false, 4, 20);
            if (s0 == null) return "chưa có đường nối tới công trình đích";
            AddTarget(b, t);
            Stand(b, s0.Value);
            b.legs.Add(new Leg { actor = -1, end = 0 });
            for (int i = 1; i < n; i++)
            {
                var s = StartFar(Beside(t), false, 4, 20);
                if (s == null) return "không đủ chỗ đứng cho cả đàn";
                takenCells.Add(s.Value);
                b.actors.Add(new Actor { sprite = sprite, animal = animal, ca = s.Value.x, cb = s.Value.y });
                b.legs.Add(new Leg { actor = b.actors.Count - 1, end = 0 });
            }
            return null;
        }

        void Stand(Bubble b, Vector2Int s) { b.ca = s.x; b.cb = s.y; takenCells.Add(s); }

        /// <summary>HELP_49 Mừng thọ: 4 người con cháu từ 4 nhà khác nhau về 1 nhà lớn.</summary>
        string PlanBirthday(Bubble b)
        {
            var houses = Houses();
            var big = Special("phu_ao_sen");
            if (big.Count == 0)
            {
                // Phủ ao sen mua bằng nén vàng / chưa có: nhà dân to nhất
                var sorted = new List<MB>(houses);
                sorted.Sort((x, y) => (y.size.x * y.size.y).CompareTo(x.size.x * x.size.y));
                if (sorted.Count > 0) big.Add(sorted[0]);
            }
            if (big.Count == 0) return "chưa có nhà dân";
            var home = Pick(big);
            var others = houses.FindAll(h => !(h.a == home.a && h.b == home.b));
            AddTarget(b, home);
            if (!StandNear(b, home.Foot, 1, 2)) return "không có chỗ đứng";
            int made = 0;
            for (int i = others.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (others[i], others[j]) = (others[j], others[i]); }
            foreach (var h in others)
            {
                var s = StartBeside(h, false);
                if (s == null || !Reach(s.Value, new List<Func<Vector2Int, bool>> { Beside(home) }, false)) continue;
                takenCells.Add(s.Value);
                b.actors.Add(new Actor { sprite = "Menu/People/nhanvat_0" + Random.Range(1, 10), ca = s.Value.x, cb = s.Value.y });
                b.legs.Add(new Leg { actor = b.actors.Count - 1, end = 0 });
                if (++made == 4) return null;
            }
            return "chưa đủ 4 nhà dân có đường nối tới nhà cụ";
        }

        /// <summary>HELP_50 Mưa giông: trâu về chuồng trâu, gà về chuồng gà, vịt về Ao làng.</summary>
        string PlanStorm(Bubble b)
        {
            var ao = Special("ao_lang");
            if (ao.Count == 0) return "cần có Ao làng";
            var h1 = Prefer(Houses(), "nha_ngoi_chuong_trau");
            var h2 = Prefer(Houses(), "nha_tranh_chuong_ga");
            if (h1.Count == 0 || h2.Count == 0) return "chưa có nhà dân";
            var t1 = Pick(h1);
            var c2 = h2.FindAll(h => !(h.a == t1.a && h.b == t1.b));
            if (c2.Count == 0) return "cần ít nhất 2 nhà dân";
            var t2 = Pick(c2);
            AddTarget(b, t1); AddTarget(b, t2); AddTarget(b, ao[0]);
            string[] art = { "Animals/trau", "Animals/ga_mai", "Animals/vit" };
            for (int i = 0; i < 3; i++)
            {
                var m = i == 0 ? t1 : i == 1 ? t2 : ao[0];
                var s = StartFar(Beside(m), false, 4, 20);
                if (s == null) return "chưa có đường nối tới chuồng / ao";
                if (i == 0) { b.npc = art[0]; b.animal = true; Stand(b, s.Value); b.legs.Add(new Leg { actor = -1, end = 0 }); }
                else
                {
                    takenCells.Add(s.Value);
                    b.actors.Add(new Actor { sprite = art[i], animal = true, ca = s.Value.x, cb = s.Value.y });
                    b.legs.Add(new Leg { actor = b.actors.Count - 1, end = i });
                }
            }
            return null;
        }

        /// <summary>HELP_35: chạm đúng nhà chủ bò (tả), rồi vẽ đường dắt bò về đó.</summary>
        string PlanTapThenDraw(Bubble b)
        {
            var houses = Prefer(Houses(), "nha_tranh_gian_bau").FindAll(Describable);
            if (houses.Count == 0) houses = Houses().FindAll(Describable);
            for (int tries = 0; tries < 6 && houses.Count > 0; tries++)
            {
                var h = Pick(houses); houses.Remove(h);
                var s = StartFar(Beside(h), false, 5, 20);
                if (s == null) continue;
                AddTarget(b, h);
                takenCells.Add(s.Value);
                b.actors.Add(new Actor { sprite = "Animals/bo", animal = true, ca = s.Value.x, cb = s.Value.y });
                b.legs.Add(new Leg { actor = 0, end = 0 });
                return StandAwayFromTargets(b) ? null : "không có chỗ đứng";
            }
            return "không có nhà dân nào có đường nối tới";
        }

        /// <summary>HELP_37: tìm đứa trẻ đang nấp (không giới hạn giờ), rồi vẽ đường đưa bé về nhà.</summary>
        string PlanFindThenDraw(Bubble b)
        {
            var houses = Houses();
            for (int tries = 0; tries < 6 && houses.Count > 0; tries++)
            {
                var h = Pick(houses); houses.Remove(h);
                var s = StartFar(Beside(h), false, 6, 30);
                if (s == null) continue;
                AddTarget(b, h);
                takenCells.Add(s.Value);
                b.actors.Add(new Actor { sprite = "Help/Hide/tre_vang", ca = s.Value.x, cb = s.Value.y, hidden = true });
                b.legs.Add(new Leg { actor = 0, end = 0 });
                return StandNear(b, h.Foot, 1, 3) ? null : "không có chỗ đứng";
            }
            return "không có nhà dân nào có đường nối tới";
        }

        // =====================================================================
        // Công trình đích, lời tả
        // =====================================================================

        bool TargetsExist(Bubble b)
        {
            if (b.targets.Count == 0) return true;
            var list = buildings.HelpBuildings();
            for (int i = 0; i < b.targets.Count; i++) if (!Find(b, i, list).HasValue) return false;
            return true;
        }

        /// <summary>Căn đích thứ i: đúng ô đã chọn.</summary>
        static MB? Find(Bubble b, int i, List<MB> list)
        {
            if (i < 0 || i >= b.targets.Count) return null;
            string id = b.targets[i];
            bool hasCell = i < b.cells.Count;
            foreach (var m in list)
                if (m.item != null && m.item.id == id && (!hasCell || (m.a == b.cells[i].x && m.b == b.cells[i].y))) return m;
            return null;
        }

        MB? Target(Bubble b, int i) => Find(b, i, buildings.HelpBuildings());

        string Name(Bubble b, int i)
        {
            var m = Target(b, i);
            return m.HasValue ? m.Value.item.displayName : i < b.targets.Count ? b.targets[i] : "";
        }

        /// <summary>Lời tả nhà thứ i: câu tả + manh mối riêng nếu có căn giống hệt.</summary>
        string FullDesc(Bubble b, int i)
        {
            var list = buildings.HelpBuildings();
            var m = Find(b, i, list);
            string desc = HelpTexts.Of(i < b.targets.Count ? b.targets[i] : null, m.HasValue ? m.Value.item.displayName : null);
            if (!m.HasValue) return desc;
            string clue = HelpClues.For(m.Value, list, roads);
            return string.IsNullOrEmpty(clue) ? desc : desc + ", " + clue;
        }

        /// <summary>Tên công trình + manh mối (thư HELP_30: công trình không phải nhà dân).</summary>
        string NamedDesc(Bubble b, int i)
        {
            var list = buildings.HelpBuildings();
            var m = Find(b, i, list);
            if (!m.HasValue) return Name(b, i);
            if (m.Value.item.category == ShopCategory.DanCu) return "nhà " + FullDesc(b, i);
            string clue = HelpClues.For(m.Value, list, roads);
            return m.Value.item.displayName + (string.IsNullOrEmpty(clue) ? "" : ", " + clue.Replace("sau nhà", "phía sau").Replace("trước nhà", "phía trước").Replace("cạnh nhà", "bên cạnh"));
        }

        /// <summary>Chữ trong popup / thanh việc: theo công trình thật của người chơi (docs: tên trong Excel chỉ là ví dụ).</summary>
        void BuildTexts(HelpQuest q, Bubble b)
        {
            b.request = q.request;
            b.guide = q.guide;
            string N(int i) => NameClue(b, i);
            string D(int i) => FullDesc(b, i);
            switch (q.id)
            {
                case "HELP_01": b.guide = $"Giữ và kéo 2 cư dân đang đi dạo thả vào {N(0)}."; break;
                case "HELP_20": b.guide = $"Giữ và kéo 3 cư dân đang đi dạo thả vào {N(0)}."; break;
                case "HELP_02": b.guide = $"Trồng 1 cây bất kỳ sát {N(0)} (nhà đang sáng)."; break;
                case "HELP_09": b.guide = $"Trồng 2 cây sát {N(0)} (nhà đang sáng)."; break;
                case "HELP_14": b.guide = $"Trồng 2 cây sát {N(0)} (nhà đang sáng)."; break;
                case "HELP_28": b.guide = $"Trồng 3 cây ăn quả (khế, bưởi, chuối hoặc mít) sát {N(0)}."; break;
                case "HELP_43": b.guide = "Trồng 6 cây dọc con đường từ Cổng làng tới Đình làng."; break;
                case "HELP_38": b.guide = "Trồng 2 cây và lát 2 ô gạch sát bờ suối. Cây chỉ trồng trên nền đất hoặc nền rơm (không trồng trên gạch) — 2 ô gạch lát ở chỗ khác."; break;
                case "HELP_13": b.guide = $"Lát 4 ô gạch quanh {N(0)} (đang sáng) — sát bên hoặc ngay dưới đều được."; break;
                case "HELP_32": b.guide = $"Lát 8 ô gạch quanh {N(0)} — sát bên hoặc ngay dưới đều được."; break;
                case "HELP_16": b.guide = $"Lát đường gạch liền mạch từ {N(0)} tới {N(1)}."; break;
                case "HELP_06": b.guide = "Đào 5 ô suối liền mạch ở bất kỳ đâu."; break;
                case "HELP_21": b.request = $"Mưa tối qua dột ướt hết chiếu rồi. Nhà tôi {D(0)}."; b.guide = $"Nâng cấp {N(0)} (đang sáng) lên 1 cấp, được giảm 20% giá."; break;
                case "HELP_39": b.guide = $"Nâng cấp lần lượt 2 nhà, mỗi nhà lên 1 cấp, giảm 20% giá.\nNhà 1/2: nhà {D(0)}\n(Sửa xong nhà 1 sẽ chỉ tiếp nhà thứ 2.)"; break;
                case "HELP_36": b.guide = "Thu tiền 5 công trình thương mại trong 10 giây (chạm sạp đang có tiền)."; break;
                case "HELP_41": b.request = $"Cây nhà bên che hết nắng sân phơi của tôi rồi! Nhà tôi {D(0)}."; b.guide = $"Dời {N(1)} (đang sáng) sát nhà bà sang chỗ khác."; break;
                case "HELP_04": b.request = $"Đi chợ về quên mất nhà mình rồi. Nhà tôi {D(0)}."; b.guide = $"Chạm vào đúng {N(0)} bà tả."; break;
                case "HELP_10": b.guide = $"Chạm đúng 2 nhà theo thư.\nThư 1: nhà {D(0)}.\nThư 2: nhà {D(1)}."; break;
                case "HELP_30": b.guide = $"Chạm đúng 3 công trình theo thư. Sai quá 3 lần thì bác tự chỉ.\nThư 1: {NamedDesc(b, 0)}.\nThư 2: {NamedDesc(b, 1)}.\nThư 3: {NamedDesc(b, 2)}."; break;
                case "HELP_03": b.guide = $"Chạm 3 con gà quanh {N(0)} trong 15 giây."; break;
                case "HELP_05": b.guide = $"Chạm 5 con gà trong 20 giây để lùa về {N(0)}."; break;
                case "HELP_23": b.guide = $"Chạm 6 con gà vịt quanh {N(0)} trong 20 giây."; break;
                case "HELP_27": b.guide = $"Chạm 5 tấm vải đang bay quanh {N(0)} trong 20 giây."; break;
                case "HELP_18": b.guide = "Tìm và chạm 3 đứa trẻ đang nấp sau nhà hoặc gốc cây trong 30 giây."; break;
                case "HELP_44": b.guide = "Tìm và chạm 5 con gà trống nấp quanh làng trong 45 giây."; break;
                case "HELP_25": b.guide = $"Chạm vào {N(0)} có mèo 5 lần để mèo nhảy xuống."; break;
                case "HELP_35": b.request = $"Bò nhà ai vào ăn hết rau của tôi rồi! Hình như nhà nó {D(0)}."; b.guide = "Chạm đúng nhà chủ bò, rồi vẽ đường dắt bò về đó."; break;
                case "HELP_37": b.guide = $"Tìm cậu bé đang nấp trong làng, rồi vẽ đường đưa bé về {N(0)} (đang sáng)."; break;
                case "HELP_07": b.request = $"Ụm bò… Tôi bị lạc rồi. Nhà tôi {D(0)}."; b.guide = "Kéo ngón tay từ chú bò, vẽ đường về nhà đang sáng. Phải vẽ trên đường đã xây."; break;
                case "HELP_22": b.guide = $"Vẽ đường cho trâu về {N(0)} (đang sáng)."; break;
                case "HELP_08": b.request = $"Gánh nặng trĩu vai, chỉ tôi đường ngắn nhất ra {N(0)} với."; b.guide = $"Vẽ đường tới {N(0)}. Đường ngắn nhất được thưởng đủ; dài hơn 50% chỉ được 80% thưởng."; break;
                case "HELP_15": b.guide = $"Vẽ đường cho vịt về {N(0)}."; break;
                case "HELP_42": b.guide = $"Vẽ đường cho mèo tới {N(0)}."; break;
                case "HELP_45": b.guide = $"Vẽ đường tới {N(0)} trong 15 giây."; break;
                case "HELP_12": b.guide = "Vẽ đường cho trâu tới một ô sát suối."; break;
                case "HELP_46": b.guide = "Vẽ đường cho 2 con trâu tới 2 chỗ sát suối khác nhau."; break;
                case "HELP_11": b.guide = $"Vẽ đường từ {N(0)} tới một sạp bất kỳ (ví dụ {N(1)})."; break;
                case "HELP_31": b.guide = $"Vẽ đường từ {N(0)} tới {N(1)}."; break;
                case "HELP_19": b.guide = $"Vẽ đường từ {N(0)} về {N(1)} (đang sáng)."; break;
                case "HELP_17": b.request = $"Ơ, tối rồi à? Ngồi hút điếu cày ngủ quên mất. Nhà tôi {D(1)}."; b.guide = $"Vẽ đường từ {N(0)} về nhà ông (đang sáng)."; break;
                case "HELP_24": b.request = $"Lâu rồi chưa sang đánh cờ với ông bạn ở nhà {D(1)}."; b.guide = $"Vẽ đường nối nhà ông lão với {N(1)} (đang sáng)."; break;
                case "HELP_26": b.request = $"Mồng một rồi, tôi ra {N(1)} thắp nén hương. Đường nào gần nhất hả cháu?"; b.guide = $"Vẽ đường ngắn nhất từ nhà bà tới {N(1)}. Dài hơn 50% chỉ được 80% thưởng."; break;
                case "HELP_29": b.request = $"Hôm nay tôi rước dâu! Nhà cô ấy {D(1)}."; b.guide = "Vẽ đường từ nhà chú rể tới nhà cô dâu (đang sáng). Đoàn rước sẽ đi theo đường bạn vẽ."; break;
                case "HELP_33": b.guide = $"Vẽ một đường liền mạch từ {N(0)}, đi qua {N(1)}, tới {N(2)}."; break;
                case "HELP_40": b.request = $"Tôi cần ghé {N(0)}, {N(1)} và {N(2)}. Dẫn tôi đi một vòng chợ."; b.guide = $"Vẽ một đường liền mạch đi qua {N(0)}, {N(1)} và {N(2)}."; break;
                case "HELP_47": b.guide = $"Vẽ đường từ nhà cô dâu, đi qua {N(1)}, tới nhà mẹ đẻ {N(2)} (đang sáng)."; break;
                case "HELP_48": b.guide = $"Vẽ một đường GẠCH liền mạch từ {N(0)} qua {N(1)}, {N(2)} tới {N(3)}."; break;
                case "HELP_34": b.guide = $"Vẽ đường cho 3 con vịt về {N(0)}, mỗi con một đường."; break;
                case "HELP_49": b.guide = $"Vẽ đường cho 4 người con cháu từ 4 nhà khác nhau về {N(0)}."; break;
                case "HELP_50": b.guide = $"Vẽ đường đưa trâu về {N(0)}, gà về {N(1)}, vịt về {N(2)}."; break;
            }
            b.request = Talk(b, b.request);
            b.guide = Talk(b, b.guide);
        }

        // =====================================================================
        // Ảnh nhân vật
        // =====================================================================

        /// <summary>
        /// Ảnh nhân vật theo tên trong ngoặc của lời nhờ: 11 cư dân (Resources/Menu/People: 1–6 nữ, 7–9 nam, 10–11 nam áo dài),
        /// con vật có sẵn, ảnh riêng trong Resources/Help (bà cụ, ông cụ, mèo, chó, trẻ con — chép từ Art/Nhanvat, Art/Dongvat).
        /// </summary>
        static void PickArt(string who, Bubble b)
        {
            string w = (who ?? "").ToLowerInvariant();
            string P(int i) => "Menu/People/nhanvat_" + i.ToString("00");
            string Any(params int[] ids) => P(ids[Random.Range(0, ids.Length)]);
            b.animal = true;
            if (w.Contains("trâu")) { b.npc = "Animals/trau"; return; }
            if (w.Contains("con bò") || w.StartsWith("bò")) { b.npc = "Animals/bo"; return; }
            if (w.Contains("vịt")) { b.npc = "Animals/vit"; return; }
            if (w.Contains("mèo")) { b.npc = "Help/Animals/meo"; return; }
            if (w.Contains("chó")) { b.npc = Random.value < 0.5f ? "Help/Animals/cho" : "Help/Animals/cho_co"; return; }
            b.animal = false;
            if (w.Contains("trẻ") || w.Contains("cậu")) { b.npc = "Help/Hide/tre_vang"; return; }   // lũ trẻ, cậu bé, cậu học trò
            // người già (07/12): bà cụ áo dài xanh, ông cụ râu bạc khăn xếp
            if (w.Contains("bà cụ") || w.Contains("bà hàng xóm") || w.Contains("bà bán") || (w.Contains("cụ cao tuổi") && Random.value < 0.5f)) { b.npc = "Help/People/ba_cu"; return; }
            if (w.Contains("ông cụ") || w.Contains("ông lão") || w.Contains("cụ cao tuổi") || w.Contains("ông thợ")) { b.npc = "Help/People/ong_cu"; return; }
            if (w.Contains("quan")) { b.npc = P(10); return; }                  // người dùng: quan huyện = nam áo dài
            if (w.Contains("chú rể")) { b.npc = P(11); return; }
            if (w.Contains("cô dâu")) { b.npc = P(4); return; }
            if (w.Contains("gánh")) { b.npc = w.Contains("anh") || w.Contains("bác") ? Any(7, 8, 9) : P(6); return; }
            bool female = w.Contains("chị") || w.Contains("bà") || w.Contains("cô") || w.Contains("mẹ");
            b.npc = female ? Any(1, 2, 3, 4, 5) : Any(7, 8, 9);
        }
    }
}
