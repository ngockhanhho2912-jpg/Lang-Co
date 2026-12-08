using System;
using System.Collections.Generic;
using LangCo.Gameplay;
using UnityEngine;

namespace LangCo.Help
{
    /// <summary>
    /// Lưới đường cho lời nhờ Vẽ đường. Người dùng 07/12: mọi loại đường người chơi đã xây đều là đường đi được —
    /// rơm, đất, gạch, suối, cầu tre, bờ đất. Riêng "đường gạch liền mạch" (HELP_48) chỉ gạch + cầu tre.
    /// Đi theo cạnh ô (4 hướng). "Kề công trình" = ô ngoài chân móng, sát 1 ô (kể cả chéo góc).
    /// </summary>
    public static class HelpPath
    {
        static readonly Vector2Int[] Dirs = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        public static bool Walkable(RoadLayer roads, int a, int b, bool brickOnly)
        {
            if (a < 0 || b < 0 || a >= RoadLayer.GridSize || b >= RoadLayer.GridSize) return false;
            string s = roads.StyleName(roads.GetCell(a, b));
            if (brickOnly) return s == "gach" || s == "cau_tre";
            // 08/12: vẽ xuống suối được (vd. HELP_46 tắm trâu), nhưng KHÔNG băng qua suối sang bờ kia — phải đi cầu (xem SameBank)
            return s == "rom" || s == "dat" || s == "gach" || s == "suoi" || s == "cau_tre" || s == "bo_dat";
        }

        static bool Crossing(RoadLayer roads, int a, int b)
        {
            string s = roads.StyleName(roads.GetCell(a, b));
            return s == "cau_tre" || s == "bo_dat";
        }

        /// <summary>
        /// Hai ô đất cùng một bờ suối: nối được qua các ô đất đã mở, không lội suối, không đi cầu.
        /// Dùng để chặn "băng qua suối": đi xuống suối từ bờ này rồi lên bờ kia.
        /// </summary>
        public static bool SameBank(RoadLayer roads, Vector2Int from, Vector2Int to, int maxNodes = 30000)
        {
            if (from == to) return true;
            var seen = new HashSet<Vector2Int> { from };
            var q = new Queue<Vector2Int>();
            q.Enqueue(from);
            while (q.Count > 0 && seen.Count < maxNodes)
            {
                var c = q.Dequeue();
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (n == to) return true;
                    if (seen.Contains(n) || !roads.IsLand(n.x, n.y) || IsWater(roads, n.x, n.y) || Crossing(roads, n.x, n.y)) continue;
                    seen.Add(n); q.Enqueue(n);
                }
            }
            return seen.Count >= maxNodes; // quá rộng: coi như cùng bờ
        }

        public static bool IsWater(RoadLayer roads, int a, int b) => roads.StyleName(roads.GetCell(a, b)) == "suoi";

        /// <summary>Khoảng cách ô tới chân móng (Chebyshev; 0 = nằm trong).</summary>
        public static int Dist(Vector2Int c, RectInt r)
        {
            int dx = c.x < r.xMin ? r.xMin - c.x : c.x >= r.xMax ? c.x - r.xMax + 1 : 0;
            int dy = c.y < r.yMin ? r.yMin - c.y : c.y >= r.yMax ? c.y - r.yMax + 1 : 0;
            return Mathf.Max(dx, dy);
        }

        public static bool Adjacent(Vector2Int c, RectInt foot) => Dist(c, foot) == 1;

        /// <summary>Ô sát suối (4 hướng) mà bản thân không phải nước.</summary>
        public static bool NextToWater(RoadLayer roads, Vector2Int c)
        {
            if (IsWater(roads, c.x, c.y)) return false;
            foreach (var d in Dirs) if (IsWater(roads, c.x + d.x, c.y + d.y)) return true;
            return false;
        }

        /// <summary>Đường ngắn nhất (BFS theo cạnh ô) từ các ô start tới ô thoả goal; null nếu không có.</summary>
        public static List<Vector2Int> Shortest(RoadLayer roads, IEnumerable<Vector2Int> starts, Func<Vector2Int, bool> goal, bool brickOnly, int maxNodes = 40000)
        {
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var q = new Queue<Vector2Int>();
            foreach (var s in starts)
            {
                if (!Walkable(roads, s.x, s.y, brickOnly) || prev.ContainsKey(s)) continue;
                prev[s] = s; q.Enqueue(s);
            }
            while (q.Count > 0 && prev.Count < maxNodes)
            {
                var c = q.Dequeue();
                if (goal(c))
                {
                    var path = new List<Vector2Int> { c };
                    while (prev[c] != c) { c = prev[c]; path.Add(c); }
                    path.Reverse();
                    return path;
                }
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (prev.ContainsKey(n) || !Walkable(roads, n.x, n.y, brickOnly)) continue;
                    if (IsWater(roads, n.x, n.y) && !goal(n)) continue; // 08/12: không lội suối giữa đường (qua suối = đi cầu)
                    prev[n] = c; q.Enqueue(n);
                }
            }
            return null;
        }

        /// <summary>Các ô đường ngay dưới / sát cạnh 1 ô (nơi bắt đầu vẽ từ nhân vật).</summary>
        public static List<Vector2Int> Around(RoadLayer roads, Vector2Int c, bool brickOnly)
        {
            var l = new List<Vector2Int>();
            if (Walkable(roads, c.x, c.y, brickOnly)) l.Add(c);
            foreach (var d in Dirs) if (Walkable(roads, c.x + d.x, c.y + d.y, brickOnly)) l.Add(c + d);
            return l;
        }

        /// <summary>Các ô đường kề chân móng.</summary>
        public static List<Vector2Int> RoadsBeside(RoadLayer roads, RectInt foot, bool brickOnly)
        {
            var l = new List<Vector2Int>();
            for (int a = foot.xMin - 1; a <= foot.xMax; a++)
            for (int b = foot.yMin - 1; b <= foot.yMax; b++)
            {
                var c = new Vector2Int(a, b);
                if (Adjacent(c, foot) && Walkable(roads, a, b, brickOnly)) l.Add(c);
            }
            return l;
        }

        public static bool Neighbors(Vector2Int p, Vector2Int q) => Mathf.Abs(p.x - q.x) + Mathf.Abs(p.y - q.y) == 1;

        /// <summary>Chuỗi đường đi qua lần lượt các chặng (mỗi chặng là 1 điều kiện đích); null nếu đứt.</summary>
        public static List<Vector2Int> Chain(RoadLayer roads, List<Vector2Int> starts, List<Func<Vector2Int, bool>> goals, bool brickOnly)
        {
            var all = new List<Vector2Int>();
            var from = starts;
            foreach (var g in goals)
            {
                var p = Shortest(roads, from, g, brickOnly);
                if (p == null) return null;
                if (all.Count > 0) p.RemoveAt(0);
                all.AddRange(p);
                from = new List<Vector2Int> { all[all.Count - 1] };
            }
            return all;
        }
    }
}
