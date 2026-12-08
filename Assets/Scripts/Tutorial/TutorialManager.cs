using System;
using System.Collections.Generic;
using LangCo.Analytics;
using LangCo.Gameplay;
using LangCo.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Tutorial
{
    /// <summary>
    /// Hướng dẫn chơi (06/12).
    /// Phần A: các bước TutorialStep chạy liền 1 mạch lần đầu vào game (có khoá thao tác, nút Bỏ qua).
    /// Phần B: các mẹo TutorialTip hiện 1 lần khi người chơi lần đầu gặp tính năng.
    /// Kịch bản: Resources/Tutorial/TutorialSequence.asset (editor LangCoTutorialBuilder tạo bản nháp).
    /// Tiến độ lưu chung file save (SaveSystem). Chỉ đọc trạng thái / nghe event có sẵn, không đổi luật chơi
    /// (trừ 3 ưu đãi trong lúc học: căn nhà + sạp đầu miễn phí, chạm đồng hồ xây xong ngay, sạp có lời ngay).
    /// Chơi lại: Cài đặt → "Xem lại hướng dẫn", hoặc chuột phải component → "Chơi lại hướng dẫn", hoặc menu Làng Cổ khi đang Play.
    /// </summary>
    [DefaultExecutionOrder(300)] // sau SaveSystem (200) đã nạp tiến độ
    public class TutorialManager : MonoBehaviour
    {
        [Serializable]
        public class State
        {
            public bool coreDone;
            public bool skipped;
            public bool rewarded;
            public int step;
            public int checkpoint;
            public List<string> tipsSeen = new List<string>();
        }

        public static TutorialManager Instance { get; private set; }
        public const string SequencePath = "Tutorial/TutorialSequence";

        public TutorialSequence sequence;
        public State state = new State();

        // hệ thống trong màn chơi (tự tìm)
        GameHud hud;
        BuildingLayer buildings;
        ShopPanel shop;
        ShopBuyPopup buy;
        PlaceBar placeBar;
        RoadBar roadBar;
        RoadLayer roads;
        QuestHud questHud;
        DailyQuestPopup daily;
        AchievementPopup achievements;
        UpgradePopup upgrade;
        LandPopup land;
        StoragePopup storage;
        QuestManager quests;
        SettingsPopup settings;
        Canvas rootCanvas;

        TutorialOverlay overlay;
        bool running;            // đang chạy phần A
        int index = -1;
        float enteredAt, needsLostAt = -1f, doneAt = -1f;
        float missingSince = -1f;
        bool tapped, collected, roadConfirmed;
        int roadCells;
        Vector3 camPos; float camSize;
        TutorialTip tipShowing;
        float nextTipTime;
        float nextPopupScan; bool foreignPopup;
        bool upgradeSeen, landSeen;
        bool resuming;           // nạp lại game giữa lúc học: bỏ qua bước đã làm xong (xem lại từ Cài đặt thì KHÔNG bỏ qua)
        int placedBase, builtBase; // số công trình param lúc vào bước (xem lại: làng đã có sẵn nhà cùng loại)
        string baseParam;
        LevelPopups levelPopups;

        // ------------------------------------------------------------------ khởi động

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>SaveSystem gọi khi nạp: bản lưu cũ chưa có hướng dẫn → coi như đã xong phần A (chỉ hiện mẹo).</summary>
        public void LoadState(State saved, bool savedBefore)
        {
            if (saved != null && savedBefore) state = saved;
            else state = new State { coreDone = true };
            if (state.tipsSeen == null) state.tipsSeen = new List<string>();
        }

        void Start()
        {
            if (sequence == null) sequence = Resources.Load<TutorialSequence>(SequencePath);
            if (sequence == null) { Debug.LogWarning("[Hướng dẫn] Chưa có Resources/Tutorial/TutorialSequence — mở Unity để editor tự tạo"); enabled = false; return; }

            hud = GetComponent<GameHud>();
            if (hud == null) hud = FindFirstObjectByType<GameHud>();
            buildings = Find<BuildingLayer>();
            shop = Find<ShopPanel>();
            buy = Find<ShopBuyPopup>();
            placeBar = Find<PlaceBar>();
            roadBar = Find<RoadBar>();
            roads = Find<RoadLayer>();
            questHud = Find<QuestHud>();
            daily = Find<DailyQuestPopup>();
            achievements = Find<AchievementPopup>();
            upgrade = Find<UpgradePopup>();
            land = Find<LandPopup>();
            storage = Find<StoragePopup>();
            quests = Find<QuestManager>();
            settings = Find<SettingsPopup>();
            levelPopups = Find<LevelPopups>();
            if (hud == null) { enabled = false; return; }
            rootCanvas = hud.GetComponentInParent<Canvas>().rootCanvas;

            overlay = gameObject.AddComponent<TutorialOverlay>();
            overlay.Build(rootCanvas, hud.levelText != null ? hud.levelText.font : null, sequence.guideSprite, sequence.guideName, sequence.pointerSprite);
            overlay.Tapped += () => tapped = true;
            overlay.SkipConfirmed += Skip;

            if (buildings != null) buildings.Collected += (item, _) => { if (running && Cur != null && item.id == Cur.param) collected = true; };
            if (roadBar != null) roadBar.Confirmed += _ => roadConfirmed = true;
            if (roads != null) roads.CellChanged += (a, b, old, now) => { if (old == 0 && now != 0) roadCells++; };

            nextTipTime = Time.unscaledTime + 3f;
            // 07/12: KHÔNG bắt đầu ở đây — component này thêm lúc chạy nên Start có thể chạy TRƯỚC SaveSystem nạp bản lưu
            // (log: "Bước 1/30" trước "Đã nạp tiến trình") → mỗi lần Play lại hiện hướng dẫn. Chờ frame Update đầu tiên.
            autoStartPending = true;
        }

        bool autoStartPending;

        /// <summary>Hướng dẫn chính + mẹo chỉ dành cho người mới: Lv 1 (người dùng 07/12). Nút "Xem lại hướng dẫn" vẫn chạy được.</summary>
        bool NewPlayer => hud != null && hud.level <= 1;

        void AutoStart()
        {
            autoStartPending = false;
            if (state.coreDone) return;
            if (!NewPlayer) { state.coreDone = true; Debug.Log("[Hướng dẫn] Đã quá Lv 1 — không tự chạy hướng dẫn"); return; }
            resuming = state.checkpoint > 0;
            Begin(Mathf.Clamp(state.checkpoint, 0, sequence.steps.Count));
        }

        static T Find<T>() where T : UnityEngine.Object => FindFirstObjectByType<T>(FindObjectsInactive.Include);

        // ------------------------------------------------------------------ API

        /// <summary>Chơi lại từ đầu (nút Cài đặt / debug). Quà chỉ nhận 1 lần.</summary>
        [ContextMenu("Chơi lại hướng dẫn")]
        public void Restart()
        {
            state.coreDone = false; state.skipped = false; state.step = 0; state.checkpoint = 0;
            state.tipsSeen.Clear();
            HideTip();
            baseParam = null;
            resuming = false;
            Begin(0);
            Debug.Log("[Hướng dẫn] Chơi lại từ đầu");
        }

        [ContextMenu("Đánh dấu đã xong hướng dẫn")]
        public void MarkDone() { Finish(false); }

        public bool Running => running;

        // ------------------------------------------------------------------ phần A

        TutorialStep Cur => running && index >= 0 && index < sequence.steps.Count ? sequence.steps[index] : null;

        void Begin(int from)
        {
            if (sequence.steps.Count == 0) { Finish(false); return; }
            running = true;
            Enter(from);
        }

        void Enter(int i)
        {
            if (i >= sequence.steps.Count) { Finish(true); return; }
            index = i;
            state.step = i;
            var s = sequence.steps[i];
            if (s == null) { Enter(i + 1); return; }
            if (s.checkpoint) state.checkpoint = i;
            if (resuming && Skippable(s)) { Enter(i + 1); return; }
            resuming = false;
            // mốc đếm: lấy lúc bước đầu tiên nhắc tới công trình này (chọn thẻ), giữ nguyên qua các bước đặt / tăng tốc sau đó
            if (buildings != null && !string.IsNullOrEmpty(s.param) && s.param != baseParam)
            {
                baseParam = s.param;
                placedBase = buildings.TutorialCount(s.param, false);
                builtBase = buildings.TutorialCount(s.param, true);
            }

            tapped = collected = roadConfirmed = false;
            roadCells = 0;
            enteredAt = Time.unscaledTime;
            needsLostAt = -1f; doneAt = -1f; waitHidden = false;
            missingSince = -1f;
            overlay.ForceOpen = false;
            var cam = Camera.main;
            if (cam != null) { camPos = cam.transform.position; camSize = cam.orthographicSize; }

            switch (s.action)
            {
                case TutorialAction.FreeNextBuilding: if (buildings != null) buildings.tutorialFreeNext = true; break;
                case TutorialAction.ProfitNow: if (buildings != null) buildings.TutorialProfitNow(s.param); break;
            }

            overlay.Show(Text(s.text), s.blockInput, s.done == TutorialDone.Tap, s.dialog == DialogPlace.Top, false, true, s.noDim);
            overlay.SetTarget(null);
            Debug.Log($"[Hướng dẫn] Bước {i + 1}/{sequence.steps.Count}: {s.id}");
        }

        bool Skippable(TutorialStep s)
        {
            if (buildings == null) return false;
            string id = string.IsNullOrEmpty(s.skipId) ? s.param : s.skipId;
            switch (s.skip)
            {
                case TutorialSkip.IfPlaced: return buildings.TutorialHasPlaced(id);
                case TutorialSkip.IfBuilt: return buildings.TutorialHasBuilt(id);
                case TutorialSkip.IfRoadCells: return roads != null && RoadCount() >= Mathf.Max(1, s.amount);
            }
            return false;
        }

        int RoadCount()
        {
            int n = 0;
            foreach (int c in roads.SaveCells()) if (c != 0) n++;
            return n;
        }

        void Finish(bool completed)
        {
            bool wasRunning = running;
            running = false;
            index = -1;
            state.coreDone = true;
            state.skipped = !completed;
            if (buildings != null) { buildings.tutorialInstantSpeedup = false; buildings.tutorialFreeNext = false; }
            if (overlay != null) overlay.Hide();
            if (completed && !state.rewarded && hud != null)
            {
                state.rewarded = true;
                hud.SetGold(hud.gold + sequence.rewardGold);
                hud.SetCoins(hud.coins + sequence.rewardCoins);
                if (sequence.rewardGold > 0) Tracking.Earn(TrkCurrency.Gold, sequence.rewardGold, TrkReason.Tutorial, "tutorial", hud.gold);
                if (sequence.rewardCoins > 0) Tracking.Earn(TrkCurrency.Coin, sequence.rewardCoins, TrkReason.Tutorial, "tutorial", hud.coins);
                RewardFx.Play(hud, hud.buildButton != null ? hud.buildButton.transform : null, sequence.rewardCoins, sequence.rewardGold);
                Debug.Log($"[Hướng dẫn] Xong! Quà {sequence.rewardCoins} xu + {sequence.rewardGold} nén vàng");
            }
            else if (wasRunning) Debug.Log(completed ? "[Hướng dẫn] Xong" : "[Hướng dẫn] Đã bỏ qua");
            nextTipTime = Time.unscaledTime + sequence.tipGapSeconds;
            FindFirstObjectByType<SaveSystem>()?.Save();
        }

        void Skip() => Finish(false);

        void Update()
        {
            if (autoStartPending) AutoStart(); // mọi Start (kể cả SaveSystem nạp bản lưu) đã chạy xong
            // có popup khác (lên cấp, cài đặt, cửa hàng nén vàng...) đang mở trên cùng: tạm ẩn, chờ đóng
            if (Time.unscaledTime >= nextPopupScan) { nextPopupScan = Time.unscaledTime + 0.15f; foreignPopup = ForeignPopupOpen(); }
            if (overlay.Visible) overlay.SetSuspended(foreignPopup || (running && waitHidden));
            overlay.PopupMode = WindowPopupOpen();
            if (foreignPopup) return;

            if (running) UpdateStep();
            else UpdateTips();
        }

        void UpdateStep()
        {
            var s = Cur;
            if (s == null) return;
            var rt = Resolve(s.target, s.param, s.amount);
            overlay.SetTarget(rt);
            FocusCamera(s);
            // chỗ cần bấm chưa hiện (hoặc ngoài màn hình) quá 3 giây: mở khoá màn hình, tránh kẹt
            bool missing = s.target != TutorialTarget.None && (rt == null || !overlay.TargetOnScreen);
            if (!missing) missingSince = -1f; else if (missingSince < 0f) missingSince = Time.unscaledTime;
            overlay.ForceOpen = missing && Time.unscaledTime - missingSince > 3f;

            if (doneAt >= 0f)
            {
                // chờ 1 chút để cú chạm vừa rồi không "lọt" sang bước sau.
                // 07/12: bước vừa mở popup (cửa hàng, mua, làm đường...) thì ẩn hướng dẫn và chờ lâu hơn
                // cho popup mở xong (PopupAnim 0.25s) + người chơi kịp nhìn, rồi mới chỉ tiếp (vd. tab Dân cư).
                bool opened = OpensPopup(s.done);
                waitHidden = opened;
                if (Time.unscaledTime - doneAt > (opened ? AfterPopupDelay : 0.15f)) { waitHidden = false; Enter(index + 1); }
                return;
            }
            if (Time.unscaledTime - enteredAt < 0.25f) { tapped = false; return; }

            if (Done(s)) { doneAt = Time.unscaledTime; return; } // không phát click: nút vừa bấm đã tự kêu (06/12: kêu 2 lần)
            // công trình cần chỉ (đồng hồ / túi xu) không còn trên map (bị cất kho, phá...): bỏ qua bước, khỏi kẹt
            if ((s.target == TutorialTarget.BuildTimer || s.target == TutorialTarget.Harvest) && buildings != null
                && buildings.TutorialWorldPos(s.param) == null && Time.unscaledTime - enteredAt > 1f) { doneAt = Time.unscaledTime; return; }

            if (!Has(s.needs))
            {
                if (needsLostAt < 0f) needsLostAt = Time.unscaledTime;
                else if (Time.unscaledTime - needsLostAt > 0.4f) Rewind(s);
            }
            else needsLostAt = -1f;
        }

        /// <summary>
        /// Popup dạng cửa sổ giữa màn hình đang mở → hộp thoại hướng dẫn xuống đáy (07/12).
        /// Không tính thanh làm đường / thanh đặt nhà (chúng nằm ở đáy).
        /// </summary>
        bool WindowPopupOpen() =>
            (shop != null && shop.IsOpen) || (buy != null && buy.IsOpen) ||
            (daily != null && daily.IsOpen) || (achievements != null && achievements.IsOpen) ||
            (levelPopups != null && levelPopups.ProgressOpen) ||
            (IapShop.Instance != null && IapShop.Instance.SpeedPopupOpen) ||
            (upgrade != null && upgrade.IsOpen) || (land != null && land.IsOpen);

        const float AfterPopupDelay = 1.0f;
        bool waitHidden;

        static bool OpensPopup(TutorialDone d) =>
            d == TutorialDone.ShopOpened || d == TutorialDone.BuyPopupOpened || d == TutorialDone.RoadBarOpened
            || d == TutorialDone.DailyOpened || d == TutorialDone.AchievementOpened;

        void Rewind(TutorialStep s)
        {
            int to = sequence.steps.FindIndex(x => x != null && x.id == s.rewindTo);
            if (to < 0 || to == index) { needsLostAt = -1f; return; }
            Debug.Log($"[Hướng dẫn] Người chơi rời bước {s.id} → quay lại {s.rewindTo}");
            Enter(to);
        }

        bool Done(TutorialStep s)
        {
            switch (s.done)
            {
                case TutorialDone.Tap: return tapped;
                case TutorialDone.CameraMoved:
                {
                    var cam = Camera.main;
                    if (cam == null) return true;
                    return (cam.transform.position - camPos).sqrMagnitude > 0.6f * 0.6f
                           || Mathf.Abs(cam.orthographicSize - camSize) > camSize * 0.08f;
                }
                case TutorialDone.ShopOpened: return shop != null && shop.IsOpen;
                case TutorialDone.ShopCategory: return shop != null && shop.IsOpen && shop.Current.ToString() == s.param;
                case TutorialDone.BuyPopupOpened: return buy != null && buy.IsOpen && buy.Current != null && buy.Current.id == s.param;
                case TutorialDone.PlacementStarted: return buildings != null && buildings.TutorialPlacing(s.param);
                case TutorialDone.Placed: return buildings != null && !buildings.TutorialPlacing(s.param) && buildings.TutorialCount(s.param, false) > placedBase;
                case TutorialDone.Built: return buildings != null && buildings.TutorialCount(s.param, true) > builtBase;
                case TutorialDone.RoadBarOpened: return roadBar != null && roadBar.IsOpen;
                case TutorialDone.RoadSelected: return roadBar != null && roadBar.IsOpen && !roadBar.Erasing && roadBar.Selected == s.amount;
                case TutorialDone.RoadCells: return roadCells >= Mathf.Max(1, s.amount);
                case TutorialDone.RoadConfirmed: return roadConfirmed;
                case TutorialDone.Collected: return collected;
                case TutorialDone.DailyOpened: return daily != null && daily.IsOpen;
                case TutorialDone.DailyClosed: return daily == null || !daily.IsOpen;
                case TutorialDone.AchievementOpened: return achievements != null && achievements.IsOpen;
                case TutorialDone.AchievementClosed: return achievements == null || !achievements.IsOpen;
                case TutorialDone.LevelProgressOpened: return levelPopups == null || levelPopups.ProgressOpen;
                case TutorialDone.LevelProgressClosed: return levelPopups == null || !levelPopups.ProgressOpen;
                case TutorialDone.SpeedUpOpened:
                    return (IapShop.Instance != null && IapShop.Instance.SpeedPopupOpen)
                           || (buildings != null && buildings.TutorialCount(s.param, true) > builtBase);
            }
            return false;
        }

        bool Has(TutorialNeeds n)
        {
            switch (n)
            {
                case TutorialNeeds.Shop: return shop == null || shop.IsOpen;
                case TutorialNeeds.BuyPopup: return buy == null || buy.IsOpen;
                case TutorialNeeds.Placing: return buildings == null || buildings.IsPlacing;
                case TutorialNeeds.RoadBar: return roadBar == null || roadBar.IsOpen;
                case TutorialNeeds.Daily: return daily == null || daily.IsOpen;
                case TutorialNeeds.Achievement: return achievements == null || achievements.IsOpen;
                case TutorialNeeds.LevelProgress: return levelPopups == null || levelPopups.ProgressOpen;
                case TutorialNeeds.SpeedPopup: return IapShop.Instance == null || IapShop.Instance.SpeedPopupOpen;
            }
            return true;
        }

        /// <summary>
        /// Bước chỉ vào công trình trên map (đồng hồ / túi xu): KHOÁ camera vào công trình suốt bước (người dùng 08/12 —
        /// trước chỉ kéo khi ngoài màn hình, công trình nằm dưới hộp thoại / nhân vật / nút Bỏ qua → chồng UI).
        /// Công trình được giữ ở vùng trống dưới-phải màn hình (hộp thoại ở trên, trưởng thôn bên trái).
        /// </summary>
        static readonly Vector2 FocusViewport = new Vector2(0.62f, 0.34f);

        void FocusCamera(TutorialStep s)
        {
            if (s.target != TutorialTarget.BuildTimer && s.target != TutorialTarget.Harvest) return;
            if (buildings == null || doneAt >= 0f) return;
            var cam = Camera.main;
            var w = buildings.TutorialWorldPos(s.param);
            if (cam == null || w == null) return;
            var p = cam.transform.position;
            var at = cam.ViewportToWorldPoint(new Vector3(FocusViewport.x, FocusViewport.y, 0f));
            var goal = new Vector3(p.x + w.Value.x - at.x, p.y + w.Value.y - at.y, p.z);
            cam.transform.position = Vector3.Lerp(p, goal, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
        }

        // ------------------------------------------------------------------ chỉ vào đâu

        RectTransform Resolve(TutorialTarget t, string param, int amount)
        {
            switch (t)
            {
                case TutorialTarget.HudBuild: return R(hud.buildButton);
                case TutorialTarget.HudLand: return R(hud.landButton);
                case TutorialTarget.HudLevel: return R(hud.levelButton);
                case TutorialTarget.HudCollection: return R(hud.collectionButton);
                case TutorialTarget.HudStorage: return R(hud.storageButton);
                case TutorialTarget.HudShop: return R(hud.shopButton);
                case TutorialTarget.HudBuilders: return hud.builderText != null ? (RectTransform)hud.builderText.transform.parent : null;
                case TutorialTarget.HudCalendar: return questHud != null ? R(questHud.calendarButton) : null;
                case TutorialTarget.HudMedal: // HUD hiện chỉ có nút cúp (góc dưới phải); nút huy chương cột trái chưa gắn
                    if (questHud == null) return null;
                    if (questHud.medalButton != null && questHud.medalButton.gameObject.activeInHierarchy) return R(questHud.medalButton);
                    return R(questHud.trophyButton);
                case TutorialTarget.ShopTab:
                    return shop != null && shop.IsOpen && Enum.TryParse<ShopCategory>(param, out var cat) ? shop.TabRect(cat) : null;
                case TutorialTarget.ShopCard: return shop != null && shop.IsOpen ? shop.CardRect(param) : null;
                case TutorialTarget.BuyButton: return buy != null && buy.IsOpen ? R(buy.buyButton) : null;
                case TutorialTarget.PlaceConfirm: return placeBar != null && placeBar.IsOpen ? R(placeBar.confirmButton) : null;
                case TutorialTarget.PlaceRotate: return placeBar != null && placeBar.IsOpen ? R(placeBar.rotateButton) : null;
                case TutorialTarget.BuildTimer: return buildings != null ? buildings.TutorialTimer(param) : null;
                case TutorialTarget.Harvest: return buildings != null ? buildings.TutorialHarvest(param) : null;
                case TutorialTarget.RoadOption:
                    return roadBar != null && roadBar.IsOpen && amount >= 0 && amount < roadBar.options.Length ? R(roadBar.options[amount].button) : null;
                case TutorialTarget.RoadConfirm: return roadBar != null && roadBar.IsOpen ? R(roadBar.confirmButton) : null;
                case TutorialTarget.DailyClose: return daily != null && daily.IsOpen ? R(daily.closeButton) : null;
                case TutorialTarget.AchievementClose: return achievements != null && achievements.IsOpen ? R(achievements.closeButton) : null;
                case TutorialTarget.SettingsGear: return settings != null ? R(settings.gearButton) : null;
                case TutorialTarget.LevelProgressClose: return levelPopups != null ? levelPopups.ProgressClose : null;
                case TutorialTarget.SpeedUpButton: return IapShop.Instance != null ? IapShop.Instance.SpeedButton : null;
            }
            return null;
        }

        bool UsesLevelProgress()
        {
            var s = Cur;
            return s != null && (s.needs == TutorialNeeds.LevelProgress || s.done == TutorialDone.LevelProgressOpened
                                  || s.done == TutorialDone.LevelProgressClosed || s.target == TutorialTarget.LevelProgressClose);
        }

        bool UsesSpeedPopup()
        {
            var s = Cur;
            return s != null && (s.needs == TutorialNeeds.SpeedPopup || s.done == TutorialDone.SpeedUpOpened || s.target == TutorialTarget.SpeedUpButton);
        }

        static RectTransform R(Component c) => c != null ? c.transform as RectTransform : null;

        /// <summary>Có popup dựng bằng code (Canvas riêng, sortingOrder ≥ 4000: lên cấp, cài đặt, nén vàng, kho...) đang mở.</summary>
        bool ForeignPopupOpen()
        {
            if (rootCanvas == null) return false;
            foreach (Transform c in rootCanvas.transform)
            {
                if (!c.gameObject.activeInHierarchy || c.name == "TutorialOverlay") continue;
                if (UsesLevelProgress() && levelPopups != null && c.gameObject == levelPopups.ProgressRootObject) continue; // bước này giải thích ngay trên popup tiến trình
                if (UsesSpeedPopup() && IapShop.Instance != null && c.gameObject == IapShop.Instance.SpeedPopupRoot) continue; // chỉ vào nút trong popup Tăng tốc
                var cv = c.GetComponent<Canvas>();
                // chỉ tính popup bấm được (có GraphicRaycaster); toast / hình bay không chặn hướng dẫn
                if (cv != null && cv.overrideSorting && cv.sortingOrder >= 4000 && c.GetComponent<GraphicRaycaster>() != null) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ phần B: mẹo

        void UpdateTips()
        {
            if (upgrade != null && upgrade.IsOpen) upgradeSeen = true;
            if (land != null && land.IsOpen) landSeen = true;

            if (tipShowing != null)
            {
                overlay.SetTarget(Resolve(tipShowing.target, tipShowing.param, tipShowing.amount));
                if (tapped) HideTip();
                return;
            }
            if (Time.unscaledTime < nextTipTime || Busy() || autoStartPending) return;
            if (!NewPlayer) return; // 07/12: mẹo cũng chỉ hiện ở Lv 1
            foreach (var tip in sequence.tips)
            {
                if (tip == null || state.tipsSeen.Contains(tip.id) || !Triggered(tip)) continue;
                ShowTip(tip);
                return;
            }
        }

        /// <summary>Người chơi đang thao tác dở (shop, đặt nhà, làm đường...): chưa chen mẹo vào.</summary>
        bool Busy() =>
            (shop != null && shop.IsOpen) || (buy != null && buy.IsOpen) || (buildings != null && buildings.IsPlacing) ||
            (roadBar != null && roadBar.IsOpen) || (daily != null && daily.IsOpen) || (achievements != null && achievements.IsOpen);

        bool Triggered(TutorialTip t)
        {
            switch (t.trigger)
            {
                case TipTrigger.LevelAtLeast: return hud.level >= t.amount;
                case TipTrigger.UpgradePopupOpened: return upgradeSeen && (upgrade == null || !upgrade.IsOpen);
                case TipTrigger.LandPopupOpened: return landSeen && (land == null || !land.IsOpen);
                case TipTrigger.StorageHasItem: return storage != null && storage.Count > 0;
                case TipTrigger.PlacedIdPrefix: return buildings != null && buildings.TutorialHasPlacedPrefix(t.param);
                case TipTrigger.HouseQuotaEmpty: return hud.HousesLeft <= 0;
                case TipTrigger.HasShovels: return quests != null && quests.state.shovels > 0;
                case TipTrigger.GoldBelow: return hud.gold < t.amount;
            }
            return false;
        }

        void ShowTip(TutorialTip t)
        {
            tipShowing = t;
            tapped = false;
            state.tipsSeen.Add(t.id);
            overlay.Show(Text(t.text), false, true, t.dialog == DialogPlace.Top, true, false, false);
            overlay.SetTarget(Resolve(t.target, t.param, t.amount));
            Debug.Log("[Hướng dẫn] Mẹo: " + t.id);
        }

        void HideTip()
        {
            tipShowing = null;
            tapped = false;
            if (overlay != null) overlay.Hide();
            nextTipTime = Time.unscaledTime + (sequence != null ? sequence.tipGapSeconds : 25f);
        }

        // ------------------------------------------------------------------

        /// <summary>Thay {gold} {coins} trong lời thoại bằng quà thật.</summary>
        string Text(string s) =>
            (s ?? "").Replace("{gold}", ShopFormat.Number(sequence.rewardGold)).Replace("{coins}", ShopFormat.Number(sequence.rewardCoins));
    }
}
