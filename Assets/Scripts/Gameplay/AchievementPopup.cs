using System;
using System.Collections.Generic;
using LangCo.Shop;
using LangCo.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Popup "Thành tích": danh sách cuộn dọc TOÀN BỘ thử thách trong tab Thành tích của Excel.
    /// Dòng xong chuyển xanh "Lấy phần thưởng!", chạm để nhận xu / nén vàng. Đã nhận thì mờ đi, xuống cuối danh sách.
    /// </summary>
    public class AchievementPopup : MonoBehaviour
    {
        public QuestManager quests;
        public PopupAnim anim;
        public Button closeButton;
        public ScrollRect scroll;
        public RectTransform content;
        public AchievementRow rowTemplate;
        public Text emptyText;
        public QuestIcons icons = new QuestIcons();
        public Sprite rowDoing, rowDone, iconBoxDoing, iconBoxDone, rewardDoing, rewardDone;

        readonly List<AchievementRow> rows = new List<AchievementRow>();
        public bool IsOpen => anim != null && anim.IsOpen;

        void Awake()
        {
            closeButton.onClick.AddListener(Close);
            rowTemplate.gameObject.SetActive(false);
            if (quests != null) quests.Changed += () => { if (IsOpen) Refresh(); };
        }

        public void Open()
        {
            anim.Show();
            Refresh();
            scroll.verticalNormalizedPosition = 1f;
        }

        public void Close() { if (anim != null && anim.IsOpen) anim.Hide(); }

        public void Refresh()
        {
            if (quests == null) return;
            var list = quests.VisibleAchievements();
            while (rows.Count < list.Count)
            {
                var r = Instantiate(rowTemplate, content);
                r.name = "Row";
                rows.Add(r);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                bool on = i < list.Count;
                rows[i].gameObject.SetActive(on);
                if (!on) continue;
                var a = list[i];
                int p = quests.AchievementProgress(a);
                bool done = p >= a.count;
                var r = rows[i];
                r.background.sprite = done ? rowDone : rowDoing;
                r.iconBox.sprite = done ? iconBoxDone : iconBoxDoing;
                r.rewardBox.sprite = done ? rewardDone : rewardDoing;
                r.icon.sprite = icons.For(a.action, a.target, quests.shop);
                r.title.text = a.text;
                r.title.color = done ? new Color32(0x2B, 0x5A, 0x14, 0xFF) : new Color32(0x2D, 0x5B, 0xB5, 0xFF);
                r.bar.gameObject.SetActive(!done);
                r.bar.Set(p, a.count);
                // đã nhận: vẫn hiện (cuối danh sách) nhưng mờ đi, chữ "Đã nhận", không bấm được
                bool got = quests.IsClaimed(a);
                r.claimText.gameObject.SetActive(done);
                r.claimText.text = got ? "Đã nhận" : "Lấy phần thưởng!";
                var tint = got ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
                r.background.color = r.iconBox.color = r.rewardBox.color = r.icon.color = r.rewardIcon.color = tint;
                bool gold = a.gold > 0 && a.coin <= 0;
                r.rewardIcon.sprite = gold ? icons.gold : icons.coin;
                r.rewardText.text = gold ? ShopFormat.Number(a.gold) : ShopFormat.Number(a.coin) + (a.gold > 0 ? $" +{a.gold}" : "");
                r.rewardText.color = done ? Color.white : new Color32(0x3E, 0x1E, 0x0E, 0xFF);
                r.button.onClick.RemoveAllListeners();
                var ach = a;
                r.button.interactable = done && !got;
                var from = r.rewardIcon != null ? r.rewardIcon.transform : r.button.transform;
                r.button.onClick.AddListener(() =>
                {
                    if (!quests.ClaimAchievement(ach)) return;
                    RewardFx.Play(quests.hud, from, ach.coin, ach.gold); // xu bay vào ô tiền trên HUD
                    Refresh();
                });
            }
            if (emptyText != null) emptyText.gameObject.SetActive(list.Count == 0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }
    }
}
