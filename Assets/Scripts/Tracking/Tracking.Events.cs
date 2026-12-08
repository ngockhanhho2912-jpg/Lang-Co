using System;
using UnityEngine;

namespace LangCo.Analytics
{
    /// <summary>
    /// Kết quả một lần Giúp dân làng, truyền vào Tracking.HelpComplete.
    /// Chỉ điền các trường đúng với kiểu thao tác; trường để -1 sẽ không được gửi.
    /// </summary>
    public class HelpResult
    {
        public string HelpId;          // HELP_01 ... HELP_50
        public string ActionType;      // TrkHelpAction, ghép thì "CN+VD"
        public string Difficulty;      // TrkDifficulty
        public bool IsRepeat;          // Lời nhờ đã làm trong level này
        public float DurationSeconds;  // Từ lúc bấm Giúp tới lúc xong
        public float RewardPercent = 100f; // % thưởng thực nhận (100, 80, hoặc tỷ lệ khi chạm thiếu)
        public bool XpGiven;           // Lượt giúp thứ 1, 4, 8 của level
        public long Xp;
        public float Happiness;        // Điểm Hạnh phúc cộng (0,05 = 5 điểm thì truyền 5)
        public bool IsRare;

        // CH – Chạm nhanh
        public int TapsDone = -1;
        public int TapsRequired = -1;
        // VĐ – Vẽ đường
        public float PathRatio = -1f;  // Độ dài đường vẽ / đường ngắn nhất
        // CN – Chạm đúng nhà
        public int WrongTaps = -1;
        public int HintUsed = -1;      // 1 nếu bác đưa thư phải tự chỉ
        // TT – Thu tiền
        public int CollectedCount = -1;
        public int CollectRequired = -1;
    }

    public static partial class Tracking
    {
        // ==================================================================
        // CHUNG (TRK_01 – TRK_05)
        // TRK_01 DAU, TRK_02 retention: Firebase tự thu (first_open, user_engagement).
        // TRK_03, TRK_04, TRK_05: TrackingSession tự gửi, game không cần gọi.
        // ==================================================================

        internal static void PlaySessionEnd(double sessionSeconds, int sessionsToday, double playSecondsToday)
        {
            Log("play_session_end",
                P("session_sec", (long)sessionSeconds),
                P("sessions_today", sessionsToday),
                P("play_min_today", playSecondsToday / 60.0));
        }

        internal static void LoginStreak(int streakDays)
        {
            Log("login_streak", P("streak_days", streakDays));
        }

        internal static void SessionReturn(double offlineMinutes, int pendingHelpWaves)
        {
            Log("session_return",
                P("offline_min", offlineMinutes),
                P("pending_help_waves", pendingHelpWaves));
        }

        // ==================================================================
        // LEVEL (TRK_06 – TRK_09)
        // ==================================================================

        /// <summary>
        /// TRK_06, TRK_07, TRK_09 (và TRK_23, TRK_35). Gọi ngay khi người chơi lên level, trước popup.
        /// Tự gửi thời gian ở level cũ, XP theo nguồn, số lời nhờ, rồi bắt đầu đếm cho level mới.
        /// </summary>
        /// <param name="happinessX">Hạnh phúc đã nhận trong level cũ (x trên thanh x/y).</param>
        /// <param name="happinessY">Tổng Hạnh phúc của các lời nhờ đã ra trong level cũ (y).</param>
        public static void LevelUp(int newLevel, long rewardCoin, long rewardGold, long happinessX, long happinessY)
        {
            var s = TrackingLevelStats.Current;
            Log("level_up",
                P("level", newLevel),
                P("prev_level_play_min", s.playSeconds / 60.0),
                P("prev_level_real_min", (NowUnix() - s.levelStartUnix) / 60.0),
                P("xp_build", s.xpBuild),
                P("xp_commerce", s.xpCommerce),
                P("xp_help", s.xpHelp),
                P("xp_other", s.xpOther),
                P("coin_from_collect", s.coinFromCollect),
                P("reward_coin", rewardCoin),
                P("reward_gold", rewardGold),
                P("help_waves", s.helpWaves),
                P("help_done", s.helpDone),
                P("help_replaced", s.helpReplaced),
                P("help_sad", s.helpSad),
                P("happiness_x", happinessX),
                P("happiness_y", happinessY),
                P("player_level", newLevel));

            TrackingLevelStats.StartNewLevel(newLevel);
            SetUserProperty("player_level", newLevel.ToString());
        }

        /// <summary>TRK_08. Nhận thưởng khi xây xong mọi công trình trong tiến trình của level.</summary>
        public static void ProgressReward(int level, long coin, long gold)
        {
            var s = TrackingLevelStats.Current;
            Log("progress_reward",
                P("level", level),
                P("coin", coin),
                P("gold", gold),
                P("min_in_level", (NowUnix() - s.levelStartUnix) / 60.0));
        }

        /// <summary>
        /// TRK_09. Cộng XP vào nguồn tương ứng (TrkXpSource) để gửi trong level_up.
        /// Gọi ngay TRƯỚC hud.AddXp, để XP làm lên level được tính cho level cũ.
        /// Collect và HelpComplete đã tự cộng XP thu tiền / giúp dân, không gọi thêm cho hai nguồn đó.
        /// </summary>
        public static void AddXp(string source, long amount)
        {
            if (amount <= 0) return;
            var s = TrackingLevelStats.Current;
            switch (source)
            {
                case TrkXpSource.Build: s.xpBuild += amount; break;
                case TrkXpSource.Commerce: s.xpCommerce += amount; break;
                case TrkXpSource.Help: s.xpHelp += amount; break;
                default: s.xpOther += amount; break;
            }
            TrackingLevelStats.Save();
        }

        // ==================================================================
        // TIỀN TỆ (TRK_10 – TRK_13)
        // Nên gọi Earn/Spend ở MỘT chỗ: lớp ví (Wallet) của game, mỗi lần số dư đổi.
        // ==================================================================

        /// <summary>TRK_10. Tiền vào. currency: TrkCurrency, reason: TrkReason.</summary>
        public static void Earn(string currency, long amount, string reason, string itemId, long balanceAfter)
        {
            Log("earn_virtual_currency",
                P("virtual_currency_name", currency),
                P("value", amount),
                P("reason", reason),
                P("item_id", itemId ?? ""),
                P("balance", balanceAfter));
        }

        /// <summary>TRK_10, TRK_12. Tiền ra. reason cho biết nén vàng tiêu vào đâu.</summary>
        public static void Spend(string currency, long amount, string reason, string itemId, long balanceAfter)
        {
            Log("spend_virtual_currency",
                P("virtual_currency_name", currency),
                P("value", amount),
                P("reason", reason),
                P("item_name", itemId ?? ""),
                P("balance", balanceAfter));
        }

        /// <summary>
        /// TRK_13. Mua gói nén vàng bằng tiền thật, gọi sau khi giao dịch thành công.
        /// Doanh thu đã được Firebase tự ghi qua in_app_purchase (Android/iOS), sự kiện này thêm thông tin gói.
        /// </summary>
        public static void IapGoldPack(string packId, double price, string priceCurrency, long goldAmount)
        {
            bool first = PlayerPrefs.GetInt(PrefPaid, 0) == 0;
            Log("iap_gold_pack",
                P("pack_id", packId),
                P("price", price),
                P("price_currency", priceCurrency ?? ""),
                P("gold", goldAmount),
                P("first_purchase", first));
            PlayerPrefs.SetInt(PrefPaid, 1);
            SetUserProperty("is_payer", "1");
        }

        const string PrefPaid = "trk_paid";

        // ==================================================================
        // XÂY DỰNG (TRK_14 – TRK_19)
        // ==================================================================

        /// <summary>
        /// TRK_14. Đặt một công trình xuống làng (lúc xác nhận đặt).
        /// xp: XP công trình sẽ cho khi xây xong (chỉ để ghi lại; XP thật được cộng qua AddXp lúc xây xong).
        /// houseQuotaLeft: số lượt mua nhà bằng tiền đồng còn lại sau lần này (chỉ với nhà dân cư thường, khác thì -1).
        /// </summary>
        public static void Build(string buildingId, string category, string currency, long price, long xp,
                                 string source, string landId, int houseQuotaLeft = -1)
        {
            var ps = new System.Collections.Generic.List<TParam>
            {
                P("building_id", buildingId),
                P("category", category),
                P("currency", currency ?? ""),
                P("price", price),
                P("xp", xp),
                P("source", source),
                P("land_id", landId ?? "")
            };
            if (houseQuotaLeft >= 0) ps.Add(P("house_quota_left", houseQuotaLeft));
            Log("build_object", ps.ToArray());
        }

        /// <summary>
        /// TRK_15. Người chơi đã hết lượt mua nhà bằng tiền đồng và mở thẻ nhà giá nén vàng.
        /// Gọi khi đóng thẻ: bought = true nếu mua, false nếu thoát.
        /// </summary>
        public static void HouseGoldOffer(string buildingId, long goldPrice, bool bought)
        {
            Log("house_gold_offer",
                P("building_id", buildingId),
                P("gold_price", goldPrice),
                P("bought", bought));
        }

        /// <summary>TRK_16. Nâng cấp công trình. helpDiscount = true khi được giảm 20% từ lời nhờ.</summary>
        public static void Upgrade(string buildingId, string category, int fromLevel, int toLevel,
                                   string currency, long price, bool helpDiscount)
        {
            Log("upgrade_object",
                P("building_id", buildingId),
                P("category", category),
                P("from_level", fromLevel),
                P("to_level", toLevel),
                P("currency", currency),
                P("price", price),
                P("help_discount", helpDiscount));
        }

        /// <summary>TRK_17. Dời công trình hoặc cây sang chỗ khác.</summary>
        public static void MoveObject(string objectId)
        {
            Log("move_object", P("object_id", objectId));
        }

        /// <summary>TRK_17. Cất công trình vào Kho.</summary>
        public static void StoreObject(string objectId)
        {
            Log("store_object", P("object_id", objectId));
        }

        /// <summary>TRK_17. Đặt ô nước, đất, gạch. Gọi MỘT lần khi kết thúc một nét vẽ hoặc thoát chế độ đặt ô, không gọi mỗi ô.</summary>
        public static void PlaceTiles(string tileType, int count)
        {
            if (count <= 0) return;
            Log("place_tile", P("tile_type", tileType), P("count", count));
        }

        static readonly System.Collections.Generic.Dictionary<string, int> tileCounts =
            new System.Collections.Generic.Dictionary<string, int>();
        static float lastTileTime;
        const float TileFlushSeconds = 3f;

        /// <summary>
        /// TRK_17. Đếm 1 ô vừa đặt (gọi mỗi ô). Các ô cùng loại đặt liền nhau được gộp thành một sự kiện place_tile,
        /// gửi khi người chơi ngừng đặt 3 giây (TrackingSession gọi TickTiles) hoặc khi game xuống nền.
        /// </summary>
        public static void CountTile(string tileType)
        {
            tileCounts.TryGetValue(tileType, out int n);
            tileCounts[tileType] = n + 1;
            lastTileTime = Time.unscaledTime;
        }

        internal static void TickTiles(bool force)
        {
            if (tileCounts.Count == 0) return;
            if (!force && Time.unscaledTime - lastTileTime < TileFlushSeconds) return;
            foreach (var kv in tileCounts) PlaceTiles(kv.Key, kv.Value);
            tileCounts.Clear();
        }

        /// <summary>TRK_18. Mua khu đất. landId: "00" – "56".</summary>
        public static void BuyLand(string landId, string currency, long price)
        {
            Log("buy_land", P("land_id", landId), P("currency", currency), P("price", price));
        }

        /// <summary>TRK_19. Tăng tốc. goldSpent = 0 khi miễn phí (dưới 5 phút).</summary>
        public static void Speedup(string buildingId, double skipMinutes, long goldSpent)
        {
            Log("speedup",
                P("building_id", buildingId),
                P("skip_min", skipMinutes),
                P("paid", goldSpent > 0),
                P("gold", goldSpent));
        }

        // ==================================================================
        // CÂN BẰNG LÀNG (TRK_20 – TRK_21)
        // TRK_20 nằm trong daily_snapshot, TrackingSession tự gửi.
        // ==================================================================

        internal static void DailySnapshot(int dayKey, long coin, long gold, long shovel, long population, long happiness, long jobs)
        {
            Log("daily_snapshot",
                P("snapshot_date", dayKey.ToString()),
                P("coin", coin),
                P("gold", gold),
                P("shovel", shovel),
                P("population", population),
                P("happiness", happiness),
                P("jobs", jobs));
        }

        /// <summary>TRK_21. Người chơi muốn xây nhưng bị chặn vì chạm trần. capType: TrkCapType.</summary>
        public static void VillageCapBlocked(string capType, string buildingId)
        {
            Log("village_cap_blocked", P("cap_type", capType), P("building_id", buildingId));
        }

        // ==================================================================
        // THƯƠNG MẠI (TRK_22 – TRK_23)
        // TRK_23 tính từ coin_from_collect / prev_level_play_min trong level_up.
        // ==================================================================

        /// <summary>
        /// TRK_22. Thu tiền một công trình thương mại.
        /// waitMinutes: số phút từ lúc đủ chu kỳ tới lúc người chơi thu.
        /// </summary>
        public static void Collect(string buildingId, long coin, long xp, double waitMinutes, bool forHelpQuest)
        {
            Log("collect",
                P("building_id", buildingId),
                P("coin", coin),
                P("xp", xp),
                P("wait_min", waitMinutes),
                P("for_help", forHelpQuest));

            var s = TrackingLevelStats.Current;
            s.coinFromCollect += coin;
            s.xpCommerce += xp;
            TrackingLevelStats.Save();
        }

        // ==================================================================
        // GIÚP DÂN LÀNG (TRK_24 – TRK_35)
        // TRK_35 tính từ help_waves, help_done, help_replaced, help_sad trong level_up.
        // ==================================================================

        /// <summary>TRK_24. LevelUp tự gọi khi lên Lv 3.</summary>
        public static void HelpUnlock()
        {
            Log("help_unlock");
            SetUserProperty("help_unlocked", "1");
        }

        /// <summary>TRK_25. Một đợt lời nhờ xuất hiện. carriedOver = true nếu là đợt của level trước bị đẩy sang.</summary>
        public static void HelpWaveSpawn(int waveIndex, string[] helpIds, bool carriedOver)
        {
            Log("help_wave_spawn",
                P("wave_index", waveIndex),
                P("help_ids", helpIds != null ? string.Join(",", helpIds) : ""),
                P("carried_over", carriedOver));
            TrackingLevelStats.Current.helpWaves++;
            TrackingLevelStats.Save();
        }

        /// <summary>TRK_26. Bong bóng bị thay vì đã đủ 2 đợt chờ.</summary>
        public static void HelpBubbleReplaced(string helpId, float happinessLost)
        {
            Log("help_bubble_replaced", P("help_id", helpId), P("happiness_lost", happinessLost));
            TrackingLevelStats.Current.helpReplaced++;
            TrackingLevelStats.Save();
        }

        /// <summary>TRK_27. Bong bóng chuyển sang mặt buồn (quá 2 giờ chưa giúp).</summary>
        public static void HelpBubbleSad(string helpId)
        {
            Log("help_bubble_sad", P("help_id", helpId));
            TrackingLevelStats.Current.helpSad++;
            TrackingLevelStats.Save();
        }

        /// <summary>TRK_28. Bong bóng bị bỏ, ví dụ công trình đích không còn. reason: "target_removed".</summary>
        public static void HelpBubbleDropped(string helpId, string reason)
        {
            Log("help_bubble_dropped", P("help_id", helpId), P("reason", reason));
        }

        /// <summary>TRK_29. Người chơi bấm Giúp. waitMinutes: từ lúc bong bóng hiện tới lúc bấm.</summary>
        public static void HelpStart(string helpId, string actionType, string difficulty, bool isRepeat, double waitMinutes)
        {
            Log("help_start",
                P("help_id", helpId),
                P("action_type", actionType),
                P("difficulty", difficulty),
                P("is_repeat", isRepeat),
                P("wait_min", waitMinutes));
        }

        /// <summary>TRK_30. Tutorial của một kiểu thao tác kết thúc. skipped = true nếu bấm Bỏ qua.</summary>
        public static void HelpTutorial(string actionType, bool skipped)
        {
            Log("help_tutorial", P("action_type", actionType), P("skipped", skipped));
        }

        /// <summary>TRK_31, TRK_32. Giúp xong một lời nhờ (gọi khi bấm Nhận).</summary>
        public static void HelpComplete(HelpResult r)
        {
            var ps = new System.Collections.Generic.List<TParam>
            {
                P("help_id", r.HelpId),
                P("action_type", r.ActionType),
                P("difficulty", r.Difficulty),
                P("is_repeat", r.IsRepeat),
                P("is_rare", r.IsRare),
                P("duration_sec", r.DurationSeconds),
                P("reward_pct", r.RewardPercent),
                P("xp_given", r.XpGiven),
                P("xp", r.Xp),
                P("happiness", r.Happiness)
            };
            if (r.TapsDone >= 0) ps.Add(P("taps_done", r.TapsDone));
            if (r.TapsRequired >= 0) ps.Add(P("taps_required", r.TapsRequired));
            if (r.PathRatio >= 0) ps.Add(P("path_ratio", r.PathRatio));
            if (r.WrongTaps >= 0) ps.Add(P("wrong_taps", r.WrongTaps));
            if (r.HintUsed >= 0) ps.Add(P("hint_used", r.HintUsed));
            if (r.CollectedCount >= 0) ps.Add(P("collected", r.CollectedCount));
            if (r.CollectRequired >= 0) ps.Add(P("collect_required", r.CollectRequired));
            Log("help_complete", ps.ToArray());

            var s = TrackingLevelStats.Current;
            s.helpDone++;
            if (r.XpGiven) s.xpHelp += r.Xp;
            TrackingLevelStats.Save();
        }

        /// <summary>TRK_33. Lời nhờ Hiếm xuất hiện.</summary>
        public static void HelpRare(string helpId)
        {
            Log("help_rare", P("help_id", helpId));
        }

        const string PrefHappyTier = "trk_happy_tier";
        static string cachedTier;
        const string PrefHappySince = "trk_happy_since";

        /// <summary>TRK_34. Thanh Hạnh phúc đổi mức. tier: TrkHappinessTier.</summary>
        public static void HappinessTierChanged(string newTier, long barX, long barY)
        {
            if (cachedTier == null) cachedTier = PlayerPrefs.GetString(PrefHappyTier, "");
            string prev = cachedTier;
            if (prev == newTier) return;
            cachedTier = newTier;
            long since = long.Parse(PlayerPrefs.GetString(PrefHappySince, NowUnix().ToString()));

            Log("happiness_tier",
                P("tier", newTier),
                P("prev_tier", prev),
                P("min_in_prev", (NowUnix() - since) / 60.0),
                P("bar_x", barX),
                P("bar_y", barY));

            PlayerPrefs.SetString(PrefHappyTier, newTier);
            PlayerPrefs.SetString(PrefHappySince, NowUnix().ToString());
        }

        // ==================================================================
        // NHIỆM VỤ HÀNG NGÀY (TRK_36 – TRK_39)
        // ==================================================================

        /// <summary>TRK_36. Nhiệm vụ của ngày được tạo lúc làm mới. ids và targets theo thứ tự ô A, B, C.</summary>
        public static void DailyQuestAssigned(string[] ids, long[] targets)
        {
            Log("daily_quest_assigned",
                P("quest_a", ids.Length > 0 ? ids[0] : ""),
                P("quest_b", ids.Length > 1 ? ids[1] : ""),
                P("quest_c", ids.Length > 2 ? ids[2] : ""),
                P("target_a", targets.Length > 0 ? targets[0] : 0),
                P("target_b", targets.Length > 1 ? targets[1] : 0),
                P("target_c", targets.Length > 2 ? targets[2] : 0));
        }

        /// <summary>TRK_37. Một nhiệm vụ đạt đủ số lượng. slot: "A", "B" hoặc "C".</summary>
        public static void DailyQuestComplete(string questId, string slot, long target)
        {
            Log("daily_quest_complete", P("quest_id", questId), P("slot", slot), P("target", target));
        }

        /// <summary>TRK_37. Người chơi bấm nhận thưởng nhiệm vụ.</summary>
        public static void DailyQuestClaim(string questId, int shovels, long shovelBalance)
        {
            Log("daily_quest_claim", P("quest_id", questId), P("shovels", shovels), P("shovel_balance", shovelBalance));
        }

        /// <summary>TRK_38. Nhận thưởng Hoàn thành cả 3.</summary>
        public static void DailyQuestAll3(long coin, long gold)
        {
            Log("daily_quest_all3", P("coin", coin), P("gold", gold));
        }

        const string PrefShovelLast = "trk_shovel_last";

        /// <summary>
        /// TRK_39. Đổi xẻng lấy công trình hiếm. orderIndex: số thứ tự ở mục 3 (1 – 14).
        /// Công trình vào Kho trước; người chơi đặt ra làng thì có thêm build_object với source = reward.
        /// </summary>
        public static void ShovelReward(int orderIndex, string buildingId)
        {
            string last = PlayerPrefs.GetString(PrefShovelLast, "");
            double days = -1;
            if (!string.IsNullOrEmpty(last)) days = (NowUnix() - long.Parse(last)) / 86400.0;

            Log("shovel_reward",
                P("order_index", orderIndex),
                P("building_id", buildingId),
                P("days_since_last", days));

            PlayerPrefs.SetString(PrefShovelLast, NowUnix().ToString());
        }

        // ==================================================================
        // THÀNH TÍCH (TRK_40)
        // ==================================================================

        /// <summary>TRK_40. Nhận thưởng thành tích. openLevel: level mở thành tích (tab Thành tích, cột Level mở).</summary>
        public static void AchievementComplete(string achievementId, int openLevel, long coin, long gold)
        {
            Log("unlock_achievement",
                P("achievement_id", achievementId),
                P("open_level", openLevel),
                P("coin", coin),
                P("gold", gold));
        }
    }
}
