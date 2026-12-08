using System;
using UnityEngine;

namespace LangCo.Analytics
{
    /// <summary>
    /// Cộng dồn số liệu trong level hiện tại (thời gian chơi, XP theo nguồn, số lời nhờ...).
    /// Gửi đi trong sự kiện level_up rồi đặt lại. Lưu vào PlayerPrefs để không mất khi tắt game.
    /// </summary>
    [Serializable]
    public class TrackingLevelStats
    {
        const string PrefKey = "trk_level_stats";

        public int level;
        public long levelStartUnix;
        public double playSeconds;
        public long xpBuild;
        public long xpCommerce;
        public long xpHelp;
        public long xpOther;
        public long coinFromCollect;
        public int helpWaves;
        public int helpDone;
        public int helpReplaced;
        public int helpSad;

        static TrackingLevelStats current;

        public static TrackingLevelStats Current
        {
            get
            {
                if (current == null) Load();
                return current;
            }
        }

        static void Load()
        {
            string json = PlayerPrefs.GetString(PrefKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { current = JsonUtility.FromJson<TrackingLevelStats>(json); }
                catch (Exception) { current = null; }
            }
            if (current == null)
            {
                int lv = Tracking.PlayerLevelProvider != null ? Tracking.PlayerLevelProvider() : 1;
                current = new TrackingLevelStats { level = lv, levelStartUnix = Tracking.NowUnix() };
            }
        }

        public static void Save()
        {
            if (current == null) return;
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(current));
        }

        public static void StartNewLevel(int newLevel)
        {
            current = new TrackingLevelStats { level = newLevel, levelStartUnix = Tracking.NowUnix() };
            Save();
        }
    }
}
