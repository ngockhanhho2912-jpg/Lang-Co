using LangCo.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>1 dòng thành tích (Đang làm / Hoàn thành) — xem "117 · Dòng nhiệm vụ".</summary>
    public class AchievementRow : MonoBehaviour
    {
        public Image background, iconBox, icon, rewardBox, rewardIcon;
        public Text title, claimText, rewardText;
        public ProgressBar bar;
        public Button button;
    }
}
