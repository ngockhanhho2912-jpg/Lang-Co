using System;
using System.Collections.Generic;
using System.Text;
using LangCo.Analytics;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Thành tích (41 nhiệm vụ chính) + Nhiệm vụ hàng ngày (3 ô A/B/C, xẻng, công trình vàng thưởng).
    /// Thành tích làm đẹp / xây dựng tính theo HIỆN TRẠNG làng (đếm cả cây/ô đã đặt từ trước, đúng quy ước Excel).
    /// Nhiệm vụ hàng ngày đếm theo việc làm trong ngày, làm mới lúc 0:00 giờ Việt Nam.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class QuestManager : MonoBehaviour
    {
        public QuestCatalog catalog;
        public ShopCatalog shop;
        public GameHud hud;
        public BuildingLayer buildings;
        public RoadLayer roads;
        public ZoneMap zones;

        public event Action Changed;

        // ---------- Trạng thái (lưu) ----------

        [Serializable]
        public class State
        {
            public List<string> claimed = new List<string>();   // thành tích đã nhận thưởng
            public int speedups, landsBought;
            public string lastLoginDay; public int loginStreak;
            // hằng ngày
            public string day;
            public string[] picks = new string[3];
            public int[] amounts = new int[3];
            public int[] progress = new int[3];
            public bool[] dailyClaimed = new bool[3];
            public bool allRewarded;
            public string[] lastPicks = new string[3];
            public string lastLandQuestDay;
            public float playSeconds;
            public int shovels;
            public int rareIndex;
            // xoay vòng: nhận thưởng xong thì ô đó đổi sang nhiệm vụ khác chưa làm trong ngày
            public List<string> doneToday = new List<string>();
            public int claimedToday;
            public int dayLevel;
        }

        public State state = new State();

        static DateTime VietnamNow => DateTime.UtcNow.AddHours(7);
        static string DayKey(DateTime vn) => vn.ToString("yyyyMMdd");

        /// <summary>Thời gian tới lần làm mới (0:00 giờ Việt Nam).</summary>
        public TimeSpan TimeToReset { get { var vn = VietnamNow; return vn.Date.AddDays(1) - vn; } }

        void Start()
        {
            if (buildings != null)
            {
                buildings.Built += it => { OnBuilt(it); };
                buildings.Collected += (it, amount) => { Daily("COLLECT", 1, it); Daily("EARN_COIN", (int)Math.Min(int.MaxValue, amount)); };
                buildings.UpgradeStarted += it => Daily("UPGRADE", 1, it);
                buildings.SpedUp += () => { state.speedups++; Daily("SPEEDUP", 1); };
                buildings.PeopleGained += it => { if (it.category == ShopCategory.DanCu) Daily("POPULATION_GAIN", 1); };
            }
            if (roads != null) roads.CellChanged += OnCell;
            var land = FindFirstObjectByType<LandManager>();
            if (land != null) land.ZoneBought += _ => { state.landsBought++; Daily("BUY_LAND", 1); };
            RefreshDay();
        }

        /// <summary>Gọi sau khi nạp bản lưu: tính lại ngày + chuỗi đăng nhập.</summary>
        public void AfterLoad() { trkAssignPending = false; RefreshDay(); } // bỏ lần chọn tạm lúc Start (trước khi nạp bản lưu)

        // Firebase: Start chạy trước khi nạp bản lưu, nên nhiệm vụ mới chọn được gửi ở khung hình kế tiếp (sau khi nạp xong)
        bool trkAssignPending;

        void Update()
        {
            if (trkAssignPending)
            {
                trkAssignPending = false;
                Tracking.DailyQuestAssigned(state.picks, new long[] { state.amounts[0], state.amounts[1], state.amounts[2] });
            }
            state.playSeconds += Time.unscaledDeltaTime;
            int i = SlotOf("PLAY_TIME");
            if (i >= 0)
            {
                int minutes = Mathf.FloorToInt(state.playSeconds / 60f);
                if (minutes != state.progress[i]) { int before = state.progress[i]; state.progress[i] = minutes; TrackDailyDone(i, before); Changed?.Invoke(); }
            }
            if (DayKey(VietnamNow) != state.day) RefreshDay();
        }

        // ---------- Sự kiện ----------

        void OnBuilt(ShopItem it)
        {
            if (it.category == ShopCategory.TrangTri) Daily("PLACE_DECO", 1, it);
            else Daily("BUILD_TYPE", 1, it);
            if (IsRare(it)) Daily("BUILD_RARE", 1, it);
            Changed?.Invoke();
        }

        void OnCell(int a, int b, int oldType, int newType)
        {
            if (newType == 0 || newType == oldType) return;
            string kind = roads.StyleName(newType);
            if (kind == "suoi" || kind == "dat" || kind == "gach") Daily("PLACE_TILE", 1);
            // Firebase: gộp các ô đặt liền nhau thành 1 sự kiện place_tile
            if (kind == "suoi") Tracking.CountTile(TrkTile.Water);
            else if (kind == "dat") Tracking.CountTile(TrkTile.Dirt);
            else if (kind == "gach") Tracking.CountTile(TrkTile.Brick);
            Changed?.Invoke();
        }

        /// <summary>Công trình hiếm (Excel): mua bằng tiền đồng, giá từ 200.000, Dân cư / Thương mại / Cộng đồng.</summary>
        static bool IsRare(ShopItem it) => it.category != ShopCategory.TrangTri && !it.PaidWithGold && it.price >= 200000;

        static string CategoryName(ShopCategory c) =>
            c == ShopCategory.DanCu ? "Dân cư" : c == ShopCategory.ThuongMai ? "Thương mại" : c == ShopCategory.CongDong ? "Cộng đồng" : "Trang trí";

        void Daily(string action, int amount, ShopItem it = null)
        {
            for (int i = 0; i < 3; i++)
            {
                var q = DailyDef(i);
                if (q == null || q.action != action || state.dailyClaimed[i]) continue;
                if (action == "BUILD_TYPE" && it != null && !string.IsNullOrEmpty(q.target) && q.target != CategoryName(it.category)) continue;
                if (action == "COLLECT" && it != null && it.category != ShopCategory.ThuongMai) continue;
                int before = state.progress[i];
                state.progress[i] = Math.Min(state.amounts[i], state.progress[i] + amount);
                TrackDailyDone(i, before);
            }
            Changed?.Invoke();
        }

        /// <summary>Firebase: nhiệm vụ hằng ngày vừa đạt đủ số lượng.</summary>
        void TrackDailyDone(int slot, int before)
        {
            var q = DailyDef(slot);
            if (q == null || before >= state.amounts[slot] || state.progress[slot] < state.amounts[slot]) return;
            Tracking.DailyQuestComplete(q.id, ((char)('A' + slot)).ToString(), state.amounts[slot]);
        }

        int SlotOf(string action)
        {
            for (int i = 0; i < 3; i++) { var q = DailyDef(i); if (q != null && q.action == action && !state.dailyClaimed[i]) return i; }
            return -1;
        }

        // ---------- Hằng ngày ----------

        public DailyQuest DailyDef(int slot)
        {
            if (catalog == null || state.picks == null || slot >= state.picks.Length || string.IsNullOrEmpty(state.picks[slot])) return null;
            return catalog.daily.Find(q => q.id == state.picks[slot]);
        }

        public string DailyText(int slot)
        {
            var q = DailyDef(slot);
            return q == null ? "" : q.text.Replace("{n}", ShopFormat.Number(state.amounts[slot]));
        }

        public bool DailyDone(int slot) => DailyDef(slot) != null && state.progress[slot] >= state.amounts[slot];

        void RefreshDay()
        {
            var vn = VietnamNow;
            string today = DayKey(vn);
            // chuỗi ngày chơi liên tiếp
            if (state.lastLoginDay != today)
            {
                string yesterday = DayKey(vn.AddDays(-1));
                state.loginStreak = state.lastLoginDay == yesterday ? state.loginStreak + 1 : 1;
                state.lastLoginDay = today;
            }
            if (state.day == today && state.picks != null && !string.IsNullOrEmpty(state.picks[0])) { Changed?.Invoke(); return; }

            // ngày mới: chọn ngẫu nhiên 1 nhiệm vụ mỗi ô (không lặp nhiệm vụ hôm trước cùng ô)
            if (state.picks != null && state.day != null) for (int i = 0; i < 3; i++) state.lastPicks[i] = state.picks[i];
            state.day = today;
            state.picks = new string[3];
            state.amounts = new int[3];
            state.progress = new int[3];
            state.dailyClaimed = new bool[3];
            state.allRewarded = false;
            state.playSeconds = 0f;
            state.doneToday = new List<string>();
            state.claimedToday = 0;
            state.dayLevel = hud != null ? hud.level : 1;   // số lượng {n} theo level lúc làm mới (Excel)
            for (int slot = 0; slot < 3; slot++) PickInto(slot, true);
            trkAssignPending = true;
            Debug.Log($"[Nhiệm vụ] Ngày mới {today}: {DailyText(0)} · {DailyText(1)} · {DailyText(2)}");
            Changed?.Invoke();
        }

        readonly System.Random rng = new System.Random(Environment.TickCount);

        /// <summary>Nhiệm vụ có được ra ở level này không (luật Excel).</summary>
        bool Eligible(DailyQuest q, int level, DateTime vn)
        {
            if (q.AmountAt(level) <= 0 || level < q.levelOpen) return false;
            if (q.action == "QUEST_DONE" && ClaimableOrOpenCount() == 0) return false;
            // hết lượt mua nhà bằng tiền đồng thì không ra "Xây n công trình dân cư" (Excel, ghi chú DQ_B01)
            if (q.action == "BUILD_TYPE" && q.target == "Dân cư" && hud != null && hud.HousesLeft <= 0) return false;
            if (q.action == "BUY_LAND" && (!AnyLandForSale() || RecentLandQuest(vn))) return false;
            return true;
        }

        /// <summary>
        /// Chọn nhiệm vụ cho 1 ô: ưu tiên cùng nhóm (A/B/C), chưa làm hôm nay, không trùng ô khác.
        /// Nhóm đó hết thì lấy nhiệm vụ còn lại của nhóm khác. Hết sạch thì ô giữ trạng thái "Đã nhận".
        /// </summary>
        bool PickInto(int slot, bool newDay)
        {
            if (catalog == null) return false;
            if (state.doneToday == null) state.doneToday = new List<string>();
            var vn = VietnamNow;
            int level = state.dayLevel > 0 ? state.dayLevel : (hud != null ? hud.level : 1);
            bool Free(DailyQuest q)
            {
                if (state.doneToday.Contains(q.id)) return false;
                for (int s = 0; s < 3; s++) if (s != slot && state.picks[s] == q.id) return false;
                return Eligible(q, level, vn);
            }
            var pool = new List<DailyQuest>();
            foreach (var q in catalog.daily)
                if (q.slot == slot && Free(q) && !(newDay && q.id == state.lastPicks[slot])) pool.Add(q);
            if (pool.Count == 0 && newDay) foreach (var q in catalog.daily) if (q.slot == slot && Free(q)) pool.Add(q);
            if (pool.Count == 0 && !newDay) foreach (var q in catalog.daily) if (Free(q)) pool.Add(q);
            if (pool.Count == 0) return false;

            var pick = pool[rng.Next(pool.Count)];
            state.picks[slot] = pick.id;
            state.amounts[slot] = pick.AmountAt(level);
            state.progress[slot] = 0;
            state.dailyClaimed[slot] = false;
            if (pick.action == "PLAY_TIME") state.playSeconds = 0f;           // tính từ lúc nhận nhiệm vụ
            if (pick.action == "BUY_LAND") state.lastLandQuestDay = DayKey(vn);
            return true;
        }

        bool AnyLandForSale()
        {
            if (zones == null) return false;
            for (int z = 0; z < zones.ZoneCount; z++) if (zones.GetState(z) == ZoneState.Available) return true;
            return false;
        }

        bool RecentLandQuest(DateTime vn)
        {
            if (string.IsNullOrEmpty(state.lastLandQuestDay)) return false;
            for (int d = 1; d < 7; d++) if (DayKey(vn.AddDays(-d)) == state.lastLandQuestDay) return true;
            return false;
        }

        /// <summary>
        /// Nhận xẻng của 1 nhiệm vụ hằng ngày, rồi ô đó chuyển sang nhiệm vụ khác chưa làm trong ngày.
        /// Nhận đủ 3 nhiệm vụ trong ngày thì nhận luôn thưởng xu + vàng theo level (1 lần/ngày).
        /// </summary>
        public bool ClaimDaily(int slot)
        {
            var q = DailyDef(slot);
            if (q == null || state.dailyClaimed[slot] || !DailyDone(slot)) return false;
            state.dailyClaimed[slot] = true;
            state.shovels += q.shovels;
            if (state.doneToday == null) state.doneToday = new List<string>();
            state.doneToday.Add(q.id);
            state.claimedToday++;
            Debug.Log($"[Nhiệm vụ] Nhận {q.shovels} xẻng ({DailyText(slot)})");
            Tracking.DailyQuestClaim(q.id, q.shovels, state.shovels);
            if (PickInto(slot, false)) Debug.Log($"[Nhiệm vụ] Nhiệm vụ mới: {DailyText(slot)}");
            if (!state.allRewarded && state.claimedToday >= 3)
            {
                var row = catalog.LevelRow(hud != null ? hud.level : 1);
                state.allRewarded = true;
                if (hud != null) { hud.SetCoins(hud.coins + row.coinReward); hud.SetGold(hud.gold + row.goldReward); }
                Tracking.DailyQuestAll3(row.coinReward, row.goldReward);
                if (hud != null && row.coinReward > 0) Tracking.Earn(TrkCurrency.Coin, row.coinReward, TrkReason.DailyAll3, state.day, hud.coins);
                if (hud != null && row.goldReward > 0) Tracking.Earn(TrkCurrency.Gold, row.goldReward, TrkReason.DailyAll3, state.day, hud.gold);
                Debug.Log($"[Nhiệm vụ] Hoàn thành cả 3: +{ShopFormat.Number(row.coinReward)} xu, +{row.goldReward} nén vàng");
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Số nhiệm vụ đã nhận trong ngày (tối đa 3, cho 3 ngôi sao "Hoàn thành cả 3").</summary>
        public int ClaimedCount() => Math.Min(3, state.claimedToday);

        public int ShovelsNeeded => catalog != null ? catalog.LevelRow(hud != null ? hud.level : 1).shovelsNeeded : 20;

        /// <summary>Thưởng xẻng: các công trình bán bằng nén vàng (theo level mở khoá), nhận lần lượt rồi quay vòng.</summary>
        public List<ShopItem> RareRewards()
        {
            var list = new List<ShopItem>();
            if (shop == null) return list;
            foreach (var it in shop.items) if (it != null && it.PaidWithGold && it.mapSprite != null) list.Add(it);
            list.Sort((x, y) => x.requiredLevel != y.requiredLevel ? x.requiredLevel.CompareTo(y.requiredLevel) : ((int)x.category).CompareTo((int)y.category));
            return list;
        }

        public ShopItem NextRare()
        {
            var l = RareRewards();
            return l.Count == 0 ? null : l[((state.rareIndex % l.Count) + l.Count) % l.Count];
        }

        /// <summary>Đủ xẻng: trừ xẻng, trả về công trình vàng được tặng (đặt miễn phí, không XP).</summary>
        public ShopItem ClaimRare()
        {
            if (state.shovels < ShovelsNeeded) return null;
            var it = NextRare();
            if (it == null) return null;
            int order = RareRewards().IndexOf(it) + 1; // số thứ tự trong danh sách thưởng xẻng (1 – 14)
            state.shovels -= ShovelsNeeded;
            state.rareIndex++;
            Tracking.ShovelReward(order, it.id);
            Debug.Log($"[Nhiệm vụ] Đổi xẻng lấy {it.displayName}");
            Changed?.Invoke();
            return it;
        }

        // ---------- Thành tích ----------

        public bool IsClaimed(Achievement a) => a != null && state.claimed.Contains(a.id);

        /// <summary>
        /// Toàn bộ thử thách trong tab Thành tích (không lọc theo level): nhận được lên đầu,
        /// rồi đang làm (giữ thứ tự Excel), đã nhận xuống cuối.
        /// </summary>
        public List<Achievement> VisibleAchievements()
        {
            var l = new List<Achievement>();
            if (catalog == null) return l;
            l.AddRange(catalog.achievements);
            int Rank(Achievement a) => IsClaimed(a) ? 2 : AchievementDone(a) ? 0 : 1;
            l.Sort((x, y) =>
            {
                int rx = Rank(x), ry = Rank(y);
                if (rx != ry) return rx.CompareTo(ry);
                return catalog.achievements.IndexOf(x).CompareTo(catalog.achievements.IndexOf(y));
            });
            return l;
        }

        public int ClaimableOrOpenCount()
        {
            if (catalog == null) return 0;
            int level = hud != null ? hud.level : 1, n = 0;
            foreach (var a in catalog.achievements) if (a.level <= level && !state.claimed.Contains(a.id)) n++;
            return n;
        }

        public bool AnyAchievementClaimable()
        {
            foreach (var a in VisibleAchievements()) if (!IsClaimed(a) && AchievementDone(a)) return true;
            return false;
        }

        public bool AchievementDone(Achievement a) => AchievementProgress(a) >= a.count;

        public bool ClaimAchievement(Achievement a)
        {
            if (a == null || state.claimed.Contains(a.id) || !AchievementDone(a)) return false;
            state.claimed.Add(a.id);
            if (hud != null) { hud.SetCoins(hud.coins + a.coin); hud.SetGold(hud.gold + a.gold); }
            Tracking.AchievementComplete(a.id, a.level, a.coin, a.gold);
            if (hud != null && a.coin > 0) Tracking.Earn(TrkCurrency.Coin, a.coin, TrkReason.Achievement, a.id, hud.coins);
            if (hud != null && a.gold > 0) Tracking.Earn(TrkCurrency.Gold, a.gold, TrkReason.Achievement, a.id, hud.gold);
            Debug.Log($"[Thành tích] {a.text}: +{ShopFormat.Number(a.coin)} xu, +{a.gold} nén vàng");
            Daily("QUEST_DONE", 1);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Tiến độ hiện tại (0..count).</summary>
        public int AchievementProgress(Achievement a)
        {
            int v;
            switch (a.action)
            {
                case "LOGIN_STREAK": v = state.loginStreak; break;
                case "POPULATION": v = buildings != null ? buildings.TotalPopulation : 0; break;
                case "JOBS": v = buildings != null ? buildings.TotalJobs : 0; break;
                case "SPEEDUP": v = state.speedups; break;
                case "BUY_LAND": v = state.landsBought; break;
                case "BUILD_ON_GRASS": v = CountBuildings(p => p.item.category != ShopCategory.ThuongMai); break;
                case "BUILD_TYPE": v = CountBuildings(p => CategoryName(p.item.category) == a.target); break;
                case "BUILD_RARE": v = CountBuildings(p => p.item.PaidWithGold); break; // "Công trình vàng"
                case "UPGRADE_TO_LV": v = CountBuildings(p => p.level >= 10); break;
                case "PLACE_DECO": v = DecoProgress(a); break;
                case "PLACE_TILE": v = TileProgress(a); break;
                default: v = 0; break;
            }
            return Mathf.Clamp(v, 0, a.count);
        }

        int CountBuildings(Func<BuildingLayer.PlacedInfo, bool> f)
        {
            int n = 0;
            if (buildings == null) return 0;
            foreach (var p in buildings.Placed()) if (f(p)) n++;
            return n;
        }

        // ----- làm đẹp: đếm cây theo loại + điều kiện "Kề ..." -----

        ShopItem ItemByCode(string text)
        {
            // "DECO_05 Cây đa cổ thụ" / "Kề RES_01 Nhà tranh sân phơi" -> khớp theo tên
            if (string.IsNullOrEmpty(text) || shop == null) return null;
            foreach (var it in shop.items)
                if (it != null && text.IndexOf(it.displayName, StringComparison.OrdinalIgnoreCase) >= 0) return it;
            return null;
        }

        static bool Touch(BuildingLayer.PlacedInfo p, int a, int b)
        {
            // ô (a,b) chạm cạnh hoặc góc với chân móng p (không nằm trong)
            bool inside = a >= p.a && a < p.a + p.size.x && b >= p.b && b < p.b + p.size.y;
            return !inside && a >= p.a - 1 && a <= p.a + p.size.x && b >= p.b - 1 && b <= p.b + p.size.y;
        }

        bool NearRoad(int a, int b, Func<string, bool> kind)
        {
            for (int da = -1; da <= 1; da++)
                for (int db = -1; db <= 1; db++)
                {
                    if (da == 0 && db == 0) continue;
                    int t = roads.GetCell(a + da, b + db);
                    if (t != 0 && kind(roads.StyleName(t))) return true;
                }
            return false;
        }

        int DecoProgress(Achievement a)
        {
            if (buildings == null) return 0;
            var placed = new List<BuildingLayer.PlacedInfo>(buildings.Placed());
            ShopItem tree = a.target != null && a.target.StartsWith("DECO") ? ItemByCode(a.target) : null;
            string cond = a.condition ?? "";
            ShopItem near = cond.StartsWith("Kề ") && !cond.Contains("ô ") ? ItemByCode(cond) : null;
            int n = 0;
            foreach (var p in placed)
            {
                if (p.item.category != ShopCategory.TrangTri) continue;
                if (tree != null && p.item != tree) continue;
                bool ok = true;
                if (near != null)
                {
                    ok = false;
                    foreach (var q in placed) if (q.item == near && Touch(q, p.a, p.b)) { ok = true; break; }
                }
                else if (cond.Contains("ô nước")) ok = NearRoad(p.a, p.b, k => k == "suoi");
                else if (cond.Contains("ô đường")) ok = NearRoad(p.a, p.b, k => k == "dat" || k == "gach");
                else if (cond.Contains("rìa khu đất")) ok = !roads.IsLand(p.a - 1, p.b) || !roads.IsLand(p.a + 1, p.b) || !roads.IsLand(p.a, p.b - 1) || !roads.IsLand(p.a, p.b + 1);
                if (ok) n++;
            }
            return n;
        }

        // ----- làm đường / suối: ô liền mạch, ô kề công trình -----

        int TileProgress(Achievement a)
        {
            if (roads == null) return 0;
            string kind = a.target != null && a.target.Contains("nước") ? "suoi" : a.target != null && a.target.Contains("gạch") ? "gach" : "dat";
            string cond = a.condition ?? "";
            var cells = new HashSet<long>();
            foreach (int v in roads.SaveCells())
            {
                int t = v % 16, i = v / 16;
                if (roads.StyleName(t) == kind) cells.Add(i);
            }
            var placed = buildings != null ? new List<BuildingLayer.PlacedInfo>(buildings.Placed()) : new List<BuildingLayer.PlacedInfo>();
            ShopItem near = ItemByCode(cond);
            Func<long, bool> touchesNear = c =>
            {
                int ca = (int)(c / RoadLayer.GridSize), cb = (int)(c % RoadLayer.GridSize);
                foreach (var q in placed) if (q.item == near && Touch(q, ca, cb)) return true;
                return false;
            };

            if (cond.Contains("nối")) // đường gạch liền mạch nối Cổng làng với Miếu
            {
                ShopItem from = null, to = null;
                foreach (var it in shop.items)
                {
                    if (it == null) continue;
                    int idx = cond.IndexOf(it.displayName, StringComparison.OrdinalIgnoreCase);
                    if (idx < 0) continue;
                    if (from == null) from = it; else to = it;
                }
                int best = 0;
                foreach (var comp in Components(cells))
                {
                    bool f = false, t2 = false;
                    foreach (var c in comp)
                    {
                        int ca = (int)(c / RoadLayer.GridSize), cb = (int)(c % RoadLayer.GridSize);
                        foreach (var q in placed) { if (q.item == from && Touch(q, ca, cb)) f = true; if (q.item == to && Touch(q, ca, cb)) t2 = true; }
                    }
                    int size = comp.Count;
                    best = Math.Max(best, f && t2 ? size : Math.Min(size, a.count - 1));
                }
                return best;
            }
            if (near != null && cond.Contains("liền mạch với dòng suối ≥")) // nước chạm Ao làng + dòng suối >= 25 ô
            {
                foreach (var comp in Components(cells))
                    if (comp.Count >= 25) foreach (var c in comp) if (touchesNear(c)) return a.count;
                return 0;
            }
            if (near != null) // N ô kề công trình (vd. 12 ô gạch kề Giếng làng)
            {
                int n = 0;
                foreach (var c in cells) if (touchesNear(c)) n++;
                return n;
            }
            if (cond.Contains("liền") || cond.Contains("nối liền")) // dòng / đường liền mạch dài nhất
            {
                int best = 0;
                foreach (var comp in Components(cells)) best = Math.Max(best, comp.Count);
                return best;
            }
            return cells.Count;
        }

        /// <summary>Các mảng ô nối cạnh (không tính góc).</summary>
        static List<List<long>> Components(HashSet<long> cells)
        {
            var seen = new HashSet<long>();
            var res = new List<List<long>>();
            var stack = new Stack<long>();
            long G = RoadLayer.GridSize;
            foreach (var start in cells)
            {
                if (seen.Contains(start)) continue;
                var comp = new List<long>();
                stack.Push(start); seen.Add(start);
                while (stack.Count > 0)
                {
                    long c = stack.Pop(); comp.Add(c);
                    long a = c / G, b = c % G;
                    long[] nb = { (a + 1) * G + b, (a - 1) * G + b, a * G + b + 1, a * G + b - 1 };
                    foreach (var n in nb) if (cells.Contains(n) && seen.Add(n)) stack.Push(n);
                }
                res.Add(comp);
            }
            return res;
        }
    }
}
