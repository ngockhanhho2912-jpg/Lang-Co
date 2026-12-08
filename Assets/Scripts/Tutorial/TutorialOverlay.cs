using System;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Tutorial
{
    /// <summary>
    /// Lớp hiển thị hướng dẫn, dựng bằng code trên canvas gốc (sortingOrder 30000, trên mọi popup):
    /// 4 tấm tối quanh "lỗ" khoét sáng (bấm xuyên qua lỗ được), vòng sáng nhấp nháy, mũi tên nhún chỉ vào,
    /// hộp thoại kem + hình người hướng dẫn, nút "Bỏ qua" (có hỏi lại).
    /// </summary>
    public class TutorialOverlay : MonoBehaviour
    {
        static readonly Color Brown = Hex("#4A2410"), NameColor = Hex("#FFF3DE"), NameOutline = Hex("#3B1D0E"),
                              HintColor = Hex("#9A5A35"), Glow = new Color(1f, 0.86f, 0.3f, 1f);
        // 07/12: người dùng thấy nền vẫn sáng → tối hơn theo ảnh mẫu (map chỉ còn thấy mờ phía sau)
        const float DimAlpha = 0.82f, TipDimAlpha = 0.78f, OpenDimAlpha = 0.62f; // khoá / mẹo / bước cho kéo map, đặt nhà
        static readonly Vector2 DialogSize = new Vector2(1000f, 290f);
        const int BodySize = 44, BodyMin = 32;
        // Theo ảnh mẫu (06/12): nhân vật rất to, đỉnh đầu ở 80% chiều cao màn hình, nửa dưới bị mép màn cắt;
        // hộp thoại có tâm ở 74% chiều cao, mép chạm cạnh đầu (đầu chiếm ~29%..66% bề ngang ảnh).
        const float GuideHeight = 1350f, HeadTop = 0.80f, DialogCenter = 0.74f, HeadSideGap = 0.27f, GuideEdgeGap = 0f;
        const float Margin = 22f;
        static readonly Color DimGrey = new Color(0.02f, 0.02f, 0.04f, 1f);

        RectTransform root;
        Image[] dims = new Image[4];
        Image catcher;          // chạm bất kỳ đâu (bước "chạm để tiếp" / mẹo)
        RectTransform ring, arrow, dialog, guide, nameTag, skipBtn, continueBtn;
        Text body, hint, nameText, continueText;
        Image guideImg;
        GameObject confirmRoot;
        Font font;
        Canvas rootCanvas;

        public Action Tapped, SkipConfirmed;
        public bool Visible => root != null && root.gameObject.activeSelf;
        public bool ConfirmOpen => confirmRoot != null;
        /// <summary>Chỗ cần chỉ không tìm thấy quá lâu: bỏ khoá + bỏ tối để người chơi không bị kẹt.</summary>
        [System.NonSerialized] public bool ForceOpen;

        // trạng thái hiển thị hiện tại
        bool block, tapAnywhere, wantTop;
        float dimAlpha;
        RectTransform target;
        Rect? manualHole;

        public void Build(Canvas canvas, Font f, Sprite guideSprite, string guideName, Sprite pointer)
        {
            rootCanvas = canvas.rootCanvas;
            font = f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("TutorialOverlay", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            root = (RectTransform)go.transform;
            root.SetParent(rootCanvas.transform, false);
            Stretch(root);
            var cv = go.GetComponent<Canvas>();
            cv.overrideSorting = true; cv.sortingOrder = 30000;

            for (int i = 0; i < 4; i++)
            {
                dims[i] = NewImage(root, "Dim" + i, null);
                dims[i].color = new Color(0f, 0f, 0f, DimAlpha);
                var rt = dims[i].rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
            }

            ring = NewImage(root, "Ring", UI.ProceduralSprites.SoftGlow).rectTransform;
            ring.GetComponent<Image>().color = Glow;
            ring.GetComponent<Image>().raycastTarget = false;

            catcher = NewImage(root, "TapCatcher", null);
            catcher.color = new Color(0f, 0f, 0f, 0f);
            Stretch(catcher.rectTransform);
            var cb = catcher.gameObject.AddComponent<Button>();
            cb.transition = Selectable.Transition.None;
            cb.onClick.AddListener(() => Tapped?.Invoke());

            var arrowImg = NewImage(root, "Arrow", pointer != null ? pointer : ArrowSprite());
            arrowImg.raycastTarget = false;
            arrowImg.preserveAspect = true;
            arrow = arrowImg.rectTransform;
            arrow.sizeDelta = new Vector2(96f, 120f);
            arrow.pivot = new Vector2(0.5f, 0f); // đầu mũi tên ở đáy ảnh

            // Hộp thoại
            var dlg = NewImage(root, "Dialog", Resources.Load<Sprite>("Settings/set_row"));
            dlg.raycastTarget = true; // chạm vào hộp thoại không xuyên xuống map
            dialog = dlg.rectTransform;
            dialog.anchorMin = dialog.anchorMax = new Vector2(0.5f, 0f);
            dialog.sizeDelta = DialogSize;
            var dlgBtn = dlg.gameObject.AddComponent<Button>();
            dlgBtn.transition = Selectable.Transition.None;
            dlgBtn.onClick.AddListener(() => { if (tapAnywhere) Tapped?.Invoke(); });

            body = Label(dialog, "", BodySize, Brown, TextAnchor.MiddleCenter);
            body.rectTransform.anchorMin = Vector2.zero; body.rectTransform.anchorMax = Vector2.one;
            body.rectTransform.offsetMin = new Vector2(50f, 58f); body.rectTransform.offsetMax = new Vector2(-50f, -40f);
            body.horizontalOverflow = HorizontalWrapMode.Wrap; body.verticalOverflow = VerticalWrapMode.Truncate;
            body.resizeTextForBestFit = true; body.resizeTextMaxSize = BodySize; body.resizeTextMinSize = BodyMin;
            body.lineSpacing = 0.9f;

            hint = Label(dialog, "Chạm để tiếp tục", UI.UiFont.Caption, HintColor, TextAnchor.LowerRight);
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = new Vector2(1f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(-40f, 12f);
            hint.rectTransform.sizeDelta = new Vector2(420f, 40f);

            // Nút xanh "Tiếp tục" vắt góc dưới-trái hộp thoại (như nút giá trong shop)
            var cimg = NewImage(dialog, "Continue", Resources.Load<Sprite>("Tutorial/btn_green"));
            cimg.type = Image.Type.Sliced;
            continueBtn = cimg.rectTransform;
            continueBtn.anchorMin = continueBtn.anchorMax = Vector2.zero;
            continueBtn.pivot = new Vector2(0f, 0.5f);
            continueBtn.anchoredPosition = new Vector2(46f, 0f);
            continueBtn.sizeDelta = new Vector2(300f, 96f);
            continueText = Label(continueBtn, "Tiếp tục", UI.UiFont.Button, Color.white, TextAnchor.MiddleCenter);
            Stretch(continueText.rectTransform);
            var co = continueText.gameObject.AddComponent<Outline>(); co.effectColor = Hex("#2F5A12"); co.effectDistance = new Vector2(2f, -2f);
            cimg.gameObject.AddComponent<Button>().onClick.AddListener(() => Tapped?.Invoke());
            cimg.gameObject.AddComponent<UI.ButtonBounce>();

            // Người hướng dẫn: đứng bên trái hộp thoại
            guideImg = NewImage(root, "Guide", guideSprite);
            guideImg.raycastTarget = false;
            guideImg.preserveAspect = true;
            guide = guideImg.rectTransform;
            guide.anchorMin = guide.anchorMax = new Vector2(0.5f, 0f);
            guide.pivot = new Vector2(0.5f, 0f);
            float aspect = guideSprite != null ? guideSprite.rect.width / guideSprite.rect.height : 0.5f;
            guide.sizeDelta = new Vector2(GuideHeight * aspect, GuideHeight);
            guideImg.enabled = guideSprite != null;

            nameTag = NewImage(root, "NameTag", Resources.Load<Sprite>("Tutorial/btn_blue")).rectTransform;
            nameTag.GetComponent<Image>().type = Image.Type.Sliced;
            nameTag.GetComponent<Image>().raycastTarget = false;
            nameTag.anchorMin = nameTag.anchorMax = new Vector2(0.5f, 0f);
            nameTag.sizeDelta = new Vector2(330f, 86f);
            nameText = Label(nameTag, guideName, 38, NameColor, TextAnchor.MiddleCenter);
            Stretch(nameText.rectTransform);
            var o = nameText.gameObject.AddComponent<Outline>(); o.effectColor = NameOutline; o.effectDistance = new Vector2(2f, -2f);

            // Nút Bỏ qua (góc trên phải, dưới bánh răng)
            var skip = NewImage(root, "Skip", Resources.Load<Sprite>("Tutorial/btn_blue"));
            skip.type = Image.Type.Sliced;
            skipBtn = skip.rectTransform;
            skipBtn.anchorMin = skipBtn.anchorMax = skipBtn.pivot = new Vector2(1f, 1f);
            skipBtn.anchoredPosition = new Vector2(-40f, -170f);
            skipBtn.sizeDelta = new Vector2(250f, 84f);
            var st = Label(skipBtn, "Bỏ qua", 38, NameColor, TextAnchor.MiddleCenter);
            Stretch(st.rectTransform);
            var so = st.gameObject.AddComponent<Outline>(); so.effectColor = NameOutline; so.effectDistance = new Vector2(2f, -2f);
            skip.gameObject.AddComponent<Button>().onClick.AddListener(AskSkip);
            skip.gameObject.AddComponent<UI.ButtonBounce>();

            Hide();
        }

        // ------------------------------------------------------------------

        /// <summary>Hiện 1 bước / mẹo. target null = không khoét lỗ.</summary>
        public void Show(string text, bool blockInput, bool tapToContinue, bool top, bool isTip, bool showSkip, bool noDim = false)
        {
            root.gameObject.SetActive(true);
            body.text = text;
            block = blockInput || tapToContinue;
            tapAnywhere = tapToContinue;
            wantTop = top;
            dimAlpha = isTip ? TipDimAlpha : (blockInput || tapToContinue ? DimAlpha : OpenDimAlpha); // có người hướng dẫn là có lớp xám
            if (noDim) dimAlpha = 0f;
            hint.gameObject.SetActive(false);
            continueBtn.gameObject.SetActive(tapToContinue);
            continueText.text = isTip ? "Đã hiểu" : "Tiếp tục";
            catcher.gameObject.SetActive(tapToContinue);
            skipBtn.gameObject.SetActive(showSkip);
            Refresh();
        }

        public void SetTarget(RectTransform t) { target = t; manualHole = null; }

        /// <summary>
        /// Sau Show: chạm ra ngoài hộp thoại thì xuyên xuống map (zoom / kéo bản đồ vẫn được) — chỉ nút Tiếp tục đóng.
        /// Dùng cho hướng dẫn Giúp dân làng (người dùng 08/12: đang hiện hướng dẫn vẫn phải di chuyển được map để tìm chỗ).
        /// </summary>
        public void LetMapThrough()
        {
            block = false;
            tapAnywhere = false;
            if (catcher != null) catcher.gameObject.SetActive(false);
            Refresh();
        }

        /// <summary>Khoét lỗ theo khung trên màn hình (pixel) — vd. công trình trên map (Giúp dân làng, 07/12). null = bỏ lỗ.</summary>
        public void SetScreenHole(Rect? screen)
        {
            target = null;
            if (screen == null || root == null) { manualHole = null; return; }
            Camera mycam = rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            var s = screen.Value;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, s.min, mycam, out var a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, s.max, mycam, out var b);
            manualHole = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        public void Hide()
        {
            CloseConfirm();
            if (root != null) root.gameObject.SetActive(false);
            target = null;
        }

        /// <summary>Tạm ẩn (đang có popup khác như lên cấp) mà không quên bước.</summary>
        public void SetSuspended(bool on)
        {
            if (root == null) return;
            var g = root.GetComponent<CanvasGroup>();
            if (g == null) g = root.gameObject.AddComponent<CanvasGroup>();
            g.alpha = on ? 0f : 1f;
            g.blocksRaycasts = !on;
        }

        void LateUpdate() { if (Visible) Refresh(); }

        void Refresh()
        {
            var size = root.rect.size;
            Rect? hole = TargetRect();

            // Tấm tối: tối cả màn (không lỗ) hoặc 4 tấm quanh lỗ
            for (int i = 0; i < 4; i++)
            {
                bool open = ForceOpen && !tapAnywhere;
                dims[i].color = new Color(DimGrey.r, DimGrey.g, DimGrey.b, open ? 0f : dimAlpha);
                dims[i].raycastTarget = block && !open;
                dims[i].enabled = !open && (dimAlpha > 0.001f || block);
            }
            if (hole == null)
            {
                SetRect(dims[0].rectTransform, new Rect(-size.x, -size.y, size.x * 2f, size.y * 2f));
                for (int i = 1; i < 4; i++) SetRect(dims[i].rectTransform, Rect.zero);
            }
            else
            {
                var h = hole.Value;
                float big = Mathf.Max(size.x, size.y) * 2f;
                SetRect(dims[0].rectTransform, Rect.MinMaxRect(-big, h.yMax, big, big));     // trên
                SetRect(dims[1].rectTransform, Rect.MinMaxRect(-big, -big, big, h.yMin));    // dưới
                SetRect(dims[2].rectTransform, Rect.MinMaxRect(-big, h.yMin, h.xMin, h.yMax)); // trái
                SetRect(dims[3].rectTransform, Rect.MinMaxRect(h.xMax, h.yMin, big, h.yMax));  // phải
            }

            // Vòng sáng + mũi tên
            ring.gameObject.SetActive(hole != null);
            arrow.gameObject.SetActive(hole != null);
            float t = Time.unscaledTime;
            if (hole != null)
            {
                var h = hole.Value;
                ring.anchorMin = ring.anchorMax = new Vector2(0.5f, 0.5f);
                ring.anchoredPosition = h.center;
                ring.sizeDelta = h.size * 1.9f + Vector2.one * 60f;
                ring.GetComponent<Image>().color = new Color(Glow.r, Glow.g, Glow.b, 0.55f + 0.35f * Mathf.Sin(t * 5f));

                // mũi tên chỉ từ trên xuống; lỗ ở sát mép trên thì chỉ từ dưới lên
                bool fromBelow = h.yMax + 150f > size.y * 0.5f;
                float bob = 18f * Mathf.Abs(Mathf.Sin(t * 4f));
                arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 0.5f);
                arrow.localEulerAngles = new Vector3(0f, 0f, fromBelow ? 180f : 0f);
                arrow.anchoredPosition = fromBelow ? new Vector2(h.center.x, h.yMin - 6f - bob) : new Vector2(h.center.x, h.yMax + 6f + bob);
            }

            // Hộp thoại: thường ở trên (cạnh đầu nhân vật). 07/12: đang mở popup cửa sổ thì xuống ĐÁY màn hình
            // để không che tiêu đề / đầu popup. Che chỗ cần bấm thì lật trái; cả 2 phía đều che thì đổi trên/dưới.
            bool top = !PopupMode, left = false;
            if (hole != null)
            {
                var h = hole.Value;
                if (Overlaps(h, size, false, top))
                {
                    if (!Overlaps(h, size, true, top)) left = true;
                    else if (PopupMode) { top = true; left = Overlaps(h, size, false, true); }
                    else left = true;
                }
            }
            PlaceDialog(size, left, top);
        }

        /// <summary>Đang có popup dạng cửa sổ (cửa hàng, mua, tiến trình cấp...) mở: hộp thoại xuống đáy màn hình.</summary>
        [System.NonSerialized] public bool PopupMode;
        const float BottomDialogY = 235f;   // tâm hộp thoại khi ở đáy (chừa chỗ nút "Tiếp tục" vắt mép dưới)

        /// <summary>Độ cao (tính từ đáy màn hình) của đỉnh đầu nhân vật và tâm hộp thoại.</summary>
        void Layout(Vector2 size, bool top, out float headTopY, out float cy)
        {
            if (top) { headTopY = size.y * HeadTop; cy = size.y * DialogCenter; return; }
            cy = BottomDialogY;
            headTopY = cy + DialogSize.y * 0.5f + 90f; // chỉ ló đầu + vai ở góc màn hình
        }

        Rect? TargetRect()
        {
            if (manualHole != null) return manualHole;
            if (target == null || !target.gameObject.activeInHierarchy) return null;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var tc = target.GetComponentInParent<Canvas>();
            Camera tcam = tc != null && tc.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? tc.rootCanvas.worldCamera : null;
            Camera mycam = rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var c in corners)
            {
                var sp = RectTransformUtility.WorldToScreenPoint(tcam, c);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, mycam, out var lp);
                min = Vector2.Min(min, lp); max = Vector2.Max(max, lp);
            }
            var r = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            // nới lỗ một chút cho dễ bấm
            const float pad = 14f;
            r = Rect.MinMaxRect(r.xMin - pad, r.yMin - pad, r.xMax + pad, r.yMax + pad);
            var half = root.rect.size * 0.5f;
            if (r.xMax < -half.x || r.xMin > half.x || r.yMax < -half.y || r.yMin > half.y) return null; // ngoài màn hình
            return r;
        }

        /// <summary>Vị trí lỗ trên màn hình (cho manager kiểm tra có nằm trong màn không).</summary>
        public bool TargetOnScreen => TargetRect() != null;

        /// <summary>
        /// Bố cục theo ảnh mẫu người dùng gửi (06/12): người hướng dẫn rất to sát mép PHẢI, đỉnh đầu ở ~80% chiều cao màn hình,
        /// nửa dưới người bị mép màn hình cắt; hộp thoại bên trái đầu nhân vật (phía trên màn hình), nút xanh "Tiếp tục"
        /// vắt góc dưới-trái hộp thoại; tên "Trưởng thôn" vắt mép trên; nút Bỏ qua ngay dưới góc phải hộp thoại.
        /// Chỗ cần bấm bị nhân vật / hộp thoại che thì lật cả cụm sang mép TRÁI.
        /// </summary>
        void PlaceDialog(Vector2 size, bool left, bool top)
        {
            float gw = guide.sizeDelta.x;
            float sx = left ? 1f : -1f;                       // hướng từ mép màn hình vào trong
            var edge = new Vector2(left ? 0f : 1f, 0f);
            Layout(size, top, out float headTopY, out float cy);

            // nhân vật: phần dưới bị mép màn hình cắt, đỉnh đầu ở headTopY
            guide.anchorMin = guide.anchorMax = guide.pivot = edge;
            guide.anchoredPosition = new Vector2(sx * GuideEdgeGap, headTopY - GuideHeight);

            // hộp thoại: mép phía nhân vật chạm vào vùng đầu (đầu nằm giữa ảnh, khoảng trống 2 bên đầu cho hộp thoại đè lên)
            float inner = GuideEdgeGap + gw * (1f - HeadSideGap);
            dialog.anchorMin = dialog.anchorMax = edge;
            dialog.pivot = new Vector2(left ? 0f : 1f, 0.5f);
            dialog.anchoredPosition = new Vector2(sx * inner, cy);

            nameTag.anchorMin = nameTag.anchorMax = edge;
            nameTag.pivot = new Vector2(left ? 0f : 1f, 0f);
            nameTag.anchoredPosition = new Vector2(sx * (inner + 40f), cy + DialogSize.y * 0.5f - 26f); // vắt mép trên hộp thoại

            skipBtn.anchorMin = skipBtn.anchorMax = edge;
            if (top)
            {
                skipBtn.pivot = new Vector2(left ? 0f : 1f, 1f);
                skipBtn.anchoredPosition = new Vector2(sx * (inner + 10f), cy - DialogSize.y * 0.5f - 24f);   // dưới góc hộp thoại
            }
            else
            {
                // hộp thoại ở đáy: Bỏ qua lên trên, góc xa nhân vật (dưới thì hết chỗ)
                skipBtn.pivot = new Vector2(left ? 1f : 0f, 0f);
                skipBtn.anchoredPosition = new Vector2(sx * (inner + DialogSize.x - 10f), cy + DialogSize.y * 0.5f + 8f);
            }

            guide.SetAsLastSibling();
            dialog.SetAsLastSibling();  // hộp thoại đè lên vùng trống cạnh đầu nhân vật
            nameTag.SetAsLastSibling();
            skipBtn.SetAsLastSibling();
            if (confirmRoot != null) confirmRoot.transform.SetAsLastSibling();
        }

        /// <summary>Lỗ (chỗ cần bấm) có bị nhân vật hoặc hộp thoại ở phía này che không.</summary>
        bool Overlaps(Rect hole, Vector2 size, bool left, bool top)
        {
            float gw = guide.sizeDelta.x, hw = size.x * 0.5f, hh = size.y * 0.5f;
            float inner = GuideEdgeGap + gw * (1f - HeadSideGap);
            Layout(size, top, out float headTopY, out float cyB);
            float cy = cyB - hh;
            float below = top ? 110f : 60f, above = top ? 60f : 110f; // nút Bỏ qua / tên / nút Tiếp tục vắt ra ngoài hộp thoại
            Rect g, d;
            if (left)
            {
                g = Rect.MinMaxRect(-hw, -hh, -hw + GuideEdgeGap + gw, -hh + headTopY);
                d = Rect.MinMaxRect(-hw + inner, cy - DialogSize.y * 0.5f - below, -hw + inner + DialogSize.x, cy + DialogSize.y * 0.5f + above);
            }
            else
            {
                g = Rect.MinMaxRect(hw - GuideEdgeGap - gw, -hh, hw, -hh + headTopY);
                d = Rect.MinMaxRect(hw - inner - DialogSize.x, cy - DialogSize.y * 0.5f - below, hw - inner, cy + DialogSize.y * 0.5f + above);
            }
            // người hướng dẫn chỉ phần thân giữa ảnh là đặc (2 bên đầu trống): thu hẹp 15% mỗi bên
            g = Rect.MinMaxRect(g.xMin + gw * 0.15f, g.yMin, g.xMax - gw * 0.15f, g.yMax);
            return g.Overlaps(hole) || d.Overlaps(hole);
        }

        // ------------------------------------------------------------------ Bỏ qua

        void AskSkip()
        {
            if (confirmRoot != null) return;
            confirmRoot = new GameObject("SkipConfirm", typeof(RectTransform));
            var rt = (RectTransform)confirmRoot.transform;
            rt.SetParent(root, false);
            Stretch(rt);
            var dim = NewImage(rt, "Dim", null);
            Stretch(dim.rectTransform);
            dim.rectTransform.offsetMin = new Vector2(-1000f, -1000f); dim.rectTransform.offsetMax = new Vector2(1000f, 1000f);
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            var win = NewImage(rt, "Window", Resources.Load<Sprite>("Settings/set_row")).rectTransform;
            win.sizeDelta = new Vector2(1000f, 330f);
            var q = Label(win, "Bỏ qua hướng dẫn?\nBạn sẽ không nhận quà hoàn thành. Có thể xem lại trong Cài đặt.", UI.UiFont.Body, Brown, TextAnchor.MiddleCenter);
            q.rectTransform.sizeDelta = new Vector2(900f, 170f);
            q.rectTransform.anchoredPosition = new Vector2(0f, 55f);
            q.horizontalOverflow = HorizontalWrapMode.Wrap;
            Button(win, "Bỏ qua", new Vector2(-210f, -95f), Resources.Load<Sprite>("Tutorial/btn_blue"), () => { CloseConfirm(); SkipConfirmed?.Invoke(); });
            Button(win, "Học tiếp", new Vector2(210f, -95f), Resources.Load<Sprite>("Tutorial/btn_green"), CloseConfirm);
            confirmRoot.transform.SetAsLastSibling();
        }

        void CloseConfirm()
        {
            if (confirmRoot != null) Destroy(confirmRoot);
            confirmRoot = null;
        }

        void Button(RectTransform parent, string text, Vector2 pos, Sprite s, Action onClick)
        {
            var img = NewImage(parent, text, s);
            img.type = Image.Type.Sliced;
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = new Vector2(340f, 96f);
            var l = Label(img.rectTransform, text, UI.UiFont.Button, NameColor, TextAnchor.MiddleCenter);
            Stretch(l.rectTransform);
            var o = l.gameObject.AddComponent<Outline>(); o.effectColor = NameOutline; o.effectDistance = new Vector2(2f, -2f);
            img.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick());
            img.gameObject.AddComponent<UI.ButtonBounce>();
        }

        // ------------------------------------------------------------------ tiện ích

        static void SetRect(RectTransform rt, Rect r)
        {
            rt.anchoredPosition = r.center;
            rt.sizeDelta = r.size;
        }

        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        static Image NewImage(RectTransform parent, string name, Sprite s)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = s;
            return img;
        }

        Text Label(RectTransform parent, string text, int size, Color color, TextAnchor align)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Sprite arrowSprite;

        /// <summary>Mũi tên vàng viền nâu chỉ xuống (tạm, khi chưa có hình bàn tay).</summary>
        static Sprite ArrowSprite()
        {
            if (arrowSprite != null) return arrowSprite;
            const int W = 96, H = 120;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "TutorialArrow" };
            var fill = new Color(1f, 0.84f, 0.25f, 1f);
            var edge = new Color(0.29f, 0.14f, 0.06f, 1f);
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    px[y * W + x] = InArrow(fx, fy, W, 7f) ? fill : InArrow(fx, fy, W, 0f) ? edge : new Color(0, 0, 0, 0);
                }
            tex.SetPixels(px);
            tex.Apply();
            arrowSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 100f);
            return arrowSprite;
        }

        /// <summary>Điểm (x, y) có nằm trong mũi tên co vào "inset" px không: đầu tam giác ở đáy (đỉnh y = 0), thân ở trên.</summary>
        static bool InArrow(float x, float y, int w, float inset)
        {
            float dx = Mathf.Abs(x - w * 0.5f);
            const float headH = 58f, stemHalf = 20f, top = 118f;
            // đầu: tam giác đỉnh (giữa, 0), cạnh dốc rộng tới w/2 ở y = headH; co theo pháp tuyến ~ inset * 1.25
            if (y <= headH - inset * 0.5f && y >= inset * 1.25f)
                if (dx <= (y - inset * 1.25f) / headH * (w * 0.5f)) return true;
            // thân
            return y > headH - inset * 0.5f - 1f && y <= top - inset && dx <= stemHalf - inset;
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    }
}
