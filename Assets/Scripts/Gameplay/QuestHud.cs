using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Nút HUD cột trái: huy chương (Thành tích, chấm "!" khi có thưởng chờ nhận) + lịch (Nhiệm vụ hàng ngày,
    /// ghi số giờ còn lại tới lần làm mới). Nút cúp góc phải dưới cũng mở Thành tích.
    /// </summary>
    public class QuestHud : MonoBehaviour
    {
        public QuestManager quests;
        public AchievementPopup achievements;
        public DailyQuestPopup daily;
        public Button medalButton, calendarButton, trophyButton;
        public GameObject medalBadge, calendarBadge;
        public Text calendarText;

        float nextRefresh;

        void Start()
        {
            if (medalButton != null) medalButton.onClick.AddListener(() => achievements.Open());
            if (trophyButton != null) trophyButton.onClick.AddListener(() => achievements.Open());
            if (calendarButton != null)
            {
                calendarButton.onClick.AddListener(() => daily.Open());
                // Nút lịch phải nằm DƯỚI shop (shop mở ra thì che nút lịch)
                var cal = calendarButton.transform;
                var shop = cal.parent != null ? cal.parent.Find("Shop") : null;
                if (shop != null && cal.GetSiblingIndex() > shop.GetSiblingIndex()) cal.SetSiblingIndex(shop.GetSiblingIndex());
            }
            if (quests != null) quests.Changed += Refresh;
            Refresh();
        }

        void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 1f; // tiến độ thành tích tính theo hiện trạng làng -> kiểm tra mỗi giây
            Refresh();
        }

        void Refresh()
        {
            if (quests == null) return;
            if (medalBadge != null) medalBadge.SetActive(quests.AnyAchievementClaimable());
            bool dailyReady = false;
            for (int i = 0; i < 3; i++) if (quests.DailyDone(i) && !quests.state.dailyClaimed[i]) dailyReady = true;
            if (calendarBadge != null) calendarBadge.SetActive(dailyReady);
            if (calendarText != null)
            {
                var t = quests.TimeToReset;
                calendarText.text = t.TotalHours >= 1 ? $"{(int)t.TotalHours} giờ" : $"{t.Minutes} phút";
            }
        }
    }
}
