using System;
using System.Collections;
using System.Collections.Generic;
using LangCo.Shop;
using LangCo.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// "Kho lưu trữ" (nút hộp dưới phải): giữ công trình được thưởng (đổi xẻng) và công trình trong gói IAP.
    /// - Thưởng nhiệm vụ: vào kho ngay lúc nhận, rồi mở chế độ đặt luôn; đặt xong mới trừ khỏi kho, bấm Huỷ thì vẫn còn trong kho.
    /// - Gói IAP: công trình chuyển thẳng vào kho (popup Nhận thưởng báo 1 dòng).
    /// Chạm thẻ trong kho → đóng popup, đặt công trình (miễn phí, không XP). Nút hộp có chấm than đỏ khi kho có đồ.
    /// Giao diện giống popup Tiến trình level (ảnh Resources/Level), dựng bằng code.
    /// </summary>
    public class StoragePopup : MonoBehaviour
    {
        [Serializable]
        public class State
        {
            public List<string> items = new List<string>(); // tên công trình (displayName), trùng tên = nhiều cái
            // song song với items: 0 = công trình thưởng / IAP (đặt xuống thì xây như mới);
            // >= 1 = công trình người chơi cất từ map ở cấp này (đặt lại là xong ngay, giữ cấp). Bản lưu cũ thiếu = 0.
            public List<int> levels = new List<int>();
        }

        public State state = new State();
        public GameHud hud;
        public BuildingLayer buildings;

        public static StoragePopup Instance { get; private set; }

        static readonly Color Brown = Hex("#4A2410"), Cream = Hex("#FFF3CF"), Blue = Hex("#2A5BB5");
        const float K = 2.2f;
        const float TrackH = 815f, ThumbH = 160f, ViewH = 760f;

        Font font;
        ShopCatalog catalog;
        GameObject badge, root;
        ScrollRect scroll;
        RectTransform content, track, thumb;

        void Awake() => Instance = this;

        void Start()
        {
            if (hud == null) hud = GetComponent<GameHud>();
            if (buildings == null) buildings = FindFirstObjectByType<BuildingLayer>();
            font = hud != null && hud.levelText != null ? hud.levelText.font : null;
            if (hud != null && hud.storageButton != null)
            {
                hud.storageButton.onClick.AddListener(Show);
                MakeBadge();
            }
            RefreshBadge();
        }

        // =====================================================================
        // Dữ liệu
        // =====================================================================

        public int Count => state.items.Count;

        /// <summary>Giữ danh sách cấp dài bằng danh sách tên (bản lưu cũ chưa có cấp).</summary>
        void SyncLevels()
        {
            if (state.levels == null) state.levels = new List<int>();
            while (state.levels.Count < state.items.Count) state.levels.Add(0);
            if (state.levels.Count > state.items.Count) state.levels.RemoveRange(state.items.Count, state.levels.Count - state.items.Count);
        }

        void AddEntry(string name, int level)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            SyncLevels();
            state.items.Add(name.Trim());
            state.levels.Add(Mathf.Max(0, level));
            Debug.Log($"[Kho] Cất vào kho: {name}{(level > 0 ? $" (cấp {level})" : "")} (kho có {state.items.Count})");
            Changed();
        }

        /// <summary>Công trình thưởng / gói IAP (đặt xuống thì xây như mới).</summary>
        public void Add(string name) => AddEntry(name, 0);
        public void Add(ShopItem item) { if (item != null) Add(item.displayName); }

        /// <summary>Công trình đã xây, người chơi cất từ map (giữ cấp).</summary>
        public void AddStored(ShopItem item, int level) { if (item != null) AddEntry(item.displayName, Mathf.Max(1, level)); }

        bool Remove(string name, int level)
        {
            SyncLevels();
            int i = -1;
            for (int k = 0; k < state.items.Count; k++)
                if (state.levels[k] == level && SameName(state.items[k], name)) { i = k; break; }
            if (i < 0) return false;
            state.items.RemoveAt(i);
            state.levels.RemoveAt(i);
            Debug.Log($"[Kho] Lấy ra đặt: {name} (kho còn {state.items.Count})");
            Changed();
            return true;
        }

        /// <summary>Bản lưu cũ: công trình IAP còn chờ đặt → chuyển vào kho.</summary>
        public void TakePending(List<string> pending)
        {
            if (pending == null || pending.Count == 0) return;
            SyncLevels();
            foreach (var n in pending) if (!string.IsNullOrWhiteSpace(n)) { state.items.Add(n.Trim()); state.levels.Add(0); }
            Debug.Log($"[Kho] Chuyển {pending.Count} công trình IAP chưa đặt vào kho");
            pending.Clear();
            RefreshBadge();
        }

        void Changed()
        {
            RefreshBadge();
            var save = FindFirstObjectByType<SaveSystem>();
            if (save != null) save.Save();
        }

        /// <summary>Đặt 1 công trình trong kho lên map (miễn phí). Đặt xong mới trừ khỏi kho; huỷ thì giữ nguyên.</summary>
        public bool Place(string name, int level = 0)
        {
            var it = FindItem(name);
            if (it == null) { Debug.LogWarning($"[Kho] Không thấy công trình \"{name}\" trong ShopCatalog"); return false; }
            if (buildings == null || !buildings.BeginFreePlacement(it, () => Remove(name, level), level))
            {
                Toast("Chưa đặt được công trình này");
                return false;
            }
            return true;
        }

        public bool Place(ShopItem item) => item != null && Place(item.displayName);

        public ShopItem FindItem(string name)
        {
            if (catalog == null) { var all = Resources.FindObjectsOfTypeAll<ShopCatalog>(); if (all.Length > 0) catalog = all[0]; }
            return catalog != null ? catalog.items.Find(x => x != null && SameName(x.displayName, name)) : null;
        }

        static bool SameName(string a, string b) =>
            string.Equals(a?.Trim().Normalize(), b?.Trim().Normalize(), StringComparison.OrdinalIgnoreCase);

        /// <summary>Gom theo tên + cấp, giữ thứ tự cất vào.</summary>
        List<(string name, int level, int count)> Grouped()
        {
            SyncLevels();
            var list = new List<(string name, int level, int count)>();
            for (int k = 0; k < state.items.Count; k++)
            {
                string n = state.items[k]; int lv = state.levels[k];
                int i = list.FindIndex(x => x.level == lv && SameName(x.name, n));
                if (i < 0) list.Add((n, lv, 1)); else list[i] = (list[i].name, lv, list[i].count + 1);
            }
            return list;
        }

        // =====================================================================
        // Hiệu ứng: công trình trên map bay vào nút Kho
        // =====================================================================

        /// <summary>Ảnh công trình bay từ vị trí trên map (world) theo đường cong vào nút Kho, nhỏ dần; nút nảy khi tới.</summary>
        public void FlyIn(Sprite sprite, Vector3 worldPos, float screenHeight)
        {
            if (sprite == null || hud == null || hud.storageButton == null) return;
            var canvas = hud.GetComponentInParent<Canvas>().rootCanvas;
            var canvasRt = (RectTransform)canvas.transform;
            var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var cam = Camera.main;
            if (cam == null) return;
            Vector2 screen = cam.WorldToScreenPoint(worldPos);
            if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRt, screen, uiCam, out var start)) return;

            var go = new GameObject("StoreFly", typeof(RectTransform), typeof(Canvas), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvasRt, false);
            var cv = go.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 4300;
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.preserveAspect = true; img.raycastTarget = false;
            // cỡ ban đầu ≈ cỡ công trình đang thấy trên màn hình (đổi px màn hình → đơn vị canvas)
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            float h0 = Mathf.Clamp(screenHeight / scale, 120f, 520f);
            float aspect = sprite.rect.height > 0f ? sprite.rect.width / sprite.rect.height : 1f;
            rt.sizeDelta = new Vector2(h0 * aspect, h0);
            rt.position = start;
            StartCoroutine(FlyRoutine(rt, (RectTransform)hud.storageButton.transform));
        }

        IEnumerator FlyRoutine(RectTransform fly, RectTransform target)
        {
            Vector3 a = fly.position;
            const float dur = 0.75f;
            // nảy nhẹ tại chỗ (nhấc lên) rồi bay vòng cung vào nút
            for (float t = 0f; t < 0.18f && fly != null; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.18f;
                fly.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            for (float t = 0f; t < dur && fly != null && target != null; t += Time.unscaledDeltaTime)
            {
                float k = t / dur, e = k * k * (3f - 2f * k);
                Vector3 b = target.position;
                Vector3 mid = (a + b) * 0.5f + Vector3.up * Mathf.Abs(b.x - a.x) * 0.35f; // vòng cung lên trên
                Vector3 p = Vector3.Lerp(Vector3.Lerp(a, mid, e), Vector3.Lerp(mid, b, e), e);
                fly.position = p;
                fly.localScale = Vector3.one * Mathf.Lerp(1f, 0.18f, e);
                yield return null;
            }
            if (fly != null) Destroy(fly.gameObject);
            if (target == null) yield break;
            AudioManager.PlayHarvest();
            // nút Kho nảy lên khi công trình tới
            var baseScale = target.localScale;
            for (float t = 0f; t < 0.3f && target != null; t += Time.unscaledDeltaTime)
            {
                target.localScale = baseScale * (1f + 0.18f * Mathf.Sin(t / 0.3f * Mathf.PI));
                yield return null;
            }
            if (target != null) target.localScale = baseScale;
        }

        // =====================================================================
        // Chấm than đỏ trên nút hộp (giống chấm trên nút Xây dựng)
        // =====================================================================

        void MakeBadge()
        {
            var btn = (RectTransform)hud.storageButton.transform;
            var src = hud.buildButton != null ? hud.buildButton.transform.Find("AlertBadge") : null;
            if (src != null)
            {
                badge = Instantiate(src.gameObject, btn, false);
                badge.name = "AlertBadge";
                var srt = (RectTransform)src;
                var house = (RectTransform)hud.buildButton.transform;
                // cùng vị trí tương đối như trên nút Xây dựng (góc trên phải)
                float k = house.rect.width > 0f ? btn.rect.width / house.rect.width : 1f;
                ((RectTransform)badge.transform).anchoredPosition = srt.anchoredPosition * k;
            }
            else
            {
                // dự phòng: chấm đỏ có dấu "!"
                var img = Img(btn, "AlertBadge", Capsule(), new Vector2(btn.rect.width * 0.3f, btn.rect.height * 0.42f), new Vector2(40f, 56f));
                img.type = Image.Type.Sliced; img.color = Hex("#D62F1F");
                var t = Label((RectTransform)img.transform, "!", 40, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(40f, 56f));
                Outline(t, Brown, 2f);
                badge = img.gameObject;
            }
            foreach (var g in badge.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;

            // Nút Xây dựng: bỏ hẳn dấu "!" và chấm đỏ số 7 (người dùng 02/12) — ẩn cả trên scene cũ
            if (hud.buildButton != null)
            {
                if (src != null) src.gameObject.SetActive(false);
                var count = hud.buildButton.transform.Find("CountBadge");
                if (count != null) count.gameObject.SetActive(false);
            }
        }

        public void RefreshBadge()
        {
            if (badge != null) badge.SetActive(state.items.Count > 0);
        }

        // =====================================================================
        // Popup Kho
        // =====================================================================

        public void Show()
        {
            if (root != null) return;
            root = NewRoot(out var rt);

            var win = Sliced(rt, "Window", L("lv_frame"), new Vector2(0f, -46f), new Vector2(1450f, 880f)).rectTransform;
            var boxSprite = hud != null && hud.storageButton != null ? hud.storageButton.GetComponent<Image>().sprite : null;
            var icon = Img(win, "Icon", boxSprite != null ? boxSprite : L("lv_star"), new Vector2(-627f, 412f), new Vector2(118f, 118f));
            icon.preserveAspect = true; icon.raycastTarget = false;
            Label(win, "Kho lưu trữ", UiFont.Title, Brown, TextAnchor.MiddleCenter, new Vector2(0f, 386f), new Vector2(900f, 90f));
            var close = Img(win, "Close", L("lv_close"), new Vector2(665f, 386f), new Vector2(66f, 70f));
            var r = root;
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => Close(r));

            var groups = Grouped();
            if (groups.Count == 0)
            {
                Label(win, "Kho đang trống", 52, Brown, TextAnchor.MiddleCenter, new Vector2(0f, 20f), new Vector2(1200f, 80f));
                Label(win, "Công trình được thưởng, mua trong gói, hoặc bạn cất từ làng sẽ nằm ở đây", UiFont.Body, Blue, TextAnchor.UpperCenter, new Vector2(0f, -115f), new Vector2(1300f, 130f));
            }
            else BuildGrid(win, groups);

            StartCoroutine(PopIn(root, win));
        }

        void BuildGrid(RectTransform win, List<(string name, int level, int count)> groups)
        {
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image)).GetComponent<RectTransform>();
            viewport.SetParent(win, false);
            viewport.sizeDelta = new Vector2(1400f, ViewH);
            viewport.anchoredPosition = new Vector2(0f, -48f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 1f);
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic; scroll.inertia = true; scroll.decelerationRate = 0.12f;
            scroll.scrollSensitivity = 45f;

            Vector2 P(float x, float y) => new Vector2(x, -y);
            Label(content, "Chạm vào công trình để đặt vào làng (miễn phí)", UiFont.Body, Blue, TextAnchor.MiddleCenter, P(0f, 50f), new Vector2(1200f, 60f));
            var line = Img(content, "Line", null, P(0f, 100f), new Vector2(1300f, 3f));
            line.color = Hex("#E9D6A4"); line.raycastTarget = false;

            // Lưới thẻ: 7 cột, tên dưới thẻ (tối đa 3 dòng, tự co 32 → 28), số lượng góc dưới phải — cùng kiểu popup Tiến trình level
            // (06/12: chữ tên to lên nên cột rộng hơn: 8 → 7 cột, hàng cao hơn)
            const int cols = 7;
            const float cw = 151f, ch = 145f, px = 190f, nameH = 122f, py = ch + 6f + nameH + 12f, gridTop = 130f;
            float x0 = -(cols - 1) * px * 0.5f;
            for (int i = 0; i < groups.Count; i++)
            {
                var (name, level, count) = groups[i];
                var it = FindItem(name);
                var pos = P(x0 + (i % cols) * px, gridTop + ch * 0.5f + (i / cols) * py);
                var card = Img(content, "Card", L("lv_card_built"), pos, new Vector2(cw, ch));
                var art = Img(card.rectTransform, "Art", it != null ? (it.icon != null ? it.icon : it.mapSprite) : null, new Vector2(0f, -4f), new Vector2(cw * 0.82f, ch * 0.78f));
                art.preserveAspect = true; art.raycastTarget = false;
                if (art.sprite == null) art.color = new Color(1f, 1f, 1f, 0f);

                var pill = Img(card.rectTransform, "Count", Capsule(), new Vector2(cw * 0.5f - 36f, -ch * 0.5f + 22f), new Vector2(68f, 42f));
                pill.type = Image.Type.Sliced; pill.color = new Color(0.29f, 0.14f, 0.06f, 0.92f); pill.raycastTarget = false;
                Label(pill.rectTransform, "x" + count, UiFont.Badge, Cream, TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(68f, 42f));

                string shown = it != null ? it.displayName : name;
                if (level >= 2) shown += $" · Cấp {level}"; // công trình cất từ map đã nâng cấp
                var n = Label(content, shown, UiFont.Caption, Brown, TextAnchor.UpperCenter, pos + new Vector2(0f, -ch * 0.5f - 6f - nameH * 0.5f), new Vector2(px - 4f, nameH));
                n.lineSpacing = 0.85f;
                UiFont.Fit(n, UiFont.Caption, UiFont.MinReadable);

                string nm = name; int lv = level;
                var b = card.gameObject.AddComponent<Button>();
                b.onClick.AddListener(() => { var rr = root; Close(rr, () => Place(nm, lv)); });
            }
            int rows = Mathf.Max(1, (groups.Count + cols - 1) / cols);
            content.sizeDelta = new Vector2(1400f, gridTop + rows * py + 20f);
            for (int i = 0; i < content.childCount; i++)
            {
                var c = (RectTransform)content.GetChild(i);
                c.anchorMin = c.anchorMax = new Vector2(0.5f, 1f);
            }

            // Thanh cuộn bên phải — chỉ khi nhiều hơn 1 màn
            if (content.sizeDelta.y > ViewH)
            {
                var tr = Img((RectTransform)root.transform, "ScrollTrack", Capsule(), new Vector2(785f, -43f), new Vector2(34f, TrackH));
                tr.type = Image.Type.Sliced; tr.color = new Color(0.36f, 0.27f, 0.2f, 0.75f);
                track = tr.rectTransform;
                thumb = Img(track, "Thumb", L("lv_scroll_thumb"), Vector2.zero, new Vector2(42f, ThumbH)).rectTransform;
                thumb.GetComponent<Image>().raycastTarget = false;
                tr.gameObject.AddComponent<TrackInput>().owner = this;
                scroll.onValueChanged.AddListener(_ => SyncThumb());
                SyncThumb();
            }
        }

        void SyncThumb()
        {
            if (content == null || thumb == null) return;
            float max = Mathf.Max(1f, content.sizeDelta.y - ViewH);
            float t = Mathf.Clamp01(content.anchoredPosition.y / max);
            thumb.anchoredPosition = new Vector2(0f, Mathf.Lerp((TrackH - ThumbH) * 0.5f, -(TrackH - ThumbH) * 0.5f, t));
        }

        void ScrollToTrackPoint(Vector2 screen, Camera cam)
        {
            if (track == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(track, screen, cam, out var lp)) return;
            float t = Mathf.Clamp01(((TrackH - ThumbH) * 0.5f - lp.y) / (TrackH - ThumbH));
            scroll.StopMovement();
            content.anchoredPosition = new Vector2(0f, t * Mathf.Max(0f, content.sizeDelta.y - ViewH));
            SyncThumb();
        }

        class TrackInput : MonoBehaviour, IPointerDownHandler, IDragHandler
        {
            public StoragePopup owner;
            public void OnPointerDown(PointerEventData e) => owner.ScrollToTrackPoint(e.position, e.pressEventCamera);
            public void OnDrag(PointerEventData e) => owner.ScrollToTrackPoint(e.position, e.pressEventCamera);
        }

        // =====================================================================
        // Dựng giao diện (cùng kiểu LevelPopups)
        // =====================================================================

        GameObject NewRoot(out RectTransform rt)
        {
            var canvas = hud != null ? hud.GetComponentInParent<Canvas>().rootCanvas : FindFirstObjectByType<Canvas>().rootCanvas;
            var go = new GameObject("StoragePopup", typeof(RectTransform), typeof(CanvasGroup), typeof(Canvas), typeof(GraphicRaycaster));
            rt = (RectTransform)go.transform;
            rt.SetParent(canvas.transform, false);
            Stretch(rt);
            var cv = go.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 4100;
            var dim = Img(rt, "Dim", null, Vector2.zero, Vector2.zero);
            Stretch(dim.rectTransform);
            dim.rectTransform.offsetMin = new Vector2(-1000f, -1000f); dim.rectTransform.offsetMax = new Vector2(1000f, 1000f);
            dim.color = new Color(0.13f, 0.12f, 0.12f, 0.62f);
            var b = dim.gameObject.AddComponent<Button>();   // chạm ra ngoài khung = đóng
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => Close(go));
            return go;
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

        void Close(GameObject r, Action then = null) => StartCoroutine(CloseRoutine(r, then));

        IEnumerator CloseRoutine(GameObject r, Action then)
        {
            if (r == null) { then?.Invoke(); yield break; }
            var g = r.GetComponent<CanvasGroup>();
            if (!g.interactable) yield break; // đang đóng rồi
            g.interactable = false;
            for (float t = 0f; t < 0.15f && r != null; t += Time.unscaledDeltaTime) { g.alpha = 1f - t / 0.15f; yield return null; }
            if (r == root) { root = null; content = null; scroll = null; track = null; thumb = null; }
            if (r != null) Destroy(r);
            then?.Invoke();
        }

        void Toast(string text)
        {
            var canvas = hud != null ? hud.GetComponentInParent<Canvas>().rootCanvas : FindFirstObjectByType<Canvas>().rootCanvas;
            var go = new GameObject("Toast", typeof(RectTransform), typeof(CanvasGroup), typeof(Canvas));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas.transform, false);
            var cv = go.GetComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 4200;
            var g = go.GetComponent<CanvasGroup>(); g.blocksRaycasts = false;
            var bg = Img(rt, "Bg", Capsule(), new Vector2(0f, -330f), new Vector2(980f, 76f));
            bg.type = Image.Type.Sliced; bg.color = new Color(0.29f, 0.14f, 0.06f, 0.92f);
            Label(bg.rectTransform, text, UiFont.Caption, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(940f, 70f));
            StartCoroutine(ToastLife(go));
        }

        IEnumerator ToastLife(GameObject go)
        {
            var g = go.GetComponent<CanvasGroup>();
            for (float t = 0f; t < 2.2f && go != null; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Clamp01(Mathf.Min(t / 0.15f, (2.2f - t) / 0.4f)); yield return null; }
            if (go != null) Destroy(go);
        }

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static Sprite L(string name)
        {
            if (!cache.TryGetValue(name, out var s) || s == null) cache[name] = s = Resources.Load<Sprite>("Level/" + name);
            return s;
        }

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

        static Image Sliced(RectTransform parent, string name, Sprite s, Vector2 pos, Vector2 size)
        {
            var img = Img(parent, name, s, pos, size);
            if (s != null && s.border != Vector4.zero) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = K; }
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
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Outline(Text t, Color c, float d) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = c; o.effectDistance = new Vector2(d, -d); }

        static Sprite capsule;
        static Sprite Capsule()
        {
            if (capsule != null) return capsule;
            const int w = 64, h = 64; float r = 31.5f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f));
                px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f));
            }
            tex.SetPixels(px); tex.Apply(false, true);
            return capsule = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(31, 31, 31, 31));
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    }
}
