using System;
using System.Collections.Generic;
using UnityEngine;

namespace LangCo.Help
{
    /// <summary>10 kiểu thao tác của lời nhờ (docs "50 nhiệm vụ Giúp dân làng", mục 1).</summary>
    public enum HelpAction
    {
        VD, // Vẽ đường
        CN, // Chạm đúng nhà
        TC, // Trồng cây
        DS, // Đào suối
        LG, // Lát gạch
        CH, // Chạm nhanh
        KD, // Kéo dân
        NC, // Nâng cấp
        TT, // Thu tiền
        DC, // Di chuyển
    }

    public enum HelpDifficulty { De, Vua, Kho }

    /// <summary>1 lời nhờ — 1 dòng trong tab "Gameplay giúp dân" (Kinh tế trong Game.xlsx).</summary>
    [Serializable]
    public class HelpQuest
    {
        public string id;              // HELP_01
        public int level = 3;          // level mở
        public string title;           // "Sạp vắng khách"
        public string character;       // "chị bán rau"
        [TextArea(2, 4)] public string request;   // lời nhờ (chữ trong popup)
        [TextArea(2, 4)] public string guide;     // dòng hướng dẫn thao tác
        public List<HelpAction> actions = new List<HelpAction>();
        public HelpDifficulty difficulty;
        [Tooltip("Hạnh phúc cộng thêm, đơn vị % (5 = +5%)")] public int happiness = 5;
        [Tooltip("XP ở level mở (chỉ để tham khảo, thưởng thật tính theo level hiện tại)")] public int xpAtUnlock;
        public bool rare;              // đám cưới, mừng thọ, quan về làng, mưa giông
    }
}
