using System;
using System.Collections;
using System.Collections.Generic;
using LangCo.Analytics;
using LangCo.Gameplay;
using LangCo.Shop;
using LangCo.Tutorial;
using UnityEngine;
using Random = UnityEngine.Random;

namespace LangCo.Help
{
    /// <summary>
    /// Hệ "Giúp dân làng" (docs "Làng Cổ – 50 nhiệm vụ Giúp dân làng" + tab "Gameplay giúp dân", 07/12).
    /// - Mở ở Lv 3 (sau popup lên cấp), lời nhờ đầu tiên HELP_04 hiện ngay.
    /// - Chốt 08/12 (Excel tab Gameplay giúp dân): lời nhờ ra theo đợt, mỗi đợt 3 bong bóng khác nhau. Mỗi level có số đợt cố định,
    ///   cách nhau 12 × √(giờ ước lượng ở level, tab Level XP) phút, giới hạn 5–60; đợt đầu hiện ngay khi lên level; hết đợt thì dừng.
    ///   Lên level sớm: đợt chưa ra đẩy xuống đầu level mới (không cộng dồn). Tối đa 2 đợt chưa làm, đợt mới thay đợt cũ nhất.
    ///   XP ở lượt giúp 1, 4, 8 của level; lời nhờ lặp trong level chỉ Hạnh phúc, XP chuyển sang lượt kế tiếp chưa lặp.
    /// - Hạnh phúc = % cộng / trừ trên chỉ số mặt cười (phương án 1a): ≥ gốc thương mại ×1,1, tụt quá 30% ×0,9.
    /// - 10 kiểu thao tác: HelpManager.Run.cs; chọn công trình đích + lời tả: HelpManager.Plan.cs.
    /// </summary>
    [DefaultExecutionOrder(320)]
    public partial class HelpManager : MonoBehaviour
    {
        public static HelpManager Instance { get; private set; }

        [Serializable]
        public class Actor
        {
            public string sprite;       // Resources path
            public bool animal;
            public int ca, cb;          // ô đứng
            public bool hidden;         // đang nấp (HELP_37): phải tìm thấy trước
        }

        [Serializable]
        public class Leg
        {
            public int actor;                                   // chỉ số Bubble.actors (−1 = nhân vật nhờ)
            public List<int> via = new List<int>();             // chỉ số Bubble.targets phải đi ngang qua
            public int end = -1;                                // chỉ số Bubble.targets là đích; −1 = không
            public bool toStream;                               // đích: ô sát suối
            public bool brick;                                  // chỉ đi trên gạch (HELP_48)
            public bool shortest;                               // dài hơn 1,5 lần đường ngắn nhất: 80% thưởng
            public bool anyShop;                                // HELP_11: tới sạp nào cũng được
        }

        [Serializable]
        public class Bubble
        {
            public string quest;
            public List<string> targets = new List<string>();      // mã công trình đích
            public List<Vector2Int> cells = new List<Vector2Int>(); // ô góc của đúng căn đích
            public int ca, cb;                                     // ô nhân vật nhờ đứng
            public string npc;                                     // Resources path ảnh nhân vật
            public bool animal;
            public long createdUtc;
            public int batch;                                      // thuộc đợt nào (0 = bản lưu cũ)
            public string request, guide;
            public List<Actor> actors = new List<Actor>();         // nhân vật / con vật phụ (vẽ đường từ đây)
            public List<Leg> legs = new List<Leg>();               // các đường phải vẽ
            public int count;                                      // số lượng cần (cây, ô gạch, gà...)
            public float seconds;                                  // giới hạn thời gian (0 = không)
            public bool fruit;                                     // HELP_28: chỉ cây ăn quả
        }

        [Serializable]
        public class State
        {
            public bool unlocked, firstSpawned;
            public float bonus;                                  // Hạnh phúc cộng thêm (%) vào chỉ số mặt cười
            public long lastTickUtc, refillAtUtc;
            // theo level (người dùng 07/12 tối)
            public int levelKey;                                 // level đang tính
            public long levelStartUtc;                           // lúc lên level này
            public int levelHelps;                               // đã giúp trong level
            public long intervalTicks, nextSpawnUtc;             // cứ bao lâu 1 đợt; đợt kế tiếp lúc
            // đợt (08/12): plan = các đợt chưa ra của level, mỗi số là "đợt của level nào" (đợt dư của level trước đẩy xuống đầu)
            public List<int> plan = new List<int>();
            public int planVersion, batchSeq;
            public int xpGiven;                                  // đã cho XP mấy lượt trong level (tối đa xpSlots)
            public List<string> levelDone = new List<string>();  // lời nhờ đã giúp trong level (ra lại: chỉ Hạnh phúc)
            public int doneToastLevel;                           // đã báo "làng yên ổn" ở level này
            public List<Bubble> bubbles = new List<Bubble>();
            public List<string> recent = new List<string>();     // vừa làm xong
            public List<int> recentLeft = new List<int>();       // còn chặn bao nhiêu lượt sinh
            public int rareDay = -1;
            public List<string> seen = new List<string>();       // kiểu thao tác đã học
            public int pendingXp, pendingHappy;                  // đã giúp xong, chưa bấm Nhận ở popup cảm ơn
            // thanh Hạnh phúc "x/y" theo level (người dùng 08/12): x đã tích luỹ, y = tổng Hạnh phúc các lời nhờ đã xuất hiện trong level
            public float levelHappyGot;
            public int levelHappyNeed;
        }

        public State state = new State();

        HelpCatalog catalog;
        GameHud hud;
        BuildingLayer buildings;
        RoadLayer roads;
        LevelPopups levelPopups;
        MapCameraController camCtrl;
        HelpUi ui;
        Transform npcRoot;
        bool initialized;
        float nextTick;

        class Live { public Bubble data; public HelpNpc npc; public HelpUi.BubbleView view; }
        readonly List<Live> live = new List<Live>();

        void Awake() { Instance = this; }
        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (buildings != null) { buildings.helpTapInterceptor = null; buildings.helpBlockTaps = false; buildings.helpUpgradeFactor = null; }
            BuildingLayer.profitMultiplier = 1f; BuildingLayer.happinessBonusPct = 0f;
        }

        /// <summary>SaveSystem gọi khi nạp (trước khi hệ này dựng hình).</summary>
        public void LoadState(State saved)
        {
            if (saved == null) return;
            state = saved;
            if (state.bubbles == null) state.bubbles = new List<Bubble>();
            if (state.recent == null) state.recent = new List<string>();
            if (state.recentLeft == null) state.recentLeft = new List<int>();
            if (state.seen == null) state.seen = new List<string>();
            if (state.plan == null) state.plan = new List<int>();
            if (state.levelDone == null) state.levelDone = new List<string>();
            if (state.refillAtUtc > DateTime.UtcNow.AddMinutes(1).Ticks) state.refillAtUtc = 0; // tắt game giữa popup cảm ơn
            foreach (var b in state.bubbles)
            {
                if (b.actors == null) b.actors = new List<Actor>();
                if (b.legs == null) b.legs = new List<Leg>();
                if (b.cells == null) b.cells = new List<Vector2Int>();
            }
            // bong bóng bản cũ chưa ghi đúng căn đích → bỏ, sinh lại theo luật mới
            state.bubbles.RemoveAll(b => b.targets.Count > 0 && b.cells.Count < b.targets.Count);
            if (initialized) RebuildLive();
        }

        void Init()
        {
            initialized = true;
            catalog = HelpCatalog.Load();
            hud = GetComponent<GameHud>();
            if (hud == null) hud = FindFirstObjectByType<GameHud>();
            buildings = FindFirstObjectByType<BuildingLayer>();
            roads = FindFirstObjectByType<RoadLayer>();
            levelPopups = FindFirstObjectByType<LevelPopups>();
            if (catalog == null || hud == null || buildings == null || roads == null)
            {
                Debug.LogWarning("[Giúp dân] Thiếu HelpCatalog (Resources/Help) hoặc HUD / BuildingLayer / RoadLayer — tắt hệ Giúp dân");
                enabled = false;
                return;
            }
            ui = gameObject.AddComponent<HelpUi>();
            ui.Init(hud, buildings);
            npcRoot = new GameObject("HelpNpcs").transform;
            buildings.Collected += OnCollected;
            // bản lưu cũ (trước khi có thanh x/y): tính y từ các bong bóng đang có
            if (state.unlocked && state.levelHappyNeed == 0)
                foreach (var ob in state.bubbles) { var oq = catalog.Get(ob.quest); if (oq != null) state.levelHappyNeed += oq.happiness; }
            RebuildLive();
            UpdateHappyBar();
            Debug.Log($"[Giúp dân] Sẵn sàng: Lv {hud.level}, {(state.unlocked ? "đã mở" : "chưa mở")}, {state.bubbles.Count} bong bóng, " +
                      $"level này đã giúp {state.levelHelps}, còn {state.plan.Count} đợt chưa ra, " +
                      $"cứ {IntervalText()} 1 đợt, Hạnh phúc {state.bonus:+0.#;-0.#;0}%" +
                      (ui.HappyIcon == null ? " — KHÔNG thấy icon mặt cười" : ""));
        }

        string IntervalText()
        {
            double m = TimeSpan.FromTicks(state.intervalTicks).TotalMinutes;
            return m >= 1 ? $"{m:0.#} phút" : $"{TimeSpan.FromTicks(state.intervalTicks).TotalSeconds:0} giây";
        }

        void RebuildLive()
        {
            foreach (var l in live) { if (l.npc != null) Destroy(l.npc.gameObject); HelpUi.Remove(l.view); }
            live.Clear();
            foreach (var b in state.bubbles) { FixSpots(b); AddLive(b); } // người dùng 08/12: không đứng khuất sau công trình
        }

        void AddLive(Bubble b)
        {
            var sprite = Resources.Load<Sprite>(b.npc);
            var q = catalog.Get(b.quest);
            if (q != null) BuildTexts(q, b); // bong bóng cũ trong file lưu: lấy chữ theo bản mới nhất
            var l = new Live { data = b };
            l.npc = HelpNpc.Create(npcRoot, roads, buildings.spriteMaterial, sprite, b.animal, new Vector2Int(b.ca, b.cb));
            l.view = ui.NewBubble(() => OnBubbleTapped(l));
            live.Add(l);
        }

        // =====================================================================
        // Vòng lặp
        // =====================================================================

        void Update()
        {
            if (!initialized) { Init(); if (!enabled) return; }
            if (Time.unscaledTime >= nextTick) { nextTick = Time.unscaledTime + 1f; Tick(DateTime.UtcNow); }
            UpdateRun();
        }

        void LateUpdate()
        {
            if (!initialized || ui == null) return;
            var now = DateTime.UtcNow.Ticks;
            foreach (var l in live)
            {
                if (l.npc == null || l.view == null) continue;
                bool hide = active == l;  // đang giúp: bong bóng ẩn
                l.view.rt.gameObject.SetActive(!hide);
                if (!hide) ui.PlaceBubble(l.view, l.npc.Head, IsRare(l.data), IsSad(l.data, now));
            }
        }

        static int Today => (int)(DateTime.Now.Date - new DateTime(2026, 1, 1)).TotalDays;

        void Tick(DateTime nowUtc)
        {
            long now = nowUtc.Ticks;
            TrackLevel(now); // đo thời gian từng level kể cả trước khi mở khoá (để có số cho Lv 3)
            ChainPoll();

            if (!state.unlocked)
            {
                ApplyHappiness();
                if (hud.level >= catalog.unlockLevel && !Blocked()) Unlock(now);
                return;
            }

            // tắt game lúc popup cảm ơn chưa bấm Nhận: cộng luôn ở lần vào sau
            if (!thanking && (state.pendingXp > 0 || state.pendingHappy > 0)) { int x = state.pendingXp, h = state.pendingHappy; ClaimXp(x); ClaimHappy(h); }

            if (state.lastTickUtc <= 0) state.lastTickUtc = now;
            TrackSad(state.lastTickUtc, now);
            Drain(state.lastTickUtc, now);
            state.lastTickUtc = now;

            // công trình đích đã bị phá / cất kho → bỏ bong bóng đó
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i] != active && !TargetsExist(live[i].data)) { Debug.Log($"[Giúp dân] Bỏ {live[i].data.quest}: công trình đích không còn"); Tracking.HelpBubbleDropped(live[i].data.quest, "target_removed"); RemoveLive(live[i], false); }

            // vừa xây / dời công trình che mất nhân vật đang chờ → bước ra chỗ thoáng (người dùng 08/12)
            if (!buildings.HelpPlacing)
            {
                all = buildings.HelpBuildings();
                foreach (var l in live)
                {
                    if (l == active || l.npc == null || l.npc.Gone) continue;
                    var cell = new Vector2Int(l.data.ca, l.data.cb);
                    if (Visible(cell, all)) continue;
                    FixSpots(l.data);
                    if (l.data.ca != cell.x || l.data.cb != cell.y) l.npc.MoveTo(new Vector2Int(l.data.ca, l.data.cb), null);
                }
            }

            if (!ChainOn && !state.firstSpawned && !Blocked()) { if (SpawnFirst()) state.firstSpawned = true; }

            // tới hạn thì ra 1 đợt (3 bong bóng); hết số đợt của level thì dừng tới khi lên level (chốt 08/12: 1a)
            if (!ChainOn && !thanking && active == null && !Blocked() && now >= state.refillAtUtc && now >= state.nextSpawnUtc && state.plan.Count > 0)
            {
                long iv = Math.Max(state.intervalTicks, TimeSpan.FromMinutes(1).Ticks);
                // thoát game lâu: đồng hồ vẫn chạy nhưng chỉ giữ 2 đợt mới nhất — các đợt cũ hơn coi như đã qua
                long due = 1 + Math.Min(1000, (now - state.nextSpawnUtc) / iv);
                int skip = (int)Math.Min(Math.Max(0, due - catalog.maxPendingBatches), state.plan.Count - 1);
                if (skip > 0)
                {
                    state.plan.RemoveRange(0, skip);
                    state.nextSpawnUtc += iv * skip;
                    Debug.Log($"[Giúp dân] Thoát game lâu: bỏ {skip} đợt cũ, chỉ giữ {catalog.maxPendingBatches} đợt mới nhất");
                }
                if (SpawnBatch(now, state.plan[0]) > 0)
                {
                    state.plan.RemoveAt(0);
                    state.nextSpawnUtc += iv;
                }
                else state.nextSpawnUtc = now + TimeSpan.FromMinutes(1).Ticks; // chưa có lời nhờ hợp: thử lại sau 1 phút
            }

            ApplyHappiness();
            UpdateHappyBar();
        }

        /// <summary>Thanh mặt cười trên HUD: "x/y" khi Giúp dân đã mở (từ Lv 3), trước đó 1 số như cũ.</summary>
        void UpdateHappyBar()
        {
            if (hud == null) return;
            if (!state.unlocked) { hud.SetHappinessPair(0, -1); return; }
            hud.SetHappinessPair(Mathf.FloorToInt(state.levelHappyGot + 0.001f), state.levelHappyNeed);
        }

        const int PlanVersion = 1;

        /// <summary>
        /// Lên level (chốt 08/12): level có số đợt cố định = cột X (giờ ước lượng tab Level XP). Đợt của level trước chưa kịp ra
        /// (người chơi nhanh hơn dự kiến) được đẩy xuống đầu level mới, vẫn lấy lời nhờ của level cũ; tổng số đợt của level mới
        /// không đổi (đẩy xuống, không cộng dồn). Đợt đầu hiện ngay, sau đó cứ a × √giờ phút 1 đợt.
        /// </summary>
        void TrackLevel(long now)
        {
            if (state.levelKey == hud.level)
            {
                if (state.planVersion != PlanVersion) // bản lưu trước 08/12: dựng kế hoạch đợt cho level đang chơi
                {
                    BuildPlan(null);
                    state.xpGiven = 0;
                    foreach (int s in catalog.xpSlots) if (s <= state.levelHelps) state.xpGiven++;
                    if (state.nextSpawnUtc <= 0) state.nextSpawnUtc = now;
                }
                return;
            }
            var leftover = state.planVersion == PlanVersion && state.levelKey > 0 ? new List<int>(state.plan) : null;
            int old = state.levelKey;
            state.levelKey = hud.level;
            state.levelStartUtc = now;
            state.levelHelps = 0;
            state.xpGiven = 0;
            state.levelDone.Clear();
            state.levelHappyGot = 0f;
            state.levelHappyNeed = 0;
            foreach (var ob in state.bubbles) { var oq = catalog.Get(ob.quest); if (oq != null) state.levelHappyNeed += oq.happiness; }
            BuildPlan(leftover);
            state.nextSpawnUtc = now; // đợt đầu tiên của level hiện ngay
            int carried = 0;
            foreach (int t in state.plan) if (t != hud.level) carried++;
            Debug.Log($"[Giúp dân] Level {old} → {hud.level}: {state.plan.Count} đợt × {catalog.batchSize} lời nhờ, cứ {IntervalText()} 1 đợt" +
                      (carried > 0 ? $" ({carried} đợt đầu là đợt Lv {old} chưa kịp ra, đẩy xuống)" : ""));
        }

        void BuildPlan(List<int> leftover)
        {
            state.planVersion = PlanVersion;
            state.plan.Clear();
            int lv = hud.level;
            state.intervalTicks = TimeSpan.FromMinutes(catalog.BatchMinutes(lv)).Ticks;
            if (lv < catalog.unlockLevel) return; // chưa mở Giúp dân
            int n = catalog.BatchCount(lv);
            if (leftover != null) foreach (int t in leftover) if (state.plan.Count < n) state.plan.Add(t);
            while (state.plan.Count < n) state.plan.Add(lv);
        }

        /// <summary>Đã ra hết đợt của level và giúp hết bong bóng.</summary>
        bool DoneForLevel => state.plan.Count == 0 && state.bubbles.Count == 0;

        /// <summary>Đưa Hạnh phúc ± vào chỉ số mặt cười (BuildingLayer.RecalcStats) và hệ số lợi nhuận.</summary>
        void ApplyHappiness()
        {
            float pct = state.unlocked ? Mathf.Round(state.bonus * 10f) / 10f : 0f;
            // docs: 100% → +10%; 70–99% → bình thường; 50–69% → −10%. Ở đây 0 = điểm gốc = 100%.
            BuildingLayer.profitMultiplier = !state.unlocked ? 1f : pct >= 0f ? 1.1f : pct < catalog.penaltyBelow ? 0.9f : 1f;
            if (state.unlocked) // Firebase: thanh Hạnh phúc đổi mức (chỉ gửi khi mức thay đổi)
                Tracking.HappinessTierChanged(pct >= 0f ? TrkHappinessTier.Full : pct < catalog.penaltyBelow ? TrkHappinessTier.Low : TrkHappinessTier.Normal,
                                              Mathf.FloorToInt(state.levelHappyGot + 0.001f), state.levelHappyNeed);
            if (!Mathf.Approximately(BuildingLayer.happinessBonusPct, pct))
            {
                BuildingLayer.happinessBonusPct = pct;
                buildings.RecalcStats();
            }
        }

        bool Blocked() =>
            (levelPopups != null && levelPopups.LevelUpOpen) ||
            (TutorialManager.Instance != null && TutorialManager.Instance.Running);

        void Unlock(long now)
        {
            state.unlocked = true;
            state.bonus = 0f;
            state.lastTickUtc = now;
            Debug.Log("[Giúp dân] Mở khoá ở Lv " + hud.level);
            Tracking.HelpUnlock();
            if (SpawnFirst()) state.firstSpawned = true;
            ApplyHappiness();
            FindFirstObjectByType<SaveSystem>()?.Save();
        }

        bool IsSad(Bubble b, long now) => now - b.createdUtc > TimeSpan.FromHours(catalog.sadAfterHours).Ticks;

        /// <summary>Firebase: bong bóng vừa chuyển sang mặt buồn trong khoảng (from, to], kể cả lúc tắt game.</summary>
        void TrackSad(long from, long to)
        {
            if (to <= from) return;
            long sadAfter = TimeSpan.FromHours(catalog.sadAfterHours).Ticks;
            foreach (var b in state.bubbles)
            {
                long sadAt = b.createdUtc + sadAfter;
                if (sadAt > from && sadAt <= to) Tracking.HelpBubbleSad(b.quest);
            }
        }

        /// <summary>Firebase: một đợt lời nhờ vừa xuất hiện.</summary>
        void TrackWave(int tagLevel)
        {
            var ids = new List<string>();
            foreach (var b in state.bubbles) if (b.batch == spawnBatch) ids.Add(b.quest);
            if (ids.Count > 0) Tracking.HelpWaveSpawn(spawnBatch, ids.ToArray(), tagLevel != hud.level);
        }
        bool IsRare(Bubble b) { var q = catalog.Get(b.quest); return q != null && q.rare; }

        /// <summary>Mỗi bong bóng buồn (quá 2 giờ) làm Hạnh phúc giảm 2%/giờ, không dưới −50%. Tính cả lúc tắt game.</summary>
        void Drain(long from, long to)
        {
            if (to <= from) return;
            long sadAfter = TimeSpan.FromHours(catalog.sadAfterHours).Ticks;
            double hours = 0;
            foreach (var b in state.bubbles)
            {
                long start = Math.Max(from, b.createdUtc + sadAfter);
                if (to > start) hours += TimeSpan.FromTicks(to - start).TotalHours;
            }
            if (hours <= 0 || state.bonus <= catalog.happinessMin) return;
            state.bonus = Mathf.Max(catalog.happinessMin, state.bonus - (float)(hours * catalog.sadDrainPerHour));
            state.levelHappyGot = Mathf.Max(0f, state.levelHappyGot - (float)(hours * catalog.sadDrainPerHour));
        }

        // =====================================================================
        // Sinh bong bóng
        // =====================================================================

        /// <summary>Đợt đầu tiên khi mở Giúp dân (Lv 3): HELP_04 (có hướng dẫn) + 2 lời nhờ khác, cùng lúc.</summary>
        bool SpawnFirst()
        {
            var q = catalog.Get(catalog.firstQuest);
            if (q == null) return false;
            long now = DateTime.UtcNow.Ticks;
            int tag = state.plan.Count > 0 ? state.plan[0] : hud.level;
            ReplaceOldBatches();
            spawnBatch = ++state.batchSeq;
            if (!TrySpawn(q, now, out _)) return false;
            for (int i = 1; i < catalog.batchSize; i++) SpawnRandom(now, tag);
            TrackWave(tag);
            if (state.plan.Count > 0) state.plan.RemoveAt(0);
            state.nextSpawnUtc = now + Math.Max(state.intervalTicks, TimeSpan.FromMinutes(1).Ticks);
            return true;
        }

        int spawnBatch; // đợt đang sinh (gắn vào Bubble.batch)

        /// <summary>Ra 1 đợt: tối đa 3 bong bóng khác nhau, chọn trong lời nhờ đã mở tới level của đợt. Trả về số bong bóng ra được.</summary>
        int SpawnBatch(long now, int tagLevel)
        {
            ReplaceOldBatches();
            spawnBatch = ++state.batchSeq;
            int n = 0;
            for (int i = 0; i < catalog.batchSize; i++) if (SpawnRandom(now, tagLevel)) n++;
            if (n > 0) TrackWave(tagLevel);
            Debug.Log($"[Giúp dân] Đợt mới ({n} lời nhờ, đợt của Lv {tagLevel}), còn {state.plan.Count - (n > 0 ? 1 : 0)} đợt trong level");
            return n;
        }

        /// <summary>Đủ 2 đợt chưa làm thì đợt mới thay đợt cũ nhất (Hạnh phúc của bong bóng bị thay vẫn tính vào y: thanh không đầy).</summary>
        void ReplaceOldBatches()
        {
            while (true)
            {
                var ids = new List<int>();
                foreach (var l in live) if (l != active && !ids.Contains(l.data.batch)) ids.Add(l.data.batch);
                if (ids.Count < catalog.maxPendingBatches) return;
                ids.Sort();
                int oldest = ids[0];
                for (int i = live.Count - 1; i >= 0; i--)
                    if (live[i] != active && live[i].data.batch == oldest)
                    {
                        Debug.Log($"[Giúp dân] Đợt mới thay đợt cũ: bỏ {live[i].data.quest} chưa làm");
                        var rq = catalog.Get(live[i].data.quest);
                        Tracking.HelpBubbleReplaced(live[i].data.quest, rq != null ? rq.happiness : 0);
                        RemoveLive(live[i], false, done: true);
                    }
            }
        }

        bool SpawnRandom(long now, int maxLevel, bool ignoreRecent = false)
        {
            // lượt sinh này: bớt 1 lượt chặn của các lời nhờ vừa làm
            for (int i = state.recent.Count - 1; i >= 0; i--)
                if (--state.recentLeft[i] < 0) { state.recent.RemoveAt(i); state.recentLeft.RemoveAt(i); }

            bool rareTurn = state.rareDay != Today && Random.value < catalog.rareChance;
            if (TryPool(now, maxLevel, rareTurn, ignoreRecent)) return true;
            if (!ignoreRecent && TryPool(now, maxLevel, rareTurn, true)) { Debug.Log("[Giúp dân] Ít lời nhờ hợp với làng — tạm bỏ luật không lặp 3 lượt"); return true; }
            return false;
        }

        bool TryPool(long now, int maxLevel, bool rareTurn, bool ignoreRecent)
        {
            var pool = new List<HelpQuest>();
            foreach (var q in catalog.quests)
            {
                if (q == null || q.level > maxLevel) continue;
                if (q.rare && (!rareTurn || state.rareDay == Today)) continue;
                if ((!ignoreRecent && state.recent.Contains(q.id)) || state.bubbles.Exists(b => b.quest == q.id)) continue;
                pool.Add(q);
            }
            // trộn rồi thử lần lượt (lời nhờ thiếu công trình / đường thì bỏ qua); ưu tiên lời nhờ chưa làm trong level, hết mới lặp
            for (int i = pool.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (pool[i], pool[j]) = (pool[j], pool[i]); }
            var order = new List<HelpQuest>();
            if (rareTurn) foreach (var q in pool) if (q.rare) order.Add(q);
            foreach (var q in pool) if (!order.Contains(q) && !state.levelDone.Contains(q.id)) order.Add(q);
            foreach (var q in pool) if (!order.Contains(q)) order.Add(q);
            foreach (var q in order) if (TrySpawn(q, now, out _)) { if (q.rare) { state.rareDay = Today; Tracking.HelpRare(q.id); } return true; }
            return false;
        }

        bool TrySpawn(HelpQuest q, long now, out string why)
        {
            var b = new Bubble { quest = q.id, createdUtc = now, batch = spawnBatch };
            PickArt(q.character, b);
            why = Plan(q, b);
            if (why != null) return false;
            BuildTexts(q, b);
            state.bubbles.Add(b);
            state.levelHappyNeed += q.happiness;
            UpdateHappyBar();
            AddLive(b);
            var all = buildings.HelpBuildings();
            var tell = new List<string>();
            for (int i = 0; i < b.targets.Count; i++)
            {
                var m = Find(b, i, all);
                int copies = m.HasValue ? HelpClues.Copies(m.Value, all) : 0;
                tell.Add($"{b.targets[i]} @({b.cells[i].x},{b.cells[i].y}) ×{copies}");
            }
            Debug.Log($"[Giúp dân] Bong bóng mới: {q.id} {q.title} ({q.character}) → {string.Join(" | ", tell)}\n  Lời nhờ: {b.request}\n  Cách giúp: {b.guide}");
            return true;
        }

        /// <summary>Thử (menu Editor, lúc Play): sinh ngay 1 lời nhờ bất kỳ hợp với làng, bỏ qua giờ chờ và giới hạn 10.</summary>
        public void DebugSpawnNow()
        {
            if (!CheckDebug()) return;
            int before = state.bubbles.Count;
            spawnBatch = ++state.batchSeq;
            SpawnRandom(DateTime.UtcNow.Ticks, hud.level, ignoreRecent: true);
            if (state.bubbles.Count == before) Debug.Log("[Giúp dân] Không sinh được: chưa có lời nhờ nào hợp với làng (thiếu công trình / đường)");
        }

        /// <summary>Thử 1 lời nhờ cụ thể (cửa sổ "Giúp dân: thử từng lời nhờ"), bỏ qua level mở, giờ chờ, giới hạn.</summary>
        public void DebugSpawn(string id)
        {
            if (!CheckDebug()) return;
            var q = catalog.Get(id);
            if (q == null) { Debug.LogWarning("[Giúp dân] Không có lời nhờ " + id); return; }
            var same = live.Find(x => x.data.quest == id && x != active);
            if (same != null) RemoveLive(same, false);
            spawnBatch = ++state.batchSeq;
            if (state.bubbles.Count >= catalog.batchSize * catalog.maxPendingBatches)
            {
                var old = live.Find(x => x != active);
                if (old != null) RemoveLive(old, false);
            }
            if (TrySpawn(q, DateTime.UtcNow.Ticks, out var why))
            {
                var l = live[live.Count - 1];
                StartCoroutine(PanTo(l.npc.transform.position, 0.4f));
            }
            else
            {
                Debug.LogWarning($"[Giúp dân] Chưa sinh được {id} {q.title}: {why}");
                ui.Toast($"{id} {q.title} chưa làm được: {why}", 6f);
            }
        }

        /// <summary>Thử: mọi công trình thương mại có tiền chờ thu ngay (để thử HELP_36).</summary>
        public void DebugShopsReady()
        {
            if (!CheckDebug()) return;
            int n = buildings.HelpMakeShopsReady();
            ui.Toast($"Đã cho {n} công trình thương mại có tiền chờ thu.", 4f);
        }

        // ---------------------------------------------------------------- chơi liên tục (thử)

        /// <summary>Đang chơi thử liên tục: giúp xong lời nhờ này thì tự ra lời nhờ kế tiếp (luật sinh thường tạm dừng).</summary>
        public bool ChainOn { get; private set; }
        public int ChainIndex { get; private set; }
        public readonly List<string> ChainSkipped = new List<string>();
        public string ChainCurrent { get; private set; }
        public int ChainDone { get; private set; }

        /// <summary>Chơi lần lượt 50 lời nhờ từ vị trí start: lời nhờ làng chưa làm được thì bỏ qua (ghi lý do), tự mở popup.</summary>
        public void DebugPlayAll(int start)
        {
            if (!CheckDebug()) return;
            if (active != null) StopHelp();
            for (int i = live.Count - 1; i >= 0; i--) RemoveLive(live[i], false);
            ChainOn = true; ChainIndex = Mathf.Max(0, start); ChainSkipped.Clear(); chainWaiting.Clear(); chainWaitToast = false; ChainDone = 0; ChainCurrent = null;
            Debug.Log($"[Giúp dân] Chơi liên tục từ {catalog.quests[Mathf.Min(ChainIndex, catalog.quests.Count - 1)].id}");
            ChainNext();
        }

        /// <summary>Bỏ qua lời nhờ đang chơi, sang lời nhờ kế tiếp.</summary>
        public void DebugChainSkip()
        {
            if (!ChainOn) return;
            if (active != null) StopHelp();
            for (int i = live.Count - 1; i >= 0; i--) RemoveLive(live[i], false);
            ChainNext();
        }

        public void DebugChainStop()
        {
            ChainOn = false; ChainCurrent = null;
            Debug.Log("[Giúp dân] Dừng chơi liên tục");
        }

        /// <summary>
        /// Người dùng 08/12: lời nhờ làng chưa làm được (chưa xây công trình cộng đồng / chưa có đường...) tự đẩy xuống
        /// cuối hàng; khi người chơi xây xong thì lời nhờ đó mới ra. Hết hàng mà còn lời nhờ chờ thì cứ vài giây thử lại.
        /// </summary>
        readonly List<string> chainWaiting = new List<string>();
        bool chainWaitToast;
        float chainRetryAt;

        void ChainNext()
        {
            ChainCurrent = null;
            // 1) lời nhờ chính trong hàng
            var pushed = new List<string>();
            while (ChainOn && ChainIndex < catalog.quests.Count)
            {
                var q = catalog.quests[ChainIndex++];
                if (q == null) continue;
                // 08/12: báo rõ (popup) lời nhờ nào bị đẩy xuống và vì sao — đừng lặng lẽ nhảy sang lời nhờ sau
                chainNotice = pushed.Count > 0 ? string.Join("\n", pushed) + $"\n→ Làm {q.id} {q.title} trước, đủ điều kiện sẽ tự quay lại." : null;
                if (ChainTry(q)) return;
                chainNotice = null;
                chainWaiting.Add(q.id);
                pushed.Add($"{q.id} {q.title} chưa làm được: {LastWhy}");
                Debug.Log($"[Giúp dân] Chơi liên tục — đẩy {q.id} {q.title} xuống cuối: {LastWhy}");
            }
            // 2) hết hàng: thử lại các lời nhờ đang chờ (có thể người chơi vừa xây xong)
            if (ChainRetryWaiting()) return;
            RefreshWaitingText();
            if (!ChainOn) return;
            if (chainWaiting.Count == 0)
            {
                ChainOn = false;
                string msg = $"Đã chơi hết! Làm xong {ChainDone} lời nhờ.";
                Debug.Log("[Giúp dân] " + msg);
                ui.Toast(msg, 6f);
                return;
            }
            if (!chainWaitToast)
            {
                chainWaitToast = true;
                ui.Toast($"Còn {chainWaiting.Count} lời nhờ chưa đủ điều kiện (xem cửa sổ thử / Console). Đủ điều kiện là lời nhờ tự hiện.", 6f);
                Debug.Log("[Giúp dân] Chờ xây:\n  " + string.Join("\n  ", ChainSkipped));
            }
            chainRetryAt = Time.unscaledTime + 3f;
        }

        string LastWhy;

        bool ChainTry(HelpQuest q)
        {
            if (!TrySpawn(q, DateTime.UtcNow.Ticks, out var why)) { LastWhy = why; return false; }
            ChainCurrent = q.id;
            chainWaiting.Remove(q.id);
            RefreshWaitingText();
            StartCoroutine(ChainOpen(live[live.Count - 1]));
            return true;
        }

        bool ChainRetryWaiting()
        {
            foreach (var id in new List<string>(chainWaiting))
            {
                var q = catalog.Get(id);
                if (q == null) { chainWaiting.Remove(id); continue; }
                if (ChainTry(q)) return true;
            }
            return false;
        }

        void RefreshWaitingText()
        {
            ChainSkipped.Clear();
            foreach (var id in chainWaiting)
            {
                var q = catalog.Get(id);
                if (q == null) continue;
                var b = new Bubble { quest = id };
                PickArt(q.character, b);
                ChainSkipped.Add($"{id} {q.title}: {Plan(q, b) ?? "làm được rồi"}");
            }
        }

        /// <summary>Đang chờ xây: thử lại vài giây một lần (Tick gọi).</summary>
        void ChainPoll()
        {
            if (!ChainOn || ChainCurrent != null || active != null || thanking || ui.PopupOpen || Time.unscaledTime < chainRetryAt) return;
            chainRetryAt = Time.unscaledTime + 3f;
            if (ChainRetryWaiting()) { ui.Toast("Bạn vừa xây xong công trình — có lời nhờ mới!", 3f); return; }
            RefreshWaitingText();
        }

        string chainNotice; // 08/12: lời nhờ vừa bị đẩy xuống — hiện popup trước khi mở lời nhờ kế

        IEnumerator ChainOpen(Live l)
        {
            if (!string.IsNullOrEmpty(chainNotice))
            {
                string text = chainNotice; chainNotice = null;
                var o = Overlay();
                if (o != null)
                {
                    tutTapped = false;
                    o.Show(text, blockInput: false, tapToContinue: true, top: false, isTip: true, showSkip: false, noDim: true);
                    o.LetMapThrough();
                    while (!tutTapped && o.Visible) yield return null;
                    o.Hide();
                    yield return null;
                }
            }
            if (l.npc != null) yield return PanTo(l.npc.transform.position, 0.4f);
            yield return new WaitForSeconds(0.3f);
            if (ChainOn && live.Contains(l) && active == null && !ui.PopupOpen) OnBubbleTapped(l);
        }

        /// <summary>Thử: xoá hết bong bóng trên map.</summary>
        public void DebugClear()
        {
            if (!CheckDebug()) return;
            if (active != null) StopHelp();
            for (int i = live.Count - 1; i >= 0; i--) RemoveLive(live[i], false);
        }

        bool CheckDebug()
        {
            if (!enabled) { Debug.LogWarning("[Giúp dân] Hệ Giúp dân đang tắt (thiếu dữ liệu) — xem cảnh báo đầu Console"); return false; }
            if (!initialized) { Debug.Log("[Giúp dân] Đang khởi động, thử lại sau 1 giây"); return false; }
            if (!state.unlocked)
            {
                // chơi thử: mở khoá luôn, không cần đợi Lv 3
                state.unlocked = true; state.firstSpawned = true; state.lastTickUtc = DateTime.UtcNow.Ticks;
                ApplyHappiness();
                Debug.Log("[Giúp dân] Chơi thử: mở khoá Giúp dân ngay (chưa tới Lv " + catalog.unlockLevel + ")");
            }
            return true;
        }

        // =====================================================================
        // Mở popup
        // =====================================================================

        /// <summary>
        /// Có XP nếu làm xong lời nhờ này: lượt giúp thứ 1, 4, 8 trong level. Lời nhờ đã giúp trong level mà ra lại thì chỉ
        /// Hạnh phúc, lượt XP đó chuyển sang lượt giúp kế tiếp chưa lặp. Level tối đa: không XP.
        /// </summary>
        bool GivesXp(HelpQuest q) =>
            hud.XpForNext > 0 && state.xpGiven < catalog.xpSlots.Length &&
            state.levelHelps + 1 >= catalog.xpSlots[state.xpGiven] && !state.levelDone.Contains(q.id);

        int XpFor(HelpQuest q)
        {
            int need = hud.XpForNext;
            if (need <= 0) return 0; // level tối đa: chỉ Hạnh phúc
            float f = catalog.xpFactor[Mathf.Clamp((int)q.difficulty, 0, catalog.xpFactor.Length - 1)];
            return Mathf.Max(5, Mathf.RoundToInt(need * f / 5f) * 5);
        }

        void OnBubbleTapped(Live l)
        {
            if (active != null || thanking || ui.PopupOpen || l.npc == null) return;
            var q = catalog.Get(l.data.quest);
            if (q == null) return;
            StartCoroutine(PanTo(l.npc.transform.position, 0.35f));
            bool gives = GivesXp(q);
            int xp = gives ? XpFor(q) : 0;
            string note = hud.XpForNext <= 0 ? "Cấp tối đa: lời nhờ chỉ thưởng Hạnh phúc"
                        : gives ? null
                        : state.levelDone.Contains(q.id) ? "Level này bạn đã giúp lời nhờ này rồi — lần này chỉ thưởng Hạnh phúc"
                        : "Lần giúp này chỉ thưởng Hạnh phúc (mỗi level có 3 lần được XP)";
            AudioManager.PlayClick();
            ui.ShowPopup(Portrait(l.data), l.data.animal, q.title, q.character, l.data.request, l.data.guide,
                         xp, note, q.happiness, () => StartHelp(l), null);
        }

        /// <summary>
        /// Ảnh to, nét cho popup (Resources/Help/Portraits: 11 cư dân cắt từ Art/Nhanvat/Nhân vật.png, ông cụ, bà cụ).
        /// Ảnh trên map (Menu/People cao 192 px, Help/People có mipmap) phóng to sẽ mờ, chỉ dùng khi chưa có chân dung.
        /// </summary>
        static Sprite Portrait(Bubble b)
        {
            string path = b.npc ?? "";
            string file = path.Substring(path.LastIndexOf('/') + 1);
            string key = file.StartsWith("nhanvat_") ? "cu_dan_" + file.Substring(8) : file;
            var s = Resources.Load<Sprite>("Help/Portraits/" + key);
            return s != null ? s : Resources.Load<Sprite>(path);
        }

        IEnumerator PanTo(Vector3 world, float dur)
        {
            var cam = Camera.main;
            if (cam == null) yield break;
            var from = cam.transform.position;
            var to = new Vector3(world.x, world.y, from.z);
            for (float t = 0f; t < dur && cam != null; t += Time.unscaledDeltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / dur, 3f);
                cam.transform.position = Vector3.Lerp(from, to, k);
                yield return null;
            }
        }

        // =====================================================================
        // Xong: cảm ơn + thưởng
        // =====================================================================

        /// <summary>
        /// Giúp xong (người dùng 07/12): nhân vật ra đứng trước nhà đích, nhảy mừng → popup Cảm ơn → bấm Nhận:
        /// sao XP bay vào khung tròn level, mặt cười bay vào chỉ số mặt cười (cộng khi bay tới) → nhân vật vẫy chào rồi đi.
        /// factor &lt; 1: chạm nhanh thiếu khi hết giờ / đường vẽ quá dài.
        /// </summary>
        void Complete(float factor, BuildingLayer.MapBuilding? home)
        {
            var l = active;
            var q = catalog.Get(l.data.quest);
            EndRun(keepNpc: true);

            foreach (var a in q.actions) MarkSeen(a); // làm xong lần đầu → lần sau không hướng dẫn nữa
            factor = Mathf.Clamp01(factor);
            bool gives = GivesXp(q);
            int xp = gives ? Mathf.RoundToInt(XpFor(q) * factor / 5f) * 5 : 0;
            int happy = Mathf.RoundToInt(q.happiness * factor);
            bool trkRepeat = state.levelDone.Contains(q.id); // Firebase: lời nhờ đã làm trong level này
            if (gives) state.xpGiven++;
            state.levelHelps++;
            if (!state.levelDone.Contains(q.id)) state.levelDone.Add(q.id);
            state.refillAtUtc = long.MaxValue; // bong bóng mới chờ tới khi bấm Nhận (ThankSteps đặt lại)
            state.recent.Add(q.id); state.recentLeft.Add(catalog.noRepeatSpawns);
            // phần thưởng lưu tạm trong state: tắt game giữa chừng vẫn được cộng ở lần vào sau
            state.pendingXp += xp; state.pendingHappy += happy;
            RemoveLive(l, false, keepNpc: true, done: true);
            TrackHelpComplete(q, trkRepeat, factor, gives, xp, happy);
            Debug.Log($"[Giúp dân] Xong {q.id} {q.title}: +{xp} XP, +{happy}% Hạnh phúc (level này đã giúp {state.levelHelps}, còn {state.plan.Count} đợt{(factor < 0.999f ? $", thưởng {factor:P0}" : "")})");
            FindFirstObjectByType<SaveSystem>()?.Save();
            StartCoroutine(ThankRoutine(l, q, xp, happy, home));
        }

        bool thanking;

        IEnumerator ThankRoutine(Live l, HelpQuest q, int xp, int happy, BuildingLayer.MapBuilding? home)
        {
            thanking = true;
            try { yield return ThankSteps(l, q, xp, happy, home); }
            finally { thanking = false; }
        }

        IEnumerator ThankSteps(Live l, HelpQuest q, int xp, int happy, BuildingLayer.MapBuilding? home)
        {
            var npc = l.npc;
            yield return new WaitForSeconds(0.45f); // để thấy cú nhảy "đúng rồi"

            // 1) ra đứng trước nhà đích
            if (npc != null && home != null)
            {
                bool arrived = false;
                var front = FrontCell(home.Value, npc.Cell);
                if (front != npc.Cell)
                {
                    npc.MoveTo(front, () => arrived = true);
                    StartCoroutine(PanTo(roads.CellCorner(front.x + 0.5f, front.y + 0.5f), 0.5f));
                    float wait = 0f;
                    while (!arrived && wait < 2f) { wait += Time.unscaledDeltaTime; yield return null; }
                }
            }
            if (npc != null) npc.Celebrate(true);
            AudioManager.PlayReward();
            yield return new WaitForSeconds(0.6f);

            // 2) popup cảm ơn → Nhận
            bool claimed = false;
            Vector3 xpFrom = Vector3.zero, hpFrom = Vector3.zero;
            ui.ShowThanks(Portrait(l.data), l.data.animal, Elderly(l.data) ? "Cảm ơn cháu!" : "Cảm ơn bạn!", q.character, Talk(l.data, HelpTexts.Thanks(q.id)), xp, happy,
                          (a, b) => { xpFrom = a; hpFrom = b; claimed = true; });
            while (!claimed) yield return null;

            // 3) bay về HUD; cộng khi tới nơi
            if (xp > 0 && hud.levelButton != null)
                RewardFx.IconFrom(this, Resources.Load<Sprite>("Level/lv_star"), new Vector2(58f, 56f), xpFrom, hud.levelButton.transform,
                                  Mathf.Clamp(3 + xp / 40, 4, 8), "+" + xp, () => ClaimXp(xp));
            else ClaimXp(xp);
            var bar = ui.BarTransform;
            if (bar != null && ui.HappyIcon != null && happy > 0)
                RewardFx.IconFrom(this, ui.HappyIcon, new Vector2(56f, 56f), hpFrom, bar, 4, "+" + happy, () => ClaimHappy(happy));
            else ClaimHappy(happy);
            AudioManager.PlayReward();

            // 4) nhân vật vẫy chào rồi đi; vài giây sau bong bóng tới hạn mới được hiện
            state.refillAtUtc = DateTime.UtcNow.AddSeconds(catalog.refillSeconds).Ticks;
            yield return new WaitForSeconds(1.2f);
            if (npc != null) npc.ThankAndLeave();
            if (ChainOn)
            {
                ChainDone++;
                yield return new WaitForSeconds(0.8f);
                ChainNext();
                yield break;
            }
            if (DoneForLevel && state.doneToastLevel != state.levelKey)
            {
                state.doneToastLevel = state.levelKey;
                ui.Toast("Làng yên ổn rồi, lên cấp mới lại nhờ trưởng làng nhé!", 4.5f);
            }
        }

        void ClaimXp(int xp)
        {
            state.pendingXp = Mathf.Max(0, state.pendingXp - xp);
            if (xp > 0) hud.AddXp(xp);
            FindFirstObjectByType<SaveSystem>()?.Save();
        }

        void ClaimHappy(int pct)
        {
            state.pendingHappy = Mathf.Max(0, state.pendingHappy - pct);
            state.bonus = Mathf.Min(catalog.happinessCap, state.bonus + pct);
            state.levelHappyGot = Mathf.Min(Mathf.Max(state.levelHappyNeed, 0), state.levelHappyGot + pct);
            UpdateHappyBar();
            ApplyHappiness();
            FindFirstObjectByType<SaveSystem>()?.Save();
        }

        /// <summary>Ô trống ngay trước nhà (cạnh dưới-trái hoặc dưới-phải chân móng, gần giữa nhất); không có thì giữ chỗ cũ.</summary>
        Vector2Int FrontCell(BuildingLayer.MapBuilding m, Vector2Int fallback)
        {
            var taken = new HashSet<Vector2Int>();
            foreach (var o in state.bubbles) taken.Add(new Vector2Int(o.ca, o.cb));
            var cands = new List<Vector2Int>();
            for (int ring = 0; ring < 3; ring++)
            {
                for (int i = 0; i < m.size.y; i++) cands.Add(new Vector2Int(m.a + m.size.x + ring, m.b + i));   // mặt dưới-trái
                for (int j = 0; j < m.size.x; j++) cands.Add(new Vector2Int(m.a + j, m.b + m.size.y + ring));   // mặt dưới-phải
                cands.Add(new Vector2Int(m.a + m.size.x + ring, m.b + m.size.y + ring));                         // góc dưới
            }
            var center = new Vector2(m.a + m.size.x * 0.5f, m.b + m.size.y * 0.5f);
            cands.Sort((x, y) =>
            {
                int rx = Mathf.Max(x.x - (m.a + m.size.x), x.y - (m.b + m.size.y)), ry = Mathf.Max(y.x - (m.a + m.size.x), y.y - (m.b + m.size.y));
                if (rx != ry) return rx.CompareTo(ry);
                return Vector2.Distance(x, center).CompareTo(Vector2.Distance(y, center));
            });
            foreach (var c in cands) if (c == fallback || (!taken.Contains(c) && buildings.HelpCellFree(c.x, c.y))) return c;
            return fallback;
        }

        void RemoveLive(Live l, bool thank, bool keepNpc = false, bool done = false)
        {
            if (!done && state.bubbles.Contains(l.data))
            {
                // lời nhờ biến mất mà chưa giúp (công trình đích bị phá, xoá thử...): không tính vào y nữa
                var rq = catalog.Get(l.data.quest);
                if (rq != null) state.levelHappyNeed = Mathf.Max(0, state.levelHappyNeed - rq.happiness);
                UpdateHappyBar();
            }
            state.bubbles.Remove(l.data);
            live.Remove(l);
            HelpUi.Remove(l.view);
            if (l.npc != null && !keepNpc) { if (thank) l.npc.ThankAndLeave(); else Destroy(l.npc.gameObject); }
        }

        void MarkSeen(HelpAction a) { string k = a.ToString(); if (!state.seen.Contains(k)) state.seen.Add(k); }
    }
}
