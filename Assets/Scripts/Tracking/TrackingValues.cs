namespace LangCo.Analytics
{
    /// <summary>
    /// Game implement interface này để Tracking đọc số dư và chỉ số làng.
    /// Gán vào Tracking.State khi dữ liệu người chơi đã tải xong.
    /// </summary>
    public interface ITrackingState
    {
        long Coin { get; }
        long Gold { get; }
        long Shovel { get; }
        long Population { get; }
        long Happiness { get; }
        long Jobs { get; }
        /// <summary>Số đợt lời nhờ Giúp dân làng đang chờ (0 – 2).</summary>
        int PendingHelpWaves { get; }
    }

    /// <summary>Giá trị chuẩn cho tham số virtual_currency_name và currency.</summary>
    public static class TrkCurrency
    {
        public const string Coin = "coin";     // Tiền đồng
        public const string Gold = "gold";     // Nén vàng
        public const string Shovel = "shovel"; // Xẻng
    }

    /// <summary>Nhóm công trình.</summary>
    public static class TrkCategory
    {
        public const string Residential = "residential"; // Dân cư
        public const string Commercial = "commercial";   // Thương mại
        public const string Community = "community";     // Cộng đồng
        public const string Decoration = "decoration";   // Trang trí
    }

    /// <summary>Nguồn của công trình khi đặt xuống làng.</summary>
    public static class TrkSource
    {
        public const string Buy = "buy";                  // Mua trong shop
        public const string Storage = "storage";          // Lấy từ Kho
        public const string ShovelReward = "shovel_reward"; // Thưởng xẻng
        public const string Reward = "reward";            // Thưởng khác
    }

    /// <summary>Lý do tiền vào hoặc ra (tham số reason của earn/spend_virtual_currency).</summary>
    public static class TrkReason
    {
        // Nguồn vào
        public const string Collect = "collect";
        public const string LevelUpReward = "level_up_reward";
        public const string ProgressReward = "progress_reward";
        public const string DailyQuest = "daily_quest";
        public const string DailyAll3 = "daily_all3";
        public const string Achievement = "achievement";
        public const string Iap = "iap";
        public const string Tutorial = "tutorial";
        public const string Exchange = "exchange";       // đổi nén vàng lấy tiền đồng

        // Nguồn ra
        public const string Build = "build";
        public const string BuildGoldBuilding = "build_gold_building";
        public const string HouseAfterQuota = "house_after_quota";
        public const string BuildInstant = "build_instant"; // mua ngay bằng nén vàng
        public const string Upgrade = "upgrade";
        public const string Land = "land";
        public const string Speedup = "speedup";
        public const string ShovelExchange = "shovel_exchange";
    }

    /// <summary>Nguồn XP, dùng cho Tracking.AddXp.</summary>
    public static class TrkXpSource
    {
        public const string Build = "build";       // xây xong công trình
        public const string Commerce = "commerce"; // thu tiền thương mại (Collect tự cộng)
        public const string Help = "help";         // Giúp dân làng (HelpComplete tự cộng)
        public const string Other = "other";
    }

    /// <summary>Kiểu thao tác Giúp dân làng (tab Gameplay giúp dân, cột F). Nhiệm vụ ghép truyền "CN+VD".</summary>
    public static class TrkHelpAction
    {
        public const string DrawPath = "VD";   // Vẽ đường
        public const string TapHouse = "CN";   // Chạm đúng nhà
        public const string PlantTree = "TC";  // Trồng cây
        public const string DigStream = "DS";  // Đào suối
        public const string PaveBrick = "LG";  // Lát gạch
        public const string TapFast = "CH";    // Chạm nhanh
        public const string DragPeople = "KD"; // Kéo dân
        public const string Upgrade = "NC";    // Nâng cấp
        public const string Collect = "TT";    // Thu tiền
        public const string Move = "DC";       // Di chuyển
    }

    /// <summary>Độ khó lời nhờ (cột G).</summary>
    public static class TrkDifficulty
    {
        public const string Easy = "easy";
        public const string Medium = "medium";
        public const string Hard = "hard";
    }

    /// <summary>Loại ô đặt trên bản đồ.</summary>
    public static class TrkTile
    {
        public const string Water = "water";
        public const string Dirt = "dirt";
        public const string Brick = "brick";
    }

    /// <summary>Mức thanh Hạnh phúc.</summary>
    public static class TrkHappinessTier
    {
        public const string Full = "full";     // 100%: thương mại +10%
        public const string Normal = "normal"; // 70–99%
        public const string Low = "low";       // 50–69%: thương mại −10%
    }

    /// <summary>Loại trần làm người chơi không xây tiếp được.</summary>
    public static class TrkCapType
    {
        public const string Population = "population_over_happiness";
        public const string Jobs = "jobs_over_population";
    }
}
