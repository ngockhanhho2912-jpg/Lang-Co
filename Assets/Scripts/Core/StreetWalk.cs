using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace LangCo
{
    /// <summary>
    /// Luật đi của dân làng trên lưới chéo (dùng chung cho màn Menu và trên đường trong game).
    /// Art nhân vật chỉ có dáng nhìn từ phía trước (mặt quay chéo trái) nên người chỉ đi 2 hướng
    /// "xuống màn hình": dir 0 = (+1, 0), dir 1 = (0, +1). Tới mỗi ô: đi thẳng hoặc rẽ sang hướng kia —
    /// KHÔNG bao giờ quay đầu (đi lùi). Hết đường thì người mờ dần (vào nhà) và người khác xuất hiện.
    /// </summary>
    public static class StreetWalk
    {
        public static readonly Vector2Int[] Dirs = { new Vector2Int(1, 0), new Vector2Int(0, 1) };

        /// <summary>Hướng đi tiếp từ ô <paramref name="cell"/> khi đang đi hướng <paramref name="dir"/>; -1 = hết đường.</summary>
        public static int Next(Func<int, int, bool> walkable, Vector2Int cell, int dir, float straightBias = 0.7f)
        {
            int turn = 1 - dir;
            var f = cell + Dirs[dir];
            var t = cell + Dirs[turn];
            bool canF = walkable(f.x, f.y), canT = walkable(t.x, t.y);
            if (canF && canT) return Random.value < straightBias ? dir : turn;
            if (canF) return dir;
            if (canT) return turn;
            return -1;
        }

        /// <summary>Từ ô này đi xuống được ít nhất <paramref name="steps"/> bước (theo đường dài nhất).</summary>
        public static bool HasRun(Func<int, int, bool> walkable, Vector2Int cell, int steps)
        {
            if (steps <= 0) return true;
            foreach (var d in Dirs)
            {
                var n = cell + d;
                if (walkable(n.x, n.y) && HasRun(walkable, n, steps - 1)) return true;
            }
            return false;
        }

        /// <summary>Ô "đầu đường": không có ô đi được nào dẫn xuống nó (người từ trong nhà / ngoài màn bước ra).</summary>
        public static bool IsEntrance(Func<int, int, bool> walkable, Vector2Int cell) =>
            !walkable(cell.x - 1, cell.y) && !walkable(cell.x, cell.y - 1);

        /// <summary>Hướng đầu tiên khi mới xuất hiện (ưu tiên hướng có đường dài).</summary>
        public static int FirstDir(Func<int, int, bool> walkable, Vector2Int cell)
        {
            bool c0 = walkable(cell.x + 1, cell.y), c1 = walkable(cell.x, cell.y + 1);
            if (c0 && c1) return Random.value < 0.5f ? 0 : 1;
            return c0 ? 0 : c1 ? 1 : -1;
        }
    }
}
