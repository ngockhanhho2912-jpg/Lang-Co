using System;
using System.Collections;
using System.Collections.Generic;
using LangCo.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Help
{
    /// <summary>
    /// Giao diện Giúp dân làng, dựng bằng code theo đúng kiểu popup cũ (khung set_frame + tiêu đề kem viền nâu,
    /// nút xanh / xanh dương như Cài đặt, Hướng dẫn):
    /// - Bong bóng "!" trên đầu nhân vật (nền = bong bóng lợi nhuận; Hiếm: vàng; buồn: xám xanh).
    /// - Hạnh phúc = chỉ số mặt cười có sẵn trên HUD (không dựng thanh riêng).
    /// - Popup lời nhờ: chân dung, lời nhờ, cách giúp, phần thưởng, nút Giúp / Để sau.
    /// - Thanh việc đang làm (trên giữa màn hình) + chữ bay "+5% Hạnh phúc".
    /// </summary>
    public class HelpUi : MonoBehaviour
    {
        static readonly Color Brown = Hex("#4A2410"), TitleCream = Hex("#FFF3DE"), TitleOutline = Hex("#3B1D0E"),
                              Hint = Hex("#9A5A35"), GreenOutline = Hex("#2F6B1E"), BlueOutline = Hex("#1F3F6B"),
                              RareTint = Hex("#FFD54A"), SadTint = Hex("#9FB4C8");
        static readonly Vector2 WinSize = new Vector2(1000f, 700f);

        GameHud hud;
        Canvas canvas;
        Font font;
        RectTransform bubbleLayer, bubbleTemplate;
        Sprite bubbleSprite;
        Vector2 bubbleSize = new Vector2(96f, 110f);

        // chỉ số mặt cười trên HUD
        RectTransform happyGroup;
        public Sprite HappyIcon { get; private set; }

        GameObject popup, taskBar;
        Text taskText;
        RectTransform taskPanel;
        Coroutine taskFlash;

        public bool PopupOpen => popup != null;
        public bool TaskBarOpen => taskBar != null;

        public void Init(GameHud h, BuildingLayer buildings)
        {
            hud = h;
            canvas = hud.GetComponentInParent<Canvas>().rootCanvas;
            font = hud.levelText != null ? hud.levelText.font : null;

            // Lớp bong bóng: cùng chỗ với bong bóng xu của công trình (dưới HUD, shop, popup)
            var tpl = buildings != null ? buildings.harvestTemplate : null;
            bubbleTemplate = tpl;
            if (tpl != null)
            {
                bubbleLayer = (RectTransform)tpl.parent;
                var img = tpl.GetComponent<Image>();
                if (img == null) img = tpl.GetComponentInChildren<Image>(true);
                if (img != null && img.sprite != null) bubbleSprite = img.sprite;
                if (tpl.rect.width > 1f) bubbleSize = tpl.rect.size;
            }
            if (bubbleLayer == null) bubbleLayer = (RectTransform)canvas.transform;
            BuildBar();
        }

        // =====================================================================
        // Thanh Hạnh phúc (HUD)
        // =====================================================================

        /// <summary>
        /// Hạnh phúc gộp vào chỉ số mặt cười có sẵn trên HUD (người dùng 07/12, phương án 1a): không dựng thanh riêng.
        /// Chỉ lấy icon mặt cười (popup, hiệu ứng bay) và nhóm "Happiness" làm đích bay.
        /// </summary>
        void BuildBar()
        {
            happyGroup = Group(hud.happinessText, "Happiness");
            if (happyGroup == null) return;
            var icon = happyGroup.Find("Icon");
            if (icon != null && icon.GetComponent<Image>() != null) HappyIcon = icon.GetComponent<Image>().sprite;
            if (HappyIcon == null)
                foreach (var img in happyGroup.GetComponentsInChildren<Image>(true))
                    if (img.sprite != null && img.sprite.name.ToLowerInvariant().Contains("cuoi")) { HappyIcon = img.sprite; break; }
        }

        static RectTransform Group(Text t, string name)
        {
            if (t == null) return null;
            var p = t.transform;
            while (p != null && p.name != name) p = p.parent;
            return p as RectTransform;
        }

        /// <summary>Đích bay của mặt cười khi nhận thưởng = chỉ số mặt cười trên HUD.</summary>
        public Transform BarTransform => happyGroup;

        // =====================================================================
        // Bong bóng "!"
        // =====================================================================

        public class BubbleView
        {
            public RectTransform rt;
            public Image bg;
            public Text mark;
        }

        public BubbleView NewBubble(Action onTap)
        {
            var v = new BubbleView();
            var go = new GameObject("HelpBubble", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UI.ButtonBounce));
            v.rt = (RectTransform)go.transform;
            v.rt.SetParent(bubbleLayer, false);
            // ngay sau mẫu bong bóng xu: dưới HUD / shop / popup như bong bóng xu
            if (bubbleTemplate != null && bubbleTemplate.parent == bubbleLayer) v.rt.SetSiblingIndex(bubbleTemplate.GetSiblingIndex() + 1);
            else v.rt.SetAsLastSibling();
            v.rt.pivot = new Vector2(0.5f, 0f);
            v.rt.anchorMin = v.rt.anchorMax = new Vector2(0.5f, 0.5f);
            v.rt.sizeDelta = bubbleSize;
            v.bg = go.GetComponent<Image>();
            v.bg.sprite = bubbleSprite;
            v.bg.preserveAspect = true;
            if (bubbleSprite == null) { v.bg.sprite = UI.ProceduralSprites.Dot; v.bg.color = TitleCream; }
            var b = go.GetComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => onTap?.Invoke());
            v.mark = Label(v.rt, "!", 64, Hex("#D62F1F"), TextAnchor.MiddleCenter, new Vector2(0f, bubbleSize.y * 0.08f), bubbleSize);
            v.mark.fontStyle = FontStyle.Bold;
            Outline(v.mark, Color.white, 3f);
            return v;
        }

        public void PlaceBubble(BubbleView v, Vector3 world, bool rare, bool sad)
        {
            if (v == null || v.rt == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector2 sp = cam.WorldToScreenPoint(world);
            var parent = (RectTransform)v.rt.parent;
            Camera ccam = canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, sp, ccam, out var lp);
            float bobY = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) * 10f;
            v.rt.anchoredPosition = lp + new Vector2(0f, 6f + bobY);
            v.bg.color = sad ? SadTint : rare ? RareTint : Color.white;
            v.mark.text = sad ? "!" : "!";
            v.mark.color = sad ? Hex("#3E5568") : Hex("#D62F1F");
        }

        public static void Remove(BubbleView v) { if (v != null && v.rt != null) Destroy(v.rt.gameObject); }

        // =====================================================================
        // Popup lời nhờ
        // =====================================================================

        public void ShowPopup(Sprite portrait, bool animal, string title, string character, string request, string guide,
                              int xp, string xpNote, int happiness, Action onHelp, Action onLater)
        {
            if (popup != null) return;
            popup = new GameObject("HelpPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(Canvas), typeof(GraphicRaycaster));
            var rt = (RectTransform)popup.transform;
            rt.SetParent(canvas.transform, false);
            Stretch(rt);
            var cv = popup.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 4100;

            var dim = Img(rt, "Dim", null, Vector2.zero, Vector2.zero);
            Stretch(dim.rectTransform);
            dim.rectTransform.offsetMin = new Vector2(-1000f, -1000f); dim.rectTransform.offsetMax = new Vector2(1000f, 1000f);
            dim.color = new Color(0.13f, 0.12f, 0.12f, 0.62f);
            var db = dim.gameObject.AddComponent<Button>(); db.transition = Selectable.Transition.None;
            db.onClick.AddListener(() => ClosePopup(onLater));

            var win = Img(rt, "Window", Res("Settings/set_frame"), Vector2.zero, WinSize).rectTransform;
            float top = WinSize.y * 0.5f;
            var t = Label(win, title, UI.UiFont.Title, TitleCream, TextAnchor.MiddleCenter, new Vector2(0f, top - 62f), new Vector2(700f, 100f));
            Outline(t, TitleOutline, 4f);
            UI.UiFont.Fit(t, UI.UiFont.Title, 44);
            var close = Img(win, "Close", Res("Level/lv_close"), new Vector2(WinSize.x * 0.5f - 59f, top - 64f), new Vector2(72f, 75f));
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => ClosePopup(onLater));
            close.gameObject.AddComponent<UI.ButtonBounce>();

            // Nhân vật đứng nguyên dáng bên trái, không khung (người dùng 07/12: khung tròn làm vỡ hình) + tên bên dưới
            if (portrait != null)
            {
                var face = Img(win, "Portrait", portrait, Vector2.zero, Vector2.one);
                face.raycastTarget = false;
                face.preserveAspect = true;
                float aspect = portrait.rect.width / Mathf.Max(1f, portrait.rect.height);
                float h = animal ? Mathf.Min(300f, 280f / aspect) : 400f;   // người cao 400; con vật rộng tối đa 280
                var fr = face.rectTransform;
                fr.pivot = new Vector2(0.5f, 0f);
                fr.sizeDelta = new Vector2(h * aspect, h);
                fr.anchoredPosition = new Vector2(-300f, -145f);             // chân chạm ngay trên tên
            }
            var who = Label(win, Cap(character), UI.UiFont.Caption, Hint, TextAnchor.MiddleCenter, new Vector2(-300f, -172f), new Vector2(300f, 50f));
            UI.UiFont.Fit(who, UI.UiFont.Caption);

            // Lời nhờ (cột phải)
            // cột phải: lời nhờ 205→35, cách giúp 15→−185 (trên hàng phần thưởng); chữ dài tự thu nhỏ tới 28
            var req = Label(win, "“" + request + "”", UI.UiFont.Body, Brown, TextAnchor.MiddleLeft, new Vector2(110f, 120f), new Vector2(560f, 170f));
            req.horizontalOverflow = HorizontalWrapMode.Wrap; req.verticalOverflow = VerticalWrapMode.Truncate;
            req.fontStyle = FontStyle.Italic;
            UI.UiFont.Fit(req, UI.UiFont.Body, UI.UiFont.MinReadable);

            // Cách giúp (cột phải, dưới lời nhờ)
            var g = Label(win, "Cách giúp: " + guide, UI.UiFont.Caption, Hint, TextAnchor.UpperLeft, new Vector2(110f, -85f), new Vector2(560f, 200f));
            g.horizontalOverflow = HorizontalWrapMode.Wrap; g.verticalOverflow = VerticalWrapMode.Truncate;
            UI.UiFont.Fit(g, UI.UiFont.Caption, UI.UiFont.MinReadable);

            // Phần thưởng
            float ry = -225f;
            var rl = Label(win, "Phần thưởng:", UI.UiFont.Caption, Brown, TextAnchor.MiddleRight, new Vector2(-210f, ry), new Vector2(300f, 60f));
            UI.UiFont.Fit(rl, UI.UiFont.Caption);
            Img(win, "XpIcon", Res("Level/lv_star"), new Vector2(-20f, ry), new Vector2(58f, 56f)).raycastTarget = false;
            var xt = Label(win, xp > 0 ? "+" + xp : "0", UI.UiFont.Number, Brown, TextAnchor.MiddleLeft, new Vector2(80f, ry), new Vector2(140f, 60f));
            Img(win, "HappyIcon", HappyIcon, new Vector2(190f, ry), new Vector2(58f, 58f)).raycastTarget = false;
            Label(win, "+" + happiness, UI.UiFont.Number, Brown, TextAnchor.MiddleLeft, new Vector2(290f, ry), new Vector2(140f, 60f));
            if (!string.IsNullOrEmpty(xpNote))
            {
                var n = Label(win, xpNote, UI.UiFont.Badge, Hint, TextAnchor.MiddleCenter, new Vector2(0f, ry - 44f), new Vector2(820f, 40f));
                UI.UiFont.Fit(n, UI.UiFont.Badge);
            }
            _ = xt;

            // Nút: Để sau (xanh dương) | Giúp (xanh lá), vắt mép dưới khung
            float by = -WinSize.y * 0.5f - 20f;
            Btn(win, "Để sau", Res("Tutorial/btn_blue"), new Vector2(-200f, by), BlueOutline, () => ClosePopup(onLater));
            Btn(win, "Giúp", Res("Level/up_btn_green"), new Vector2(200f, by), GreenOutline, () => ClosePopup(onHelp));

            StartCoroutine(PopIn(popup, win));
        }

        /// <summary>
        /// Popup cảm ơn khi giúp xong: chân dung, lời cảm ơn, phần thưởng (sao XP, mặt cười %), nút Nhận.
        /// Nhận (hoặc chạm ra ngoài) → onClaim(chỗ icon XP, chỗ icon Hạnh phúc) để cho chúng bay về HUD.
        /// </summary>
        public void ShowThanks(Sprite portrait, bool animal, string title, string character, string text,
                               int xp, int happiness, Action<Vector3, Vector3> onClaim)
        {
            if (popup != null) return;
            popup = new GameObject("HelpThanks", typeof(RectTransform), typeof(CanvasGroup), typeof(Canvas), typeof(GraphicRaycaster));
            var rt = (RectTransform)popup.transform;
            rt.SetParent(canvas.transform, false);
            Stretch(rt);
            var cv = popup.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 4100;

            RectTransform xpIcon = null, happyIcon = null;
            bool claimed = false;
            void Claim()
            {
                if (claimed) return;
                claimed = true;
                Vector3 xpPos = xpIcon != null ? xpIcon.position : rt.position, hpPos = happyIcon != null ? happyIcon.position : rt.position;
                ClosePopup(() => onClaim?.Invoke(xpPos, hpPos));
            }

            var dim = Img(rt, "Dim", null, Vector2.zero, Vector2.zero);
            Stretch(dim.rectTransform);
            dim.rectTransform.offsetMin = new Vector2(-1000f, -1000f); dim.rectTransform.offsetMax = new Vector2(1000f, 1000f);
            dim.color = new Color(0.13f, 0.12f, 0.12f, 0.62f);
            var db = dim.gameObject.AddComponent<Button>(); db.transition = Selectable.Transition.None;
            db.onClick.AddListener(Claim);

            var win = Img(rt, "Window", Res("Settings/set_frame"), Vector2.zero, WinSize).rectTransform;
            float top = WinSize.y * 0.5f;
            var t = Label(win, title, UI.UiFont.Title, TitleCream, TextAnchor.MiddleCenter, new Vector2(0f, top - 62f), new Vector2(700f, 100f));
            Outline(t, TitleOutline, 4f);
            UI.UiFont.Fit(t, UI.UiFont.Title, 44);

            if (portrait != null)
            {
                var face = Img(win, "Portrait", portrait, Vector2.zero, Vector2.one);
                face.raycastTarget = false;
                face.preserveAspect = true;
                float aspect = portrait.rect.width / Mathf.Max(1f, portrait.rect.height);
                float h = animal ? Mathf.Min(300f, 280f / aspect) : 400f;
                var fr = face.rectTransform;
                fr.pivot = new Vector2(0.5f, 0f);
                fr.sizeDelta = new Vector2(h * aspect, h);
                fr.anchoredPosition = new Vector2(-300f, -145f);
                StartCoroutine(Bounce(fr));
            }
            var who = Label(win, Cap(character), UI.UiFont.Caption, Hint, TextAnchor.MiddleCenter, new Vector2(-300f, -172f), new Vector2(300f, 50f));
            UI.UiFont.Fit(who, UI.UiFont.Caption);

            var say = Label(win, "“" + text + "”", UI.UiFont.Body, Brown, TextAnchor.MiddleLeft, new Vector2(110f, 95f), new Vector2(560f, 230f));
            say.horizontalOverflow = HorizontalWrapMode.Wrap; say.verticalOverflow = VerticalWrapMode.Truncate;
            say.fontStyle = FontStyle.Italic;
            UI.UiFont.Fit(say, UI.UiFont.Body);

            // Phần thưởng: 2 ô to ở cột phải
            float ry = -90f;
            var rl = Label(win, "Phần thưởng", UI.UiFont.Caption, Hint, TextAnchor.MiddleCenter, new Vector2(110f, ry + 70f), new Vector2(560f, 50f));
            UI.UiFont.Fit(rl, UI.UiFont.Caption);
            float x0 = xp > 0 ? -20f : 110f;
            if (xp > 0)
            {
                xpIcon = Img(win, "XpIcon", Res("Level/lv_star"), new Vector2(x0, ry), new Vector2(84f, 81f)).rectTransform;
                Label(win, "+" + xp + " XP", UI.UiFont.Number, Brown, TextAnchor.MiddleLeft, new Vector2(x0 + 140f, ry), new Vector2(200f, 60f));
            }
            happyIcon = Img(win, "HappyIcon", HappyIcon, new Vector2(xp > 0 ? 250f : x0 - 60f, ry), new Vector2(80f, 80f)).rectTransform;
            Label(win, "+" + happiness, UI.UiFont.Number, Brown, TextAnchor.MiddleLeft, new Vector2((xp > 0 ? 250f : x0 - 60f) + 120f, ry), new Vector2(160f, 60f));

            float by = -WinSize.y * 0.5f - 20f;
            Btn(win, "Nhận", Res("Level/up_btn_green"), new Vector2(0f, by), GreenOutline, Claim);

            StartCoroutine(PopIn(popup, win));
        }

        static IEnumerator Bounce(RectTransform rt)
        {
            var basePos = rt.anchoredPosition;
            while (rt != null)
            {
                float k = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f));
                rt.anchoredPosition = basePos + new Vector2(0f, k * 18f);
                yield return null;
            }
        }

        void Btn(RectTransform parent, string text, Sprite s, Vector2 pos, Color outline, Action onClick)
        {
            var img = Img(parent, "Btn_" + text, s, pos, new Vector2(340f, 110f));
            img.type = Image.Type.Sliced;
            var l = Label(img.rectTransform, text, UI.UiFont.Button, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 3f), new Vector2(320f, 96f));
            Outline(l, outline, 3f);
            img.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            img.gameObject.AddComponent<UI.ButtonBounce>();
        }

        public void ClosePopup(Action then)
        {
            if (popup == null) return;
            var r = popup;
            popup = null;
            StartCoroutine(CloseRoutine(r));
            then?.Invoke();
        }

        // =====================================================================
        // Thanh việc đang làm
        // =====================================================================

        public void ShowTaskBar(string text, Action onLater)
        {
            HideTaskBar();
            taskBar = new GameObject("HelpTaskBar", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            var rt = (RectTransform)taskBar.transform;
            rt.SetParent(canvas.transform, false);
            Stretch(rt);
            var cv = taskBar.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 3900; // dưới popup (≥ 4000)

            var panel = Img(rt, "Panel", Res("Settings/set_row"), Vector2.zero, new Vector2(1060f, 150f));
            panel.type = Image.Type.Sliced;
            var p = panel.rectTransform;
            p.anchorMin = p.anchorMax = new Vector2(0.5f, 1f);
            p.pivot = new Vector2(0.5f, 1f);
            p.anchoredPosition = new Vector2(0f, -150f);
            taskText = Label(p, text, 34, Brown, TextAnchor.MiddleCenter, new Vector2(-40f, 0f), new Vector2(900f, 130f));
            taskText.horizontalOverflow = HorizontalWrapMode.Wrap; taskText.verticalOverflow = VerticalWrapMode.Truncate;
            UI.UiFont.Fit(taskText, 34, UI.UiFont.MinReadable);
            taskBase = text;
            taskPanel = p; FitTaskBar(text);
            var close = Img(p, "Later", Res("Level/lv_close"), new Vector2(490f, 40f), new Vector2(64f, 66f));
            close.rectTransform.anchorMin = close.rectTransform.anchorMax = new Vector2(0.5f, 1f); // bám góc trên khi thanh cao lên
            close.rectTransform.anchoredPosition = new Vector2(490f, -35f);
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => onLater?.Invoke());
            close.gameObject.AddComponent<UI.ButtonBounce>();
        }

        public void SetTaskBarVisible(bool on) { if (taskBar != null) taskBar.SetActive(on); }

        /// <summary>08/12: thanh hướng dẫn tự cao lên cho đủ mọi dòng (dòng đếm "x/4", đếm giờ...) — trước bị cắt còn 2 dòng.</summary>
        void FitTaskBar(string text)
        {
            if (taskText == null || taskPanel == null) return;
            var tr = taskText.rectTransform;
            float w = tr.rect.width > 1f ? tr.rect.width : tr.sizeDelta.x;
            var set = taskText.GetGenerationSettings(new Vector2(w, 0f));
            set.resizeTextForBestFit = false;
            set.fontSize = 32;
            set.scaleFactor = 1f;
            float h = taskText.cachedTextGeneratorForLayout.GetPreferredHeight(text ?? "", set);
            float textH = Mathf.Clamp(h + 16f, 130f, 420f);
            tr.sizeDelta = new Vector2(tr.sizeDelta.x, textH);
            taskPanel.sizeDelta = new Vector2(taskPanel.sizeDelta.x, textH + 20f);
        }

        string taskBase;

        /// <summary>Đổi dòng hướng dẫn (tiến độ "2/5", đếm giờ). Đang hiện câu báo lỗi thì đổi sau khi câu đó tắt.</summary>
        public void SetTaskText(string text)
        {
            taskBase = text;
            if (taskText != null && taskFlash == null && taskText.text != text) { taskText.text = text; FitTaskBar(text); }
        }

        /// <summary>Hiện tạm 1 câu (lời nhân vật khi chạm sai...), rồi trở lại dòng hướng dẫn.</summary>
        public void FlashTask(string text, string back, float seconds = 2.8f)
        {
            if (taskText == null) return;
            if (taskFlash != null) StopCoroutine(taskFlash);
            taskFlash = StartCoroutine(Flash(text, back, seconds));
        }

        IEnumerator Flash(string text, string back, float seconds)
        {
            taskText.text = text; taskText.color = Hex("#B3261E"); FitTaskBar(text);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
            if (taskText != null) { taskText.text = taskBase ?? back; taskText.color = Brown; FitTaskBar(taskText.text); }
            taskFlash = null;
        }

        public void HideTaskBar()
        {
            if (taskFlash != null) { StopCoroutine(taskFlash); taskFlash = null; }
            if (taskBar != null) Destroy(taskBar);
            taskBar = null; taskText = null; taskBase = null;
        }

        /// <summary>Một câu thông báo trên thanh việc, tự tắt sau vài giây (vd. đã làm đủ 10 lời nhờ hôm nay).</summary>
        public void Toast(string text, float seconds = 4f)
        {
            ShowTaskBar(text, HideTaskBar);
            StartCoroutine(HideAfter(taskBar, seconds));
        }

        IEnumerator HideAfter(GameObject bar, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
            if (bar != null && bar == taskBar) HideTaskBar();
        }

        // =====================================================================
        // Chữ bay
        // =====================================================================

        public void FloatText(Vector3 world, string text, Color color)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var go = new GameObject("HelpFloat", typeof(RectTransform), typeof(Canvas));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas.transform, false);
            var cv = go.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 4200;
            Camera ccam = canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, cam.WorldToScreenPoint(world), ccam, out var lp);
            rt.anchoredPosition = lp; rt.sizeDelta = new Vector2(500f, 80f);
            var l = Label(rt, text, UI.UiFont.Number, color, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(500f, 80f));
            Outline(l, TitleOutline, 3f);
            StartCoroutine(Rise(rt, l));
        }

        static IEnumerator Rise(RectTransform rt, Text l)
        {
            var start = rt.anchoredPosition;
            const float dur = 1.6f;
            for (float t = 0f; t < dur && rt != null; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                rt.anchoredPosition = start + new Vector2(0f, 120f * (1f - (1f - k) * (1f - k)));
                var c = l.color; c.a = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f; l.color = c;
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
        }

        // =====================================================================
        // Tiện ích (giống SettingsPopup)
        // =====================================================================

        IEnumerator PopIn(GameObject r, RectTransform win)
        {
            var g = r.GetComponent<CanvasGroup>();
            for (float t = 0f; t < 0.22f && r != null; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.22f;
                g.alpha = k;
                win.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, 1f - (1f - k) * (1f - k));
                yield return null;
            }
            if (r != null) { g.alpha = 1f; win.localScale = Vector3.one; }
        }

        static IEnumerator CloseRoutine(GameObject r)
        {
            var g = r.GetComponent<CanvasGroup>();
            g.interactable = false; g.blocksRaycasts = false;
            for (float t = 0f; t < 0.15f && r != null; t += Time.unscaledDeltaTime) { g.alpha = 1f - t / 0.15f; yield return null; }
            if (r != null) Destroy(r);
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
        static Sprite Res(string path) => Resources.Load<Sprite>(path);
        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        static Image Img(RectTransform parent, string name, Sprite s, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = s;
            return img;
        }

        Text Label(RectTransform parent, string text, int size, Color color, TextAnchor align, Vector2 pos, Vector2 box)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = go.GetComponent<Text>();
            t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Outline(Text t, Color c, float d) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = c; o.effectDistance = new Vector2(d, -d); }
        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    }
}
