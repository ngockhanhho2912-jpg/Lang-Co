using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>
    /// Màn "nhận công trình thưởng": lớp tối trong suốt phủ màn hình, công trình bay từ ô thưởng ra giữa màn hình,
    /// phía sau có hào quang vàng (tia sáng + quầng sáng). Chạm để tiếp tục → gọi onDone (đặt công trình lên map).
    /// Dựng hoàn toàn bằng code, không cần prefab.
    /// </summary>
    public class RewardReveal : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.82f, 0.3f, 1f);
        const float DimAlpha = 0.72f;

        RectTransform root, art, rays, glow;
        Image dim, raysImg, glowImg, artImg;
        Text title, hint;
        CanvasGroup group;
        Action onDone;
        bool canClose, closing;

        /// <param name="from">Ô ảnh công trình trong popup (điểm bắt đầu bay). Null = bay từ giữa.</param>
        public static RewardReveal Show(Canvas canvas, Sprite sprite, string name, Font font, RectTransform from, Action onDone)
        {
            if (canvas == null) { onDone?.Invoke(); return null; }
            canvas = canvas.rootCanvas;
            AudioManager.PlayReward(); // nhận công trình thưởng: tiếng nhận thưởng (07/12)
            var go = new GameObject("RewardReveal", typeof(RectTransform), typeof(CanvasGroup));
            var r = go.AddComponent<RewardReveal>();
            r.Build((RectTransform)canvas.transform, sprite, name, font);
            r.onDone = onDone;
            r.StartCoroutine(r.Play(from));
            return r;
        }

        void Build(RectTransform canvasRt, Sprite sprite, string name, Font font)
        {
            root = (RectTransform)transform;
            root.SetParent(canvasRt, false);
            root.SetAsLastSibling();
            Stretch(root);
            group = GetComponent<CanvasGroup>();
            var cv = gameObject.AddComponent<Canvas>();           // luôn nằm trên mọi lớp HUD/popup
            cv.overrideSorting = true;
            cv.sortingOrder = 5000;
            gameObject.AddComponent<GraphicRaycaster>();

            float h = canvasRt.rect.height;

            dim = NewImage("Dim", root, null, new Color(0f, 0f, 0f, 0f));
            Stretch(dim.rectTransform);
            var btn = dim.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { if (canClose) StartCoroutine(Close()); });

            glowImg = NewImage("Glow", root, ProceduralSprites.SoftGlow, new Color(Gold.r, Gold.g, Gold.b, 0f));
            glow = glowImg.rectTransform; glow.sizeDelta = Vector2.one * h * 0.95f;
            glowImg.raycastTarget = false;

            raysImg = NewImage("Rays", root, RaysSprite, new Color(Gold.r, Gold.g, Gold.b, 0f));
            rays = raysImg.rectTransform; rays.sizeDelta = Vector2.one * h * 1.25f;
            raysImg.raycastTarget = false;

            artImg = NewImage("Art", root, sprite, Color.white);
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;
            art = artImg.rectTransform; art.sizeDelta = Vector2.one * h * 0.46f;

            title = NewText("Title", root, font, $"Nhận được {name}!", Mathf.RoundToInt(h * 0.065f), Gold);
            title.rectTransform.anchoredPosition = new Vector2(0f, h * 0.33f);
            hint = NewText("Hint", root, font, "Chạm để đặt vào làng", Mathf.RoundToInt(h * 0.04f), Color.white);
            hint.rectTransform.anchoredPosition = new Vector2(0f, -h * 0.34f);
        }

        IEnumerator Play(RectTransform from)
        {
            Vector3 end = root.position;
            Vector3 start = from != null ? from.position : end;
            float startScale = from != null && art.sizeDelta.x > 0f
                ? Mathf.Clamp(Mathf.Max(from.rect.width, from.rect.height) / art.sizeDelta.x, 0.05f, 1f) : 0.2f;
            art.position = start; art.localScale = Vector3.one * startScale;
            rays.localScale = glow.localScale = Vector3.zero;
            SetAlpha(title, 0f); SetAlpha(hint, 0f);

            for (float t = 0f; t < 1.1f; t += Time.unscaledDeltaTime)
            {
                dim.color = new Color(0f, 0f, 0f, DimAlpha * Mathf.Clamp01(t / 0.25f));

                float fly = Mathf.Clamp01(t / 0.6f);
                art.position = Vector3.LerpUnclamped(start, end, EaseOutCubic(fly));
                art.localScale = Vector3.one * Mathf.LerpUnclamped(startScale, 1f, EaseOutBack(fly));

                float g = Mathf.Clamp01((t - 0.3f) / 0.5f);
                rays.localScale = glow.localScale = Vector3.one * EaseOutBack(g);
                raysImg.color = new Color(Gold.r, Gold.g, Gold.b, 0.85f * g);
                glowImg.color = new Color(Gold.r, Gold.g, Gold.b, 0.9f * g);

                float tx = Mathf.Clamp01((t - 0.6f) / 0.35f);
                SetAlpha(title, tx); SetAlpha(hint, tx * 0.85f);
                title.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1f, EaseOutBack(tx));
                yield return null;
            }
            art.position = end; art.localScale = Vector3.one;
            canClose = true;
        }

        [Tooltip("Tốc độ xoay hào quang (độ / giây) — người chơi yêu cầu cho xoay 02/12")]
        public float raysSpinSpeed = 30f;

        void Update()
        {
            // Hào quang xoay chậm liên tục (cả lúc đang bay vào lẫn lúc chờ chạm)
            if (rays != null) rays.localEulerAngles = new Vector3(0f, 0f, rays.localEulerAngles.z - raysSpinSpeed * Time.unscaledDeltaTime);
        }

        IEnumerator Close()
        {
            if (closing) yield break;
            closing = true;
            for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime)
            {
                group.alpha = 1f - t / 0.25f;
                yield return null;
            }
            var cb = onDone;
            Destroy(gameObject);
            cb?.Invoke();
        }

        // ---------- dựng UI ----------

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static Image NewImage(string name, Transform parent, Sprite s, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = s; img.color = c;
            return img;
        }

        static Text NewText(string name, Transform parent, Font font, string s, int size, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = s; t.fontSize = size; t.color = c;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.35f, 0.18f, 0.05f, 0.9f);
            o.effectDistance = new Vector2(2f, -2f);
            ((RectTransform)go.transform).sizeDelta = new Vector2(1600f, size * 1.5f);
            return t;
        }

        static void SetAlpha(Graphic g, float a) { var c = g.color; c.a = a; g.color = c; }

        static float EaseOutCubic(float x) => 1f - Mathf.Pow(1f - x, 3f);
        static float EaseOutBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); }

        // ---------- tia hào quang (tạo bằng code) ----------

        static Sprite raysSprite;
        static Sprite RaysSprite
        {
            get
            {
                if (raysSprite != null) return raysSprite;
                const int size = 512, count = 16;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "RewardRays", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                float c = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c, dy = y - c, d = Mathf.Sqrt(dx * dx + dy * dy) / c;
                    if (d >= 1f) { px[y * size + x] = new Color32(255, 255, 255, 0); continue; }
                    float ang = Mathf.Atan2(dy, dx);
                    float ray = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang * count * 0.5f)), 6f);   // 16 tia nhọn
                    float fade = Mathf.Pow(1f - d, 1.4f);                                        // mờ dần ra ngoài
                    float core = Mathf.Pow(Mathf.Clamp01(1f - d / 0.35f), 2f) * 0.6f;           // sáng ở giữa
                    float a = Mathf.Clamp01(ray * fade + core);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return raysSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }
}
