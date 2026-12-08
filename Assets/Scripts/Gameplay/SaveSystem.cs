using System;
using System.Collections.Generic;
using System.IO;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Giữ tiến trình chơi: tiền, vàng, level, XP, thợ xây, đường, khu đất đã mở, công trình, nhiệm vụ.
    /// Lưu vào file (Application.persistentDataPath/langco_save.json) khi tạm dừng / thoát / mỗi vài giây;
    /// vào game thì nạp lại. Thời gian xây / lợi nhuận / ruộng tính theo giờ thật nên vẫn chạy khi tắt game.
    /// Xoá dữ liệu: menu "Làng Cổ/Xoá dữ liệu lưu (chơi lại từ đầu)".
    /// </summary>
    [DefaultExecutionOrder(200)] // Start chạy sau mọi hệ thống khác (đã dựng xong lưới, khu, cột mua đất...)
    public class SaveSystem : MonoBehaviour
    {
        public const string FileName = "langco_save.json";
        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        public GameHud hud;
        public RoadLayer roads;
        public ZoneMap zones;
        public BuildingLayer buildings;
        public QuestManager quests;
        public ShopCatalog catalog;
        [Tooltip("Tự lưu mỗi bao nhiêu giây")]
        public float autoSaveSeconds = 15f;

        [Serializable]
        class SaveData
        {
            public int version = 1;
            public long savedAt;
            public long coins; public int gold, level, xp, builders, maxBuilders, housesBought;
            public List<int> roads = new List<int>();
            public List<int> ownedZones = new List<int>();
            public List<int> revealedZones = new List<int>();
            public List<BuildingSave> buildings = new List<BuildingSave>();
            public QuestManager.State quests;
            public IapShop.State iap;
            public LevelPopups.State levelProgress;
            public StoragePopup.State storage;
            public int tutorialVersion;                 // 0 = bản lưu trước khi có hướng dẫn (06/12)
            public LangCo.Tutorial.TutorialManager.State tutorial;
            public LangCo.Help.HelpManager.State help;   // Giúp dân làng + Hạnh phúc (07/12)
        }

        // NonSerialized: nếu Unity biên dịch lại code GIỮA LÚC đang Play, trạng thái game trong bộ nhớ bị hỏng
        // (mất công trình...). Cờ này tự về false sau lần nạp lại đó → ngừng tự lưu, không ghi đè bản lưu tốt.
        [NonSerialized] bool loaded;
        float nextSave;
        public const string BackupFileName = "langco_save.bak.json";

        void Start()
        {
            Load();
            loaded = true;
            nextSave = Time.unscaledTime + autoSaveSeconds;
        }

        void Update()
        {
            if (loaded && Time.unscaledTime >= nextSave) { nextSave = Time.unscaledTime + autoSaveSeconds; Save(); }
        }

        void OnApplicationPause(bool paused) { if (paused && loaded) Save(); }
        void OnApplicationFocus(bool focus) { if (!focus && loaded) Save(); }
        void OnApplicationQuit() { if (loaded) Save(); }

        public void Save()
        {
            try
            {
                var d = new SaveData { savedAt = DateTime.UtcNow.Ticks };
                if (hud != null) { d.coins = hud.coins; d.gold = hud.gold; d.level = hud.level; d.xp = hud.xp; d.builders = hud.builders; d.maxBuilders = hud.maxBuilders; d.housesBought = hud.housesBought; }
                if (roads != null) d.roads = roads.SaveCells();
                if (zones != null) { d.ownedZones = zones.OwnedZones(); d.revealedZones = zones.RevealedZones(); }
                if (buildings != null) d.buildings = buildings.SaveBuildings();
                if (quests != null) d.quests = quests.state;
                var iap = FindFirstObjectByType<IapShop>();
                if (iap != null) d.iap = iap.state;
                var lp = FindFirstObjectByType<LevelPopups>();
                if (lp != null) d.levelProgress = lp.state;
                var st = FindFirstObjectByType<StoragePopup>();
                if (st != null) d.storage = st.state;
                var tm = LangCo.Tutorial.TutorialManager.Instance;
                if (tm != null) { d.tutorial = tm.state; d.tutorialVersion = 1; }
                var help = LangCo.Help.HelpManager.Instance;
                if (help != null) d.help = help.state;
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(d));
                if (File.Exists(SavePath)) File.Copy(SavePath, Path.Combine(Application.persistentDataPath, BackupFileName), true); // giữ 1 bản dự phòng
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(tmp, SavePath); // ghi file tạm rồi đổi tên: tắt ngang giữa chừng không hỏng bản lưu cũ
            }
            catch (Exception e) { Debug.LogError("[Lưu] Không lưu được: " + e.Message); }
        }

        void Load()
        {
            if (!File.Exists(SavePath)) { Debug.Log("[Lưu] Chưa có bản lưu — bắt đầu mới"); return; }
            SaveData d;
            try { d = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)); }
            catch (Exception e) { Debug.LogError("[Lưu] File lưu hỏng, bắt đầu mới: " + e.Message); return; }
            if (d == null) return;

            // 1) HUD (level trước để shop mở khoá đúng; số thợ xây đã trừ phần công trình đang xây)
            if (hud != null)
            {
                hud.coins = d.coins; hud.gold = d.gold;
                hud.maxBuilders = Mathf.Max(1, d.maxBuilders); hud.builders = Mathf.Clamp(d.builders, 0, hud.maxBuilders);
                hud.SetLevel(Mathf.Max(1, d.level));
                hud.xp = d.xp;
                hud.housesBought = d.housesBought; // sau SetLevel (SetLevel làm mới lượt)
                hud.RefreshAll();
            }
            // 2) khu đất (mở lại khu đã mua -> đường / công trình đặt được)
            if (zones != null && d.ownedZones != null && d.ownedZones.Count > 0)
            {
                zones.LoadState(d.ownedZones, d.revealedZones);
                if (roads != null) foreach (int z in d.ownedZones) roads.SetZoneOwned(z, true);
            }
            // 3) đường, 4) công trình
            if (roads != null) roads.LoadCells(d.roads);
            if (buildings != null) buildings.LoadBuildings(d.buildings, catalog);
            // 5) nhiệm vụ
            if (quests != null && d.quests != null) { quests.state = d.quests; quests.AfterLoad(); }
            var iap = FindFirstObjectByType<IapShop>();
            if (iap != null && d.iap != null) iap.state = d.iap;
            var lp = FindFirstObjectByType<LevelPopups>();
            if (lp != null && d.levelProgress != null) lp.state = d.levelProgress;
            var st = FindFirstObjectByType<StoragePopup>();
            if (st != null)
            {
                if (d.storage != null) st.state = d.storage;
                if (iap != null) st.TakePending(iap.state.pendingItems); // bản lưu cũ: công trình IAP chưa đặt → vào kho
                if (buildings != null) buildings.StoreDisplaced(st);     // nhà Dân cư to ra (06/12) không còn chỗ → vào kho
                st.RefreshBadge();
            }
            // hướng dẫn: bản lưu cũ chưa có mục này → coi như đã học xong phần chính, chỉ hiện mẹo
            var tut = LangCo.Tutorial.TutorialManager.Instance;
            if (tut != null) tut.LoadState(d.tutorialVersion > 0 ? d.tutorial : null, d.tutorialVersion > 0);
            // Giúp dân làng: bản lưu cũ chưa có → bắt đầu mới (đủ Lv 3 thì mở khoá ngay, Hạnh phúc 100%)
            LangCo.Help.HelpManager.Instance?.LoadState(d.help);
            Debug.Log($"[Lưu] Đã nạp tiến trình ({new DateTime(d.savedAt, DateTimeKind.Utc).ToLocalTime():dd/MM HH:mm}): " +
                      $"level {d.level}, {d.coins} xu, {d.gold} vàng, {d.buildings?.Count ?? 0} công trình");
        }

        /// <summary>Xoá bản lưu (menu Editor / nút cài đặt sau này).</summary>
        public static void DeleteSave()
        {
            if (File.Exists(SavePath)) File.Delete(SavePath);
            Debug.Log("[Lưu] Đã xoá dữ liệu lưu: " + SavePath);
        }
    }
}
