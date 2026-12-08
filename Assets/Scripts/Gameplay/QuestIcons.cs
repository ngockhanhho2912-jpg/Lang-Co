using System;
using LangCo.Shop;
using UnityEngine;

namespace LangCo.Gameplay
{
    /// <summary>Icon cho từng loại nhiệm vụ (bộ icon trong "POPUP THÀNH TÍCH UNITY" + icon có sẵn của game).</summary>
    [Serializable]
    public class QuestIcons
    {
        public Sprite login, people, jobs, grass, danCu, thuongMai, congDong, hourglass, land, upgrade, rare;
        public Sprite coin, silver, gold, medal, shovel, tree, water, brick, dirt;

        public Sprite For(string action, string target, ShopCatalog shop)
        {
            switch (action)
            {
                case "LOGIN_STREAK": return login;
                case "POPULATION": case "POPULATION_GAIN": return people;
                case "JOBS": return jobs;
                case "BUILD_ON_GRASS": return grass;
                case "BUILD_TYPE":
                    return target == "Thương mại" ? thuongMai : target == "Cộng đồng" ? congDong : danCu;
                case "BUILD_RARE": return rare;
                case "SPEEDUP": case "PLAY_TIME": return hourglass;
                case "BUY_LAND": return land;
                case "UPGRADE": case "UPGRADE_TO_LV": return upgrade;
                case "COLLECT": case "EARN_COIN": return coin;
                case "QUEST_DONE": return medal;
                case "PLACE_TILE":
                    if (target != null && target.Contains("nước")) return water;
                    if (target != null && target.Contains("gạch") && !target.Contains(",")) return brick;
                    if (target != null && target.Contains("đất") && !target.Contains(",")) return dirt;
                    return water;
                case "PLACE_DECO":
                    // "DECO_05 Cây đa cổ thụ" -> icon cây đó trong shop
                    if (shop != null && target != null)
                        foreach (var it in shop.items)
                            if (it != null && it.category == ShopCategory.TrangTri && target.IndexOf(it.displayName, StringComparison.OrdinalIgnoreCase) >= 0 && it.icon != null)
                                return it.icon;
                    return tree;
            }
            return medal;
        }
    }
}
