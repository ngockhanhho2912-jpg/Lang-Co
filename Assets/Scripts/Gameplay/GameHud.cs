using System.Globalization;
using LangCo.Analytics;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// HUD màn chơi: hiển thị tài nguyên và chỉ số, nhận sự kiện bấm nút.
    /// Gọi các hàm Set... từ code gameplay để cập nhật số trên màn hình.
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN"); // 417659 -> "417.659"

        [Header("Giá trị ban đầu")]
        [Tooltip("Level người chơi (Shop dùng để khoá/mở công trình)")]
        public int level = 1;
        [Tooltip("Nén vàng lúc vào game")]
        public int gold = 50;
        [Tooltip("Tiền đồng (xu) lúc vào game")]
        public long coins = 500000;
        public int builders = 3;
        public int maxBuilders = 3;
        [Tooltip("Độ hài lòng (thanh mặt cười)")]
        public int happiness = 100;
        [Tooltip("Dân cư: hiện tại / tối đa (thanh người)")]
        public int population = 0, populationMax = 0;
        [Tooltip("Nhân viên thương mại: hiện tại / tối đa (thanh cặp)")]
        public int jobs = 0, jobsMax = 0;

        [Header("Chữ số")]
        public Text goldText;
        public Text coinText;
        public Text builderText;
        public Text happinessText;
        public Text populationText;
        public Text jobsText;

        [Header("Thanh chỉ số (Image dạng Filled)")]
        public Image happinessFill;
        public Image populationFill;
        public Image jobsFill;

        [Header("Nút")]
        public Button levelButton;
        public Button goldPlus, coinPlus, builderPlus;
        public Button buildButton, shopButton, landButton, collectionButton, achievementButton, storageButton;

        void Awake()
        {
            LangCo.Shop.ShopRules.HouseQuotaLeft = () => HousesLeft > 0; // shop dùng để đổi giá nhà thường sang nén vàng khi hết lượt
            Hook(levelButton, "Cấp độ");
            Hook(goldPlus, "Mua vàng");
            Hook(coinPlus, "Mua tiền");
            Hook(builderPlus, "Thêm thợ xây");
            Hook(buildButton, "Xây dựng");
            Hook(shopButton, "Cửa hàng");
            Hook(landButton, "Ô đất");
            Hook(collectionButton, "Bộ sưu tập");
            Hook(achievementButton, "Thành tích");
            Hook(storageButton, "Kho");
            if (GetComponent<IapShop>() == null) gameObject.AddComponent<IapShop>(); // nút giỏ hàng = cửa hàng nén vàng
            if (GetComponent<LevelPopups>() == null) gameObject.AddComponent<LevelPopups>(); // nút sách / ngôi sao = tiến trình level; popup lên cấp
            if (GetComponent<StoragePopup>() == null) gameObject.AddComponent<StoragePopup>(); // nút hộp = Kho lưu trữ (công trình thưởng / gói IAP)
            if (GetComponent<SettingsPopup>() == null) gameObject.AddComponent<SettingsPopup>(); // nút bánh răng góc trên phải = popup Cài đặt
            if (GetComponent<LangCo.Tutorial.TutorialManager>() == null) gameObject.AddComponent<LangCo.Tutorial.TutorialManager>(); // hướng dẫn chơi (06/12)
            if (GetComponent<LangCo.Help.HelpManager>() == null) gameObject.AddComponent<LangCo.Help.HelpManager>(); // Giúp dân làng + thanh Hạnh phúc (07/12)
            if (FindFirstObjectByType<RoadWalkers>() == null) new GameObject("RoadWalkers").AddComponent<RoadWalkers>(); // dân làng đi trên đường rơm / gạch / đất
            if (FindFirstObjectByType<RoadAnimals>() == null) new GameObject("RoadAnimals").AddComponent<RoadAnimals>(); // trâu bò / gà vịt / lợn tụ trên đường
        }

        void Start()
        {
            // Firebase tracking: mọi sự kiện kèm level hiện tại; daily_snapshot đọc số dư từ HUD
            Tracking.PlayerLevelProvider = () => level;
            Tracking.State = new GameTrackingState(this);
            Tracking.SetUserProperty("player_level", level.ToString());
            lastLevel = level;
            RefreshAll();
        }

        static void Hook(Button b, string name)
        {
            // Tạm thời chỉ ghi log; nối chức năng thật vào đây sau
            if (b != null) b.onClick.AddListener(() => Debug.Log($"[HUD] Bấm: {name}"));
        }

        /// <summary>Báo khi level đổi (Shop nghe để mở khoá thẻ).</summary>
        public event System.Action<int> LevelChanged;

        public void SetLevel(int value)
        {
            if (value == level) return;
            level = value;
            housesBought = 0; // lên level mới: lượt mua nhà bằng tiền đồng làm mới, lượt cũ không cộng dồn
            RefreshLevel();
            LevelChanged?.Invoke(level);
        }

        // ---------- Lượt mua nhà dân cư bằng tiền đồng (Excel tab Level XP, cột F) ----------

        [Header("Lượt mua nhà dân cư bằng tiền đồng")]
        [Tooltip("Phần tử i = số nhà dân cư thường mua được bằng tiền đồng ở level i+1 (menu dựng màn chơi nạp từ Excel)")]
        public int[] housesPerLevel = new int[0];
        [Tooltip("Số nhà đã mua bằng tiền đồng trong level hiện tại")]
        public int housesBought;

        public int HouseQuota => housesPerLevel != null && housesPerLevel.Length > 0
            ? housesPerLevel[Mathf.Clamp(level, 1, housesPerLevel.Length) - 1] : 2;
        public int HousesLeft => Mathf.Max(0, HouseQuota - housesBought);

        /// <summary>Đã mua 1 nhà dân cư thường bằng tiền đồng.</summary>
        public void UseHouseQuota()
        {
            housesBought++;
            if (HousesLeft == 0) Debug.Log($"[Dân cư] Hết {HouseQuota} lượt mua nhà bằng tiền đồng ở level {level} — nhà thường chuyển sang giá nén vàng tới khi lên level");
            LevelChanged?.Invoke(level); // shop vẽ lại giá trên thẻ
        }

        // ---------- XP / level (huy hiệu ngôi sao góc trên trái) ----------

        [Header("XP / Level")]
        [Tooltip("Vòng xanh quanh ngôi sao (Image Filled Radial 360): đầy dần theo XP của level hiện tại")]
        public Image levelRing;
        [Tooltip("Số level trên ngôi sao")]
        public Text levelText;
        [Tooltip("XP đã tích luỹ trong level hiện tại")]
        public int xp;
        [Tooltip("Từ \"Kinh tế trong Game.xlsx\" tab Level XP: phần tử i = XP cần để lên level i+1 (i=0 là level 1 = 0)")]
        public int[] xpToReach = new int[0];
        [Tooltip("Thưởng tiền đồng khi lên level i+1")]
        public long[] levelCoinReward = new long[0];
        [Tooltip("Thưởng nén vàng khi lên level i+1")]
        public int[] levelGoldReward = new int[0];

        public int MaxLevel => Mathf.Max(1, xpToReach.Length);

        /// <summary>XP cần để từ level hiện tại lên level kế (0 = đã tối đa).</summary>
        public int XpForNext => level < xpToReach.Length ? xpToReach[level] : 0;

        /// <summary>Cộng XP (xây xong công trình). Đủ XP thì lên level + nhận thưởng xu / nén vàng.</summary>
        /// <summary>Lên cấp nhờ XP trong lúc chơi: (level mới, thưởng tiền đồng, thưởng nén vàng).</summary>
        public event System.Action<int, long, int> LeveledUp;

        public void AddXp(int amount)
        {
            if (amount <= 0) return;
            xp += amount;
            while (XpForNext > 0 && xp >= XpForNext)
            {
                xp -= XpForNext;
                int next = level + 1;
                long coinReward = next - 1 < levelCoinReward.Length ? levelCoinReward[next - 1] : 0;
                int goldReward = next - 1 < levelGoldReward.Length ? levelGoldReward[next - 1] : 0;
                // Firebase: gửi level_up (thời gian ở level cũ, XP theo nguồn, lời nhờ) trước khi đổi level
                Tracking.LevelUp(next, coinReward, goldReward, happyGot, happyNeed);
                coins += coinReward;
                gold += goldReward;
                if (coinReward > 0) Tracking.Earn(TrkCurrency.Coin, coinReward, TrkReason.LevelUpReward, "lv" + next, coins);
                if (goldReward > 0) Tracking.Earn(TrkCurrency.Gold, goldReward, TrkReason.LevelUpReward, "lv" + next, gold);
                Debug.Log($"[Level] Lên level {next}! Thưởng {coinReward.ToString("N0", Vi)} xu, {goldReward} nén vàng");
                SetLevel(next);
                LeveledUp?.Invoke(next, coinReward, goldReward); // popup "Lên cấp" (không bắn khi nạp bản lưu)
            }
            if (XpForNext == 0) xp = 0; // level tối đa
            RefreshAll();
        }

        void RefreshLevel()
        {
            if (levelText != null) levelText.text = level.ToString(Vi);
            if (levelRing != null)
            {
                int need = XpForNext;
                float f = need > 0 ? Mathf.Clamp01((float)xp / need) : 1f;
                levelRing.fillAmount = f;
                levelRing.enabled = f > 0.001f; // vừa vào game (0 XP) chưa có vòng xanh
            }
        }

        public void SetGold(int value) { gold = value; RefreshAll(); }
        public void SetCoins(long value) { coins = value; RefreshAll(); }
        public void SetBuilders(int value, int max) { builders = value; maxBuilders = max; RefreshAll(); }
        public void SetStats(int happy, int people, int peopleMax, int work, int workMax)
        {
            happiness = happy;
            population = people; populationMax = peopleMax;
            jobs = work; jobsMax = workMax;
            RefreshAll();
        }

        int happyGot, happyNeed = -1;

        /// <summary>Thanh Hạnh phúc dạng x/y (HelpManager gọi); need &lt; 0 = trở về 1 số như cũ.</summary>
        public void SetHappinessPair(int got, int need)
        {
            if (got == happyGot && need == happyNeed) return;
            happyGot = got; happyNeed = need;
            RefreshAll();
        }

        public void RefreshAll()
        {
            SetText(goldText, gold.ToString("N0", Vi));
            SetText(coinText, coins.ToString("N0", Vi));
            SetText(builderText, $"{builders}/{maxBuilders}");
            // Hài lòng = Hạnh phúc. Từ Lv 3 (Giúp dân làng mở): "x/y" theo level — x đã tích luỹ, y = tổng Hạnh phúc
            // các lời nhờ đã xuất hiện trong level (người dùng 08/12). Trước đó: 1 số, thanh đầy ở 100.
            // Dân cư / nhân viên: "hiện tại/tối đa", thanh theo tỉ lệ.
            if (happyNeed >= 0)
            {
                SetText(happinessText, $"{happyGot.ToString("N0", Vi)}/{happyNeed.ToString("N0", Vi)}");
                if (happinessFill != null) happinessFill.fillAmount = happyNeed > 0 ? Mathf.Clamp01((float)happyGot / happyNeed) : 1f;
            }
            else
            {
                SetText(happinessText, happiness.ToString("N0", Vi));
                if (happinessFill != null) happinessFill.fillAmount = Mathf.Clamp01(happiness / 100f);
            }
            SetPair(populationText, populationFill, population, populationMax);
            SetPair(jobsText, jobsFill, jobs, jobsMax);
            RefreshLevel();
        }

        static void SetText(Text t, string s) { if (t != null) t.text = s; }

        static void SetPair(Text t, Image fill, int value, int max)
        {
            SetText(t, $"{value.ToString("N0", Vi)}/{max.ToString("N0", Vi)}");
            if (fill != null) fill.fillAmount = max > 0 ? Mathf.Clamp01((float)value / max) : 0f;
        }

        int lastLevel = -1;

        void OnValidate()
        {
            if (!Application.isPlaying) return;
            RefreshAll();
            // Sửa level trong Inspector lúc đang Play cũng mở khoá thẻ ngay
            if (lastLevel >= 0 && lastLevel != level) LevelChanged?.Invoke(level);
            lastLevel = level;
        }
    }
}
