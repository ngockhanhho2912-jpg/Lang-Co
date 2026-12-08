using System.Collections.Generic;
using LangCo.Gameplay;
using LangCo.Help;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Analytics
{
    /// <summary>
    /// Cho Tracking đọc số dư và chỉ số làng (dùng trong daily_snapshot và session_return).
    /// GameHud tự gán khi vào màn chơi: Tracking.State = new GameTrackingState(hud).
    /// Khi rời màn chơi, giá trị cuối cùng vẫn đọc được từ các trường của HUD cũ.
    /// </summary>
    public class GameTrackingState : ITrackingState
    {
        readonly GameHud hud;
        QuestManager quests;

        public GameTrackingState(GameHud hud) { this.hud = hud; }

        public long Coin => hud.coins;
        public long Gold => hud.gold;
        public long Population => hud.population;
        public long Happiness => hud.happiness;
        public long Jobs => hud.jobs;

        public long Shovel
        {
            get
            {
                if (quests == null) quests = Object.FindFirstObjectByType<QuestManager>();
                return quests != null ? quests.state.shovels : 0;
            }
        }

        public int PendingHelpWaves
        {
            get
            {
                var help = HelpManager.Instance;
                if (help == null || !help.state.unlocked) return 0;
                var batches = new HashSet<int>();
                foreach (var b in help.state.bubbles) batches.Add(b.batch);
                return batches.Count;
            }
        }
    }

    /// <summary>Đổi kiểu dữ liệu của game sang giá trị chuẩn của tracking.</summary>
    public static class TrkGame
    {
        public static string Category(ShopCategory c)
        {
            switch (c)
            {
                case ShopCategory.DanCu: return TrkCategory.Residential;
                case ShopCategory.ThuongMai: return TrkCategory.Commercial;
                case ShopCategory.CongDong: return TrkCategory.Community;
                default: return TrkCategory.Decoration;
            }
        }

        public static string Difficulty(HelpDifficulty d)
        {
            switch (d)
            {
                case HelpDifficulty.De: return TrkDifficulty.Easy;
                case HelpDifficulty.Vua: return TrkDifficulty.Medium;
                default: return TrkDifficulty.Hard;
            }
        }

        public static string Actions(List<HelpAction> actions)
        {
            if (actions == null || actions.Count == 0) return "";
            var parts = new string[actions.Count];
            for (int i = 0; i < actions.Count; i++) parts[i] = actions[i].ToString();
            return string.Join("+", parts);
        }
    }
}
