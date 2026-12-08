using System;
using System.Collections;
using LangCo.Shop;
using LangCo.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Popup "Nhiệm vụ hàng ngày" theo "Popup nhiệm vụ hàng ngày (xem trước)": đồng hồ làm mới, thẻ hoàn thành cả 3
    /// (3 sao + thưởng xu/vàng theo level), 3 thẻ nhiệm vụ (chạm thẻ xong để nhận xẻng), thanh xẻng + ô công trình thưởng.
    /// </summary>
    public class DailyQuestPopup : MonoBehaviour
    {
        [Serializable]
        public class Card
        {
            public Image background, star, icon;
            public Text text, shovelText;
            public ProgressBar bar;
            public Button button;
        }

        public QuestManager quests;
        public BuildingLayer buildings;
        public PopupAnim anim;
        public Button closeButton;
        public Text timerText;
        public Image[] allStars = new Image[3];
        public Text allCoinText, allGoldText;
        public Card[] cards = new Card[3];
        public Sprite cardDoing, cardDone, starOff, starOn;
        public ProgressBar shovelBar;
        public Image rareArt;
        public GameObject rareLock;
        public Button rareButton;
        public Text rareButtonText, footerText;
        public QuestIcons icons = new QuestIcons();

        public bool IsOpen => anim != null && anim.IsOpen;
        float flashUntil;

        void Awake()
        {
            closeButton.onClick.AddListener(Close);
            for (int i = 0; i < cards.Length; i++) { int k = i; cards[i].button.onClick.AddListener(() => OnCard(k)); }
            SetupHeader();
            MigrateRareBox();
            rareButton.onClick.AddListener(OnRare);
            if (quests != null) quests.Changed += () => { if (IsOpen) Refresh(); };
        }

        public void Open() { anim.Show(); Refresh(); }
        public void Close() { if (anim != null && anim.IsOpen) anim.Hide(); }

        void Update()
        {
            if (!IsOpen || quests == null) return;
            var t = quests.TimeToReset;
            if (timerText != null)
            {
                timerText.text = TimerString(t);
                timerText.color = t.TotalHours < 1 ? TimerUrgent : TimerNormal; // dưới 1 giờ: chữ đỏ cho chú ý
            }
            if (flashUntil > 0f && Time.unscaledTime > flashUntil) { flashUntil = 0f; Refresh(); }
        }

        int shovelsFlying; // xẻng đang bay xuống thanh (chưa tính vào thanh cho tới khi chạm)

        void OnCard(int i)
        {
            bool hadAll = quests.state.allRewarded;
            var def = quests.DailyDef(i);
            int got = def != null ? def.shovels : 0;
            // vị trí lấy TRƯỚC khi nhận (sau khi nhận ô này chuyển sang nhiệm vụ khác)
            Transform shovelFrom = cards[i].button.transform;
            var sht = cards[i].shovelText != null ? cards[i].shovelText.transform : null;
            if (sht != null)
            {
                var icon = sht.parent != null && sht.parent.parent != null ? sht.parent.parent.Find("Icon") : null; // Shovel/Icon cạnh số xẻng
                shovelFrom = icon != null ? icon : sht;
            }
            if (!quests.ClaimDaily(i)) return;

            // Xẻng bay xuống thanh xẻng phía dưới; thanh giữ số cũ rồi tăng khi xẻng chạm vào
            var bigShovel = shovelBar != null ? shovelBar.transform.parent.Find("Shovel") : null;
            if (got > 0 && bigShovel != null)
            {
                shovelsFlying += got;
                // chạy trên HUD: đóng popup giữa chừng vẫn bay xong, không kẹt số xẻng
                MonoBehaviour host = quests.hud != null ? (MonoBehaviour)quests.hud : this;
                RewardFx.Icon(host, icons.shovel, new Vector2(46f, 50f), shovelFrom, bigShovel, Mathf.Clamp(got, 3, 8), "+" + got, () =>
                {
                    shovelsFlying = Mathf.Max(0, shovelsFlying - got);
                    if (IsOpen) Refresh();
                });
            }

            if (!hadAll && quests.state.allRewarded && quests.catalog != null) // vừa nhận đủ 3 → thưởng xu + vàng bay vào HUD
            {
                var row = quests.catalog.LevelRow(quests.hud != null ? quests.hud.level : 1);
                var from = allCoinText != null ? allCoinText.transform : transform;
                RewardFx.Play(quests.hud, from, row.coinReward, row.goldReward);
            }
            Refresh();
        }

        // ---------- Ô công trình thưởng (bỏ nút "Xem", chốt 02/12): bấm thẳng vào ô ----------

        RectTransform rareBox;
        Coroutine rareFx;

        /// <summary>Scene dựng trước 02/12 còn nút "Xem" dưới ô: xoá nút, ô thành nút bấm, dời ô xuống ngang thanh xẻng.</summary>
        // ---------- Dải tiêu đề + đồng hồ làm mới (mục 2, 06/12) ----------
        // Cũ: đồng hồ vắt qua mép trên khung, cùng tâm ngang với tiêu đề → đè lên chữ tiêu đề (có từ bản thiết kế).
        // Mới: tiêu đề nằm giữa dải vàng (tự co 60 → 44, chừa chỗ nút X); đồng hồ thành dòng riêng NEO VÀO MÉP DƯỚI dải vàng,
        // ô tự rộng theo chữ (Layout Group). Nội dung bên dưới dời xuống HeaderShift → không bao giờ đè, mọi tỉ lệ màn hình.

        /// <summary>Dải vàng của khung frame_gold cao 106 (234 px ảnh / 2,2).</summary>
        public const float HeaderH = 106f;
        /// <summary>Khoảng nội dung dời xuống để có chỗ cho dòng đồng hồ. Khung cũ cao 905 → mới 981.</summary>
        public const float HeaderShift = 76f, WindowH = 905f + HeaderShift;
        const float TimerH = 56f, TimerGap = 8f;
        static readonly Color TimerNormal = new Color32(0xFF, 0xF3, 0xDC, 0xFF);
        static readonly Color TimerUrgent = new Color32(0xFF, 0x6A, 0x55, 0xFF);

        static string TimerString(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return $"Làm mới sau: {(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
        }

        /// <summary>Đặt bố cục dải tiêu đề + đồng hồ. Gọi lại nhiều lần vẫn ra cùng kết quả; scene dựng từ trước (khung 905) được nới + dời nội dung.</summary>
        void SetupHeader()
        {
            var timer = timerText != null ? timerText.transform.parent as RectTransform : null;
            var window = timer != null ? timer.parent as RectTransform : null;
            if (window == null) return;

            // Scene cũ: nới khung, dời mọi thứ dưới dải tiêu đề xuống
            if (window.sizeDelta.y < WindowH - 0.5f)
            {
                float grow = WindowH - window.sizeDelta.y;
                window.sizeDelta = new Vector2(window.sizeDelta.x, WindowH);
                for (int i = 0; i < window.childCount; i++)
                {
                    var c = window.GetChild(i) as RectTransform;
                    if (c == null || c == timer || c.name == "Frame" || c.name == "Title" || c.name == "Close") continue;
                    c.anchoredPosition += new Vector2(0f, -grow);
                }
            }

            // Tiêu đề: kéo ngang hết dải vàng, chừa 130 mỗi bên cho nút X; giữa dải theo chiều dọc
            var title = window.Find("Title") as RectTransform;
            if (title != null)
            {
                title.anchorMin = new Vector2(0f, 1f); title.anchorMax = new Vector2(1f, 1f); title.pivot = new Vector2(0.5f, 0.5f);
                title.offsetMin = new Vector2(130f, -HeaderH * 0.5f - 49f);
                title.offsetMax = new Vector2(-130f, -HeaderH * 0.5f + 49f);
                var tt = title.GetComponent<Text>();
                if (tt != null) UiFont.Fit(tt, UiFont.Title, 44);
            }
            var close = window.Find("Close") as RectTransform;
            if (close != null) close.anchoredPosition = new Vector2(close.anchoredPosition.x, -HeaderH * 0.5f);

            // Đồng hồ: dòng riêng ngay dưới dải vàng, căn giữa, ô tự rộng theo [đồng hồ cát] + chữ
            timer.anchorMin = timer.anchorMax = new Vector2(0.5f, 1f);
            timer.pivot = new Vector2(0.5f, 1f);
            timer.anchoredPosition = new Vector2(0f, -(HeaderH + TimerGap));
            timer.sizeDelta = new Vector2(timer.sizeDelta.x, TimerH);
            var bg = timer.GetComponent<Image>();
            if (bg != null && bg.sprite != null && bg.type == Image.Type.Sliced) bg.pixelsPerUnitMultiplier = bg.sprite.rect.height / TimerH;

            var h = timer.GetComponent<HorizontalLayoutGroup>() ?? timer.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(26, 30, 0, 4);
            h.spacing = 12f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var fit = timer.GetComponent<ContentSizeFitter>() ?? timer.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            var icon = timer.Find("Icon");
            if (icon != null)
            {
                icon.SetAsFirstSibling();
                var le = icon.GetComponent<LayoutElement>() ?? icon.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 26f; le.preferredHeight = 34f;
            }

            timerText.fontSize = UiFont.Caption;
            timerText.resizeTextForBestFit = false;
            timerText.alignment = TextAnchor.MiddleCenter;
            timerText.horizontalOverflow = HorizontalWrapMode.Overflow;
            timerText.verticalOverflow = VerticalWrapMode.Overflow;
            // Bề rộng chữ cố định theo chuỗi dài nhất → ô không co giãn giật mỗi giây khi số đổi
            var tle = timerText.GetComponent<LayoutElement>() ?? timerText.gameObject.AddComponent<LayoutElement>();
            var gen = new TextGenerator();
            var st = timerText.GetGenerationSettings(Vector2.zero);
            st.scaleFactor = 1f;
            tle.minWidth = Mathf.Ceil(gen.GetPreferredWidth("Làm mới sau: 88:88:88", st)) + 4f;
            tle.preferredHeight = TimerH;
            timerText.text = quests != null ? TimerString(quests.TimeToReset) : TimerString(TimeSpan.Zero);
        }

        void MigrateRareBox()
        {
            rareBox = rareArt != null ? rareArt.rectTransform.parent as RectTransform : null;
            if (rareBox == null) return;
            if (rareButton == null || rareButton.transform != rareBox)
            {
                if (rareButton != null && rareButton.name == "Xem") Destroy(rareButton.gameObject);
                var img = rareBox.GetComponent<Image>();
                if (img != null) img.raycastTarget = true;
                rareButton = rareBox.GetComponent<Button>() ?? rareBox.gameObject.AddComponent<Button>();
                rareButton.transition = Selectable.Transition.None;
                rareButtonText = null;
            }
            // Giữa đường kẻ mờ dưới thẻ nhiệm vụ và cạnh dưới popup (toạ độ từ góc trên-trái khung).
            // Khung 905: (-622 + -905) / 2 = -763.5; khung mới 981 (mục 2): (-698 + -981) / 2 = -839.5
            var window = rareBox.parent as RectTransform;
            var divider = window != null ? window.Find("Divider") as RectTransform : null;
            float y = divider != null && window != null ? (divider.anchoredPosition.y - window.sizeDelta.y) * 0.5f : -763.5f;
            rareBox.anchoredPosition = new Vector2(rareBox.anchoredPosition.x, y);
        }

        /// <summary>Hiệu ứng bấm ô: đủ xẻng = nảy lên rồi nhận; chưa đủ = lắc ngang (báo còn khoá).</summary>
        IEnumerator RareTapFx(bool ready, Action then)
        {
            if (rareBox == null) { then?.Invoke(); yield break; }
            var basePos = rareBox.anchoredPosition;
            float dur = ready ? 0.22f : 0.4f;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                if (ready)
                {
                    float s = 1f + 0.14f * Mathf.Sin(k * Mathf.PI);           // phồng lên rồi về
                    rareBox.localScale = new Vector3(s, s, 1f);
                }
                else
                {
                    float x = Mathf.Sin(k * Mathf.PI * 6f) * 10f * (1f - k);   // lắc 3 lần, tắt dần
                    rareBox.anchoredPosition = basePos + new Vector2(x, 0f);
                    float s = 1f - 0.05f * Mathf.Sin(k * Mathf.PI);
                    rareBox.localScale = new Vector3(s, s, 1f);
                }
                yield return null;
            }
            rareBox.localScale = Vector3.one;
            rareBox.anchoredPosition = basePos;
            rareFx = null;
            then?.Invoke();
        }

        void OnRare()
        {
            if (rareFx != null) return; // đang chạy hiệu ứng
            var next = quests.NextRare();
            if (quests.state.shovels < quests.ShovelsNeeded)
            {
                int need = quests.ShovelsNeeded - quests.state.shovels;
                if (footerText != null) footerText.text = next != null ? $"Cần thêm {need} xẻng để nhận {next.displayName}" : $"Cần thêm {need} xẻng";
                flashUntil = Time.unscaledTime + 2.5f;
                rareFx = StartCoroutine(RareTapFx(false, null));
                return;
            }
            rareFx = StartCoroutine(RareTapFx(true, ClaimRare));
        }

        void ClaimRare()
        {
            var it = quests.ClaimRare();
            if (it == null) return;
            // Công trình bay ra giữa màn hình (nền tối + hào quang vàng); chạm → đặt lên map, miễn phí, không XP
            var canvas = rareArt != null ? rareArt.canvas : GetComponentInParent<Canvas>();
            var font = footerText != null ? footerText.font : null;
            var art = it.icon != null ? it.icon : it.mapSprite;
            // Cất vào Kho ngay (không mất nếu huỷ đặt / tắt game), rồi đặt luôn từ Kho: đặt xong mới trừ khỏi kho
            var storage = StoragePopup.Instance;
            if (storage != null) storage.Add(it);
            RewardReveal.Show(canvas, art, it.displayName, font, rareArt != null ? rareArt.rectTransform : null,
                () =>
                {
                    if (storage != null) storage.Place(it);
                    else if (buildings != null) buildings.BeginFreePlacement(it);
                });
            Close();
        }

        public void Refresh()
        {
            if (quests == null) return;
            var row = quests.catalog != null ? quests.catalog.LevelRow(quests.hud != null ? quests.hud.level : 1) : new DailyLevel();
            int claimed = quests.ClaimedCount();
            for (int i = 0; i < allStars.Length; i++) if (allStars[i] != null) allStars[i].sprite = i < claimed ? starOn : starOff;
            if (allCoinText != null) allCoinText.text = ShopFormat.Number(row.coinReward);
            if (allGoldText != null) allGoldText.text = ShopFormat.Number(row.goldReward);

            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                var q = quests.DailyDef(i);
                c.button.gameObject.SetActive(q != null);
                if (q == null) continue;
                bool done = quests.DailyDone(i), got = quests.state.dailyClaimed[i];
                c.background.sprite = done ? cardDone : cardDoing;
                c.star.sprite = got ? starOn : starOff;
                c.icon.sprite = icons.For(q.action, q.target, quests.shop);
                c.text.text = quests.DailyText(i);
                c.bar.Set(quests.state.progress[i], quests.state.amounts[i]);
                c.shovelText.text = got ? "Đã nhận" : q.shovels.ToString();
                c.button.interactable = done && !got;
            }

            int need = quests.ShovelsNeeded, have = Math.Max(0, quests.state.shovels - shovelsFlying);
            shovelBar.Set(Math.Min(have, need), need, $"{have}/{need}");
            var next = quests.NextRare();
            bool ready = have >= need;
            if (rareArt != null)
            {
                rareArt.sprite = next != null ? next.icon : null;
                rareArt.enabled = next != null;
                rareArt.color = new Color(1f, 1f, 1f, ready ? 1f : 0.55f); // thiết kế: làm mờ 45% khi còn khoá
            }
            if (rareLock != null) rareLock.SetActive(!ready);
            if (rareButtonText != null) rareButtonText.text = ready ? "Nhận" : ""; // (nút cũ đã bỏ; ô tự là nút bấm)
            if (footerText != null && flashUntil <= 0f)
                footerText.text = next != null ? $"Mở khóa {next.displayName} bằng cách\nhoàn thành các Nhiệm vụ hàng ngày" : "Hoàn thành các Nhiệm vụ hàng ngày";
        }
    }
}
