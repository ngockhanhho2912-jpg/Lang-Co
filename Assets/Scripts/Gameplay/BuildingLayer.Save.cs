using System;
using System.Collections.Generic;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>Lưu / nạp lại các công trình (xem SaveSystem).</summary>
    [Serializable]
    public class BuildingSave
    {
        public string id;
        public int category;
        public int a, b;
        public bool flipped;
        public int level = 1;
        public bool built, constructing, holdsBuilder, collectReady, noXp;
        public int upgradeTo;
        public long doneAt, nextProfit, nextStage; // DateTime UTC ticks
        public int occupants, stage;
        /// <summary>Số ô chân móng lúc lưu (0 = bản lưu trước 06/12, chưa ghi cỡ).</summary>
        public int fpx, fpy;
    }

    public partial class BuildingLayer
    {
        /// <summary>Chụp mọi công trình đã đặt (công trình đang kéo di chuyển lưu ở chỗ cũ).</summary>
        public List<BuildingSave> SaveBuildings()
        {
            var list = new List<BuildingSave>();
            foreach (var b in buildings)
            {
                bool isMoving = moving && ghost == b;
                list.Add(new BuildingSave
                {
                    id = b.item.id,
                    category = (int)b.item.category,
                    a = isMoving ? moveFromA : b.a,
                    b = isMoving ? moveFromB : b.b,
                    flipped = isMoving ? moveFromFlipped : b.flipped,
                    level = b.level,
                    built = b.built,
                    constructing = b.constructing,
                    holdsBuilder = b.holdsBuilder,
                    collectReady = b.harvestReady,
                    noXp = b.noXp,
                    upgradeTo = b.upgradeTo,
                    doneAt = b.doneAtUtc.Ticks,
                    nextProfit = b.nextProfitUtc.Ticks,
                    nextStage = b.nextStageUtc.Ticks,
                    occupants = b.occupants,
                    stage = b.stage,
                    fpx = b.item.footprint.x,
                    fpy = b.item.footprint.y,
                });
            }
            return list;
        }

        /// <summary>Công trình trong bản lưu không còn chỗ sau khi chân móng to ra — SaveSystem cất vào Kho sau khi nạp Kho.</summary>
        readonly List<Building> displaced = new List<Building>();

        /// <summary>
        /// Chân móng đổi cỡ so với lúc lưu (cho lần đổi số ô sau này): tìm chỗ đặt giữ TÂM nhà gần chỗ cũ nhất.
        /// Không đổi cỡ thì giữ nguyên toạ độ như cũ. Trả false nếu không có chỗ nào hợp lệ.
        /// </summary>
        bool FitResized(Building b, BuildingSave s)
        {
            var now = b.item.footprint;
            SavedSize(b.item, s, out int oldX, out int oldY);
            if (oldX == now.x && oldY == now.y) return true;
            if (b.flipped) { int t = oldX; oldX = oldY; oldY = t; }
            var size = b.Size;
            // tâm cũ = a + old/2 → góc mới lý tưởng = a - (new - old)/2
            float ca = s.a - (size.x - oldX) * 0.5f, cb = s.b - (size.y - oldY) * 0.5f;
            int ra = Mathf.Abs(size.x - oldX) + 1, rb = Mathf.Abs(size.y - oldY) + 1;
            int bestA = 0, bestB = 0; float best = float.MaxValue;
            for (int a = Mathf.FloorToInt(ca) - ra; a <= Mathf.CeilToInt(ca) + ra; a++)
                for (int bb = Mathf.FloorToInt(cb) - rb; bb <= Mathf.CeilToInt(cb) + rb; bb++)
                {
                    b.a = a; b.b = bb;
                    float d = (a - ca) * (a - ca) + (bb - cb) * (bb - cb);
                    if (d < best && Problem(b) == null) { best = d; bestA = a; bestB = bb; }
                }
            if (best == float.MaxValue) { b.a = s.a; b.b = s.b; return false; }
            b.a = bestA; b.b = bestB;
            return true;
        }

        /// <summary>Cỡ chân móng lúc lưu. Bản lưu cũ không ghi cỡ → coi như bằng cỡ hiện tại (06/12: người dùng chọn GIỮ số ô thật 2x2 / 3x3, chỉ đổi chữ trong popup). Cơ chế giữ lại cho lần đổi số ô sau: nhà không vừa chỗ thì vào Kho.</summary>
        static void SavedSize(ShopItem item, BuildingSave s, out int x, out int y)
        {
            x = s.fpx; y = s.fpy;
            if (x > 0 && y > 0) return;
            x = item.footprint.x; y = item.footprint.y;
        }

        static bool SizeChanged(ShopItem item, BuildingSave s)
        {
            SavedSize(item, s, out int x, out int y);
            return x != item.footprint.x || y != item.footprint.y;
        }

        /// <summary>Gọi sau khi Kho đã nạp bản lưu: cất các công trình không còn chỗ (xem FitResized) vào Kho.</summary>
        public void StoreDisplaced(StoragePopup storage)
        {
            if (storage == null || displaced.Count == 0) return;
            foreach (var b in displaced) storage.AddStored(b.item, b.level);
            Debug.Log($"[Lưu] Chuyển {displaced.Count} công trình vào Kho vì chân móng to ra");
            displaced.Clear();
        }

        /// <summary>
        /// Dựng lại công trình từ bản lưu. Gọi khi vào game, sau khi đã nạp đường + khu đất + HUD
        /// (số thợ xây trên HUD đã trừ sẵn phần công trình đang xây giữ).
        /// Hết giờ xây trong lúc tắt game thì công trình xong ngay ở frame đầu (vẫn nhận XP như bình thường).
        /// </summary>
        public void LoadBuildings(List<BuildingSave> saves, ShopCatalog catalog)
        {
            displaced.Clear();
            if (saves == null || catalog == null) return;
            // Công trình giữ nguyên cỡ đặt trước, công trình đổi cỡ đặt sau (tìm chỗ quanh những cái đã đứng yên)
            var ordered = new List<BuildingSave>();
            var resized = new List<BuildingSave>();
            foreach (var s in saves)
            {
                var it = s == null ? null : catalog.items.Find(x => x != null && x.id == s.id && (int)x.category == s.category);
                if (s == null) continue;
                (it != null && SizeChanged(it, s) ? resized : ordered).Add(s);
            }
            ordered.AddRange(resized);
            foreach (var s in ordered)
            {
                var item = catalog.items.Find(x => x != null && x.id == s.id && (int)x.category == s.category);
                if (item == null || item.mapSprite == null) { Debug.LogWarning($"[Lưu] Bỏ qua công trình không còn trong catalog: {s.id}"); continue; }
                var b = new Building
                {
                    item = item, a = s.a, b = s.b, flipped = s.flipped, level = Mathf.Max(1, s.level),
                    built = s.built, noXp = s.noXp, upgradeTo = s.upgradeTo, occupants = s.occupants, stage = s.stage,
                    nextProfitUtc = new DateTime(s.nextProfit, DateTimeKind.Utc),
                    nextStageUtc = new DateTime(s.nextStage, DateTimeKind.Utc),
                    doneAtUtc = new DateTime(s.doneAt, DateTimeKind.Utc),
                };
                if (!FitResized(b, s))
                {
                    // Chân móng to ra mà không còn chỗ (vướng nhà / đường / ngoài khu đất) → cất vào Kho, giữ cấp
                    if (s.holdsBuilder && hud != null) hud.SetBuilders(Mathf.Min(hud.maxBuilders, hud.builders + 1), hud.maxBuilders);
                    displaced.Add(b);
                    Debug.Log($"[Lưu] {item.displayName} to ra {item.footprint.x}x{item.footprint.y} ô, không còn chỗ ở ({s.a},{s.b}) → chuyển vào Kho");
                    continue;
                }
                b.renderer = NewRenderer(item);
                if (HasGrowth(b))
                {
                    b.stage = Mathf.Clamp(b.stage, 0, item.growthStages.Count - 1);
                    if (item.growthStages[b.stage] != null) b.renderer.sprite = item.growthStages[b.stage];
                }
                Layout(b);
                b.renderer.sortingOrder = SortingOrder(b);
                b.renderer.gameObject.name = $"{item.id} ({b.a},{b.b})";
                Occupy(b);
                buildings.Add(b);
                b.nextGainTime = Time.time + gainInterval;
                if (s.constructing)
                {
                    b.constructing = true;
                    b.holdsBuilder = s.holdsBuilder; // thợ xây đã trừ sẵn trong số lưu của HUD
                    ShowTimer(b);
                }
                if (s.collectReady) ShowHarvest(b);
            }
            RecalcStats();
            Debug.Log($"[Lưu] Nạp lại {buildings.Count} công trình");
        }
    }
}
