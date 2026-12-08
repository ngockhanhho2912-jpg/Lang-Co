using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Nút bánh răng (góc trên phải HUD) + popup "Cài đặt" theo "Cài đặt (xem trước)" và sheet "POPUP CÀI ĐẶT UNITY".
    /// Ảnh trong Resources/Settings, giao diện dựng bằng code (không cần dựng lại scene).
    /// Âm nhạc / Hiệu ứng âm thanh gắn với AudioManager; Thông báo chỉ lưu lựa chọn (game chưa có thông báo đẩy).
    /// </summary>
    public class SettingsPopup : MonoBehaviour
    {
        public const string NotificationsKey = "LangCo.Notifications";

        /// <summary>Người chơi có bật "Thông báo" không (mặc định TẮT như bản xem trước).</summary>
        public static bool NotificationsOn
        {
            get => PlayerPrefs.GetInt(NotificationsKey, 0) != 0;
            set { PlayerPrefs.SetInt(NotificationsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public GameHud hud;
        public Button gearButton;

        static readonly Color Brown = Hex("#4A2410"), TitleCream = Hex("#FFF3DE"), TitleOutline = Hex("#3B1D0E"),
                              VersionColor = Hex("#9A5A35"), OnOutline = Hex("#2F6B1E"), OffText = Hex("#5E4632");

        // Kích thước theo màn thiết kế 1920×1080 (đo từ bản xem trước)
        static readonly Vector2 WinSize = new Vector2(924f, 677f), RowSize = new Vector2(739f, 116f),
                                IconSize = new Vector2(83f, 83f), ToggleSize = new Vector2(140f, 66f), KnobSize = new Vector2(52f, 52f);
        static readonly float[] RowY = { 98f, -33f, -173f };
        const float ToggleX = 269f, KnobTravel = 40f;

        Font font;
        GameObject root;

        void Start()
        {
            if (hud == null) hud = GetComponent<GameHud>();
            font = hud != null && hud.levelText != null ? hud.levelText.font : null;
            if (gearButton == null) CreateGearButton();
            if (gearButton != null) gearButton.onClick.AddListener(Show);
        }

        // =====================================================================
        // Nút mở trên HUD: góc trên phải, cạnh các thanh chỉ số
        // =====================================================================

        void CreateGearButton()
        {
            var safe = FindSafeArea();
            if (safe == null) return;
            var go = new GameObject("Settings", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UI.ButtonBounce));
            var rt = (RectTransform)go.transform;
            rt.SetParent(safe, false);
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-64f, -99f);
            rt.sizeDelta = new Vector2(86f, 85f);
            var img = go.GetComponent<Image>();
            img.sprite = S("set_gear");
            img.preserveAspect = true;
            var b = go.GetComponent<Button>();
            b.transition = Selectable.Transition.None;
            gearButton = b;
            StartCoroutine(SlideIn(rt, new Vector2(320f, 0f), 0.3f)); // trượt vào như các thanh chỉ số bên phải
        }

        /// <summary>Vùng an toàn của HUD = cha của nhóm thanh chỉ số "Happiness".</summary>
        RectTransform FindSafeArea()
        {
            if (hud == null || hud.happinessText == null) return hud != null ? (RectTransform)hud.transform : null;
            var t = hud.happinessText.transform;
            while (t.parent != null && t.name != "Happiness") t = t.parent;
            return t.parent as RectTransform;
        }

        static IEnumerator SlideIn(RectTransform rt, Vector2 offset, float delay)
        {
            var end = rt.anchoredPosition;
            rt.anchoredPosition = end + offset;
            for (float t = 0f; t < delay; t += Time.unscaledDeltaTime) yield return null;
            const float dur = 0.45f;
            for (float t = 0f; t < dur && rt != null; t += Time.unscaledDeltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / dur, 3f);
                rt.anchoredPosition = Vector2.LerpUnclamped(end + offset, end, k);
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = end;
        }

        // =====================================================================
        // Popup
        // =====================================================================

        public void Show()
        {
            if (root != null) return;
            var canvas = hud != null ? hud.GetComponentInParent<Canvas>().rootCanvas : FindFirstObjectByType<Canvas>().rootCanvas;
            root = new GameObject("SettingsPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(Canvas), typeof(GraphicRaycaster));
            var rt = (RectTransform)root.transform;
            rt.SetParent(canvas.transform, false);
            Stretch(rt);
            var cv = root.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 4100;

            // Nền tối: chạm ra ngoài khung = đóng
            var dim = Img(rt, "Dim", null, Vector2.zero, Vector2.zero);
            Stretch(dim.rectTransform);
            dim.rectTransform.offsetMin = new Vector2(-1000f, -1000f); dim.rectTransform.offsetMax = new Vector2(1000f, 1000f);
            dim.color = new Color(0.13f, 0.12f, 0.12f, 0.62f);
            var db = dim.gameObject.AddComponent<Button>();
            db.transition = Selectable.Transition.None;
            db.onClick.AddListener(Close);

            var win = Img(rt, "Window", S("set_frame"), Vector2.zero, WinSize).rectTransform;
            var title = Label(win, "Cài đặt", UI.UiFont.Title, TitleCream, TextAnchor.MiddleCenter, new Vector2(0f, 288f), new Vector2(600f, 100f));
            Outline(title, TitleOutline, 4f);
            var close = Img(win, "Close", L("lv_close"), new Vector2(403f, 286f), new Vector2(72f, 75f));
            close.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            close.gameObject.AddComponent<UI.ButtonBounce>();

            Row(win, 0, "set_ic_music", "Âm nhạc", AudioManager.MusicOn, v => AudioManager.MusicOn = v);
            Row(win, 1, "set_ic_sfx", "Hiệu ứng âm thanh", AudioManager.SfxOn, v => AudioManager.SfxOn = v);
            Row(win, 2, "set_ic_bell", "Thông báo", NotificationsOn, v => NotificationsOn = v);

            Label(win, "Phiên bản " + Application.version, UI.UiFont.Caption, VersionColor, TextAnchor.MiddleCenter, new Vector2(0f, -268f), new Vector2(600f, 40f));

            // Nút xem lại hướng dẫn (06/12): nằm ngay dưới khung, chơi lại phần hướng dẫn chính từ đầu (quà chỉ nhận 1 lần)
            if (LangCo.Tutorial.TutorialManager.Instance != null)
            {
                var replay = Img(win, "ReplayTutorial", L("up_btn_green"), new Vector2(0f, -WinSize.y * 0.5f - 66f), new Vector2(460f, 104f));
                replay.type = Image.Type.Sliced;
                var rl = Label(replay.rectTransform, "Xem lại hướng dẫn", UI.UiFont.Button, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 3f), new Vector2(440f, 90f));
                Outline(rl, OnOutline, 3f);
                replay.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    Close();
                    LangCo.Tutorial.TutorialManager.Instance?.Restart();
                });
                replay.gameObject.AddComponent<UI.ButtonBounce>();
            }

            StartCoroutine(PopIn(root, win));
        }

        void Row(RectTransform win, int index, string icon, string text, bool on, Action<bool> changed)
        {
            var row = Img(win, "Row", S("set_row"), new Vector2(0f, RowY[index]), RowSize).rectTransform;
            Img(row, "Icon", S(icon), new Vector2(-307f, 0f), IconSize).raycastTarget = false;
            Label(row, text, 40, Brown, TextAnchor.MiddleLeft, new Vector2(-30f, 2f), new Vector2(420f, 80f));

            // Công tắc: đổi nền bật/tắt, nút gạt bên phải khi BẬT, bên trái khi TẮT
            var bg = Img(row, "Toggle", null, new Vector2(ToggleX, 0f), ToggleSize);
            var label = Label(bg.rectTransform, "", UI.UiFont.Badge, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(80f, 50f));
            var labelOutline = label.gameObject.AddComponent<Outline>();
            labelOutline.effectDistance = new Vector2(2f, -2f);
            var knob = Img(bg.rectTransform, "Knob", S("set_knob"), Vector2.zero, KnobSize);
            knob.raycastTarget = false;

            bool state = on;
            Coroutine slide = null;
            void Apply(bool animate)
            {
                bg.sprite = S(state ? "set_toggle_on" : "set_toggle_off");
                label.text = state ? "BẬT" : "TẮT";
                label.color = state ? Color.white : OffText;
                labelOutline.enabled = state;
                labelOutline.effectColor = OnOutline;
                label.rectTransform.anchoredPosition = new Vector2(state ? -27f : 22f, 3f);
                var target = new Vector2(state ? KnobTravel : -KnobTravel, 3f);
                if (slide != null) StopCoroutine(slide);
                if (animate) slide = StartCoroutine(SlideKnob(knob.rectTransform, target));
                else knob.rectTransform.anchoredPosition = target;
            }
            Apply(false);

            // Chạm cả dòng hoặc công tắc đều đổi trạng thái
            void Flip() { state = !state; Apply(true); changed(state); }
            bg.gameObject.AddComponent<Button>().onClick.AddListener(Flip);
            var rb = row.gameObject.AddComponent<Button>();
            rb.transition = Selectable.Transition.None;
            rb.onClick.AddListener(Flip);
        }

        static IEnumerator SlideKnob(RectTransform knob, Vector2 target)
        {
            var from = knob.anchoredPosition;
            const float dur = 0.14f;
            for (float t = 0f; t < dur && knob != null; t += Time.unscaledDeltaTime)
            {
                float k = 1f - (1f - t / dur) * (1f - t / dur);
                knob.anchoredPosition = Vector2.Lerp(from, target, k);
                yield return null;
            }
            if (knob != null) knob.anchoredPosition = target;
        }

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

        public void Close()
        {
            if (root == null) return;
            var r = root;
            root = null;
            PlayerPrefs.Save();
            StartCoroutine(CloseRoutine(r));
        }

        static IEnumerator CloseRoutine(GameObject r)
        {
            var g = r.GetComponent<CanvasGroup>();
            g.interactable = false;
            for (float t = 0f; t < 0.15f && r != null; t += Time.unscaledDeltaTime) { g.alpha = 1f - t / 0.15f; yield return null; }
            if (r != null) Destroy(r);
        }

        // =====================================================================
        // Tiện ích
        // =====================================================================

        static Sprite S(string name) => Resources.Load<Sprite>("Settings/" + name);
        static Sprite L(string name) => Resources.Load<Sprite>("Level/" + name);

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
