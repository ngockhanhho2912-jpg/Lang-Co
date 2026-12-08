using System;
using System.Collections.Generic;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Danh sách Thành tích + Nhiệm vụ hàng ngày (Assets/Data/QuestCatalog.asset).
    /// Menu dựng màn chơi nạp lại từ "Kinh tế trong Game.xlsx" (tab Thành tích, tab Nhiệm vụ hàng ngày) mỗi lần dựng.
    /// Class này PHẢI nằm trong file trùng tên để Unity lưu được thành asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Làng Cổ/Quest Catalog", fileName = "QuestCatalog")]
    public class QuestCatalog : ScriptableObject
    {
        public List<Achievement> achievements = new List<Achievement>();
        public List<DailyQuest> daily = new List<DailyQuest>();
        [Tooltip("Thưởng theo level (bảng 2 tab Nhiệm vụ hàng ngày): phần tử i = level i+1")]
        public List<DailyLevel> dailyLevels = new List<DailyLevel>();

        public DailyLevel LevelRow(int level)
        {
            if (dailyLevels.Count == 0) return new DailyLevel { shovelsNeeded = 20 };
            return dailyLevels[Mathf.Clamp(level, 1, dailyLevels.Count) - 1];
        }
    }

    [Serializable]
    public class Achievement
    {
        public string id;
        public int level = 1;
        public string group;
        public string text;
        [Tooltip("LOGIN_STREAK, POPULATION, JOBS, BUILD_ON_GRASS, BUILD_TYPE, BUILD_RARE, PLACE_DECO, PLACE_TILE, SPEEDUP, BUY_LAND, UPGRADE_TO_LV")]
        public string action;
        public string target;
        public int count;
        public string condition;
        public long coin;
        public int gold;
    }

    [Serializable]
    public class DailyQuest
    {
        public string id;
        [Tooltip("0 = A Hoạt động, 1 = B Xây dựng, 2 = C Phát triển")]
        public int slot;
        [Tooltip("Có {n} = số lượng")]
        public string text;
        public string action;
        public string target;
        public int levelOpen = 1;
        [Tooltip("Số lượng ở Lv1..Lv10 (0 = chưa xuất hiện ở level đó)")]
        public int[] amounts = new int[10];
        public int shovels;

        public int AmountAt(int level) => amounts == null || amounts.Length == 0 ? 0 : amounts[Mathf.Clamp(level, 1, amounts.Length) - 1];
    }

    [Serializable]
    public class DailyLevel
    {
        public int shovelsNeeded = 20;
        public long coinReward;
        public int goldReward;
    }
}
