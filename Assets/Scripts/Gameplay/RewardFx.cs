using System;
using System.Collections;
using System.Collections.Generic;
using LangCo.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Hiệu ứng "vật phẩm bay về đích" dùng chung:
    /// - Nhận thưởng trong popup: tiền đồng / nén vàng bay vào ô tiền trên HUD (Play).
    /// - Thu lợi nhuận công trình: xu bay từ công trình vào ô xu, sao bay vào ngôi sao level (FromWorld).
    /// - Nhiệm vụ hằng ngày: xẻng bay xuống thanh xẻng (Icon).
    /// Ô đích được nâng lên trên lớp tối của popup trong lúc bay; bộ đếm giữ số cũ rồi đếm dần lên khi
    /// vật phẩm chạm vào, ô đích nảy nhẹ mỗi lần có vật phẩm về. Gọi SAU khi đã cộng thật.
    /// </summary>
    public static class RewardFx
    {
        const int SortFx = 4300, SortLift = 4250;

        // Phần chưa "về tới" của mỗi bộ đếm (nhiều đợt bay cùng lúc vẫn đếm đúng)
        static readonly Dictionary<Text, long> pending = new Dictionary<Text, long>();
        static readonly Dictionary<Transform, int> lifted = new Dictionary<Transform, int>();

        class Spec
        {
            public Canvas root;
            public Vector3 src;
            public Sprite sprite;
            public Vector2 size;
            public Transform group;      // ô đích (nâng lên + nảy)
            public Vector3 dst;
            public Text counter;         // có thể null
            public Func<long> actual;    // giá trị thật hiện tại của bộ đếm
            public long gain;
            public string plusText;      // null = không hiện chữ "+..."
            public Color plusColor;
            public int count;
            public float delay;
            public Action onDone;
        }

        // =====================================================================
        // API
        // =====================================================================

        /// <summary>Nhận thưởng trong popup: xu + vàng (nếu có) bay vào ô tiền trên HUD, kèm âm thanh.</summary>
        public static void Play(GameHud hud, Transform from, long coin, long gold)
        {
            if (hud == null || (coin <= 0 && gold <= 0)) return;
            AudioManager.PlayReward(); // nhận thưởng nhiệm vụ / thành tích / tiến trình: tiếng nhận thưởng (07/12)
            var root = Root(hud);
            Vector3 src = from != null ? from.position : root.transform.position;
            if (coin > 0) Run(hud, CurrencySpec(hud, root, src, true, coin, true, 0f));
            if (gold > 0) Run(hud, CurrencySpec(hud, root, src, false, gold, true, coin > 0 ? 0.15f : 0f));
        }

        /// <summary>Thu lợi nhuận: xu bay từ công trình (toạ độ thế giới) vào ô xu; sao XP bay vào ngôi sao level.</summary>
        public static void FromWorld(GameHud hud, Vector3 worldPos, long coin, int xp)
        {
            if (hud == null) return;
            var root = Root(hud);
            if (!WorldToCanvas(root, worldPos, out var src)) return;
            if (coin > 0) Run(hud, CurrencySpec(hud, root, src, true, coin, false, 0f));
            if (xp > 0 && hud.levelButton != null)
            {
                var star = hud.levelButton.transform;
                Run(hud, new Spec
                {
                    root = root, src = src, sprite = Resources.Load<Sprite>("Level/lv_star"), size = new Vector2(58f, 56f),
                    group = star, dst = star.position, gain = xp, count = Mathf.Clamp(2 + xp / 20, 3, 6), delay = 0.2f,
                    plusText = null, // chỉ sao bay, không hiện chữ "+… XP"
                });
            }
        }

        /// <summary>Vật phẩm bất kỳ (vd xẻng) bay từ <paramref name="from"/> tới <paramref name="to"/>; xong gọi onDone.</summary>
        public static void Icon(MonoBehaviour host, Sprite sprite, Vector2 size, Transform from, Transform to, int count, string plusText, Action onDone)
        {
            if (host == null || from == null || to == null) { onDone?.Invoke(); return; }
            var canvas = host.GetComponentInParent<Canvas>();
            if (canvas == null) { onDone?.Invoke(); return; }
            AudioManager.PlayReward(); // nhận xẻng / vật phẩm thưởng: tiếng nhận thưởng (07/12)
            Run(host, new Spec
            {
                root = canvas.rootCanvas, src = from.position, sprite = sprite, size = size,
                group = to, dst = to.position, count = count, plusText = plusText,
                plusColor = new Color32(0xFF, 0xF3, 0xCF, 0xFF), onDone = onDone,
            });
        }

        /// <summary>Như Icon nhưng bay từ 1 điểm (toạ độ thế giới của UI) — dùng khi khung nguồn sắp đóng (popup cảm ơn Giúp dân).</summary>
        public static void IconFrom(MonoBehaviour host, Sprite sprite, Vector2 size, Vector3 fromPos, Transform to, int count, string plusText, Action onDone)
        {
            if (host == null || to == null) { onDone?.Invoke(); return; }
            var canvas = host.GetComponentInParent<Canvas>();
            if (canvas == null) { onDone?.Invoke(); return; }
            Run(host, new Spec
            {
                root = canvas.rootCanvas, src = fromPos, sprite = sprite, size = size,
                group = to, dst = to.position, count = count, plusText = plusText,
                plusColor = new Color32(0xFF, 0xF3, 0xCF, 0xFF), onDone = onDone,
            });
        }

        // =====================================================================
        // Nội bộ
        // =====================================================================

        static Canvas Root(GameHud hud)
        {
            var c = hud.GetComponentInParent<Canvas>();
            return c != null ? c.rootCanvas : UnityEngine.Object.FindFirstObjectByType<Canvas>().rootCanvas;
        }

        static void Run(MonoBehaviour host, Spec s)
        {
            if (host == null || !host.isActiveAndEnabled) { s.onDone?.Invoke(); return; }
            host.StartCoroutine(Fly(s));
        }

        static Spec CurrencySpec(GameHud hud, Canvas root, Vector3 src, bool isCoin, long gain, bool showPlus, float delay)
        {
            var counter = isCoin ? hud.coinText : hud.goldText;
            // Đi lên từ chữ số tới nhóm đầu tiên có con "Icon" (Coin/Gold: Bar, Value, Icon, Plus).
            // Không thấy thì chỉ dùng chính chữ số — không động vào khung HUD bên ngoài.
            Transform group = counter != null ? counter.transform : null, icon = null;
            for (var p = group; p != null && p != root.transform; p = p.parent)
            {
                var ic = p.Find("Icon");
                if (ic != null) { group = p; icon = ic; break; }
            }
            int digits = (int)Math.Log10(Math.Max(10, gain));
            return new Spec
            {
                root = root, src = src,
                sprite = Resources.Load<Sprite>(isCoin ? "Level/up_coin" : "Level/lv_gold"),
                size = isCoin ? new Vector2(64f, 68f) : new Vector2(84f, 59f),
                group = group, dst = icon != null ? icon.position : group != null ? group.position : src + Vector3.up * 300f,
                counter = counter, actual = isCoin ? (Func<long>)(() => hud.coins) : () => hud.gold, gain = gain,
                plusText = showPlus ? "+" + ShopFormat.Number(gain) : null,
                plusColor = isCoin ? new Color32(0xFF, 0xE2, 0x7A, 0xFF) : new Color32(0xFF, 0xF3, 0xCF, 0xFF),
                count = showPlus ? Mathf.Clamp(4 + digits, 6, 12) : Mathf.Clamp(digits + 1, 3, 6),
                delay = delay,
            };
        }

        static bool WorldToCanvas(Canvas root, Vector3 world, out Vector3 result)
        {
            result = Vector3.zero;
            var cam = Camera.main;
            if (cam == null) return false;
            Vector3 screen = cam.WorldToScreenPoint(world);
            var uiCam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            return RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)root.transform, screen, uiCam, out result);
        }

        static void Lift(Transform t)
        {
            if (t == null) return;
            lifted.TryGetValue(t, out int n);
            if (n == 0 && t.GetComponent<Canvas>() == null)
            {
                var c = t.gameObject.AddComponent<Canvas>();
                c.overrideSorting = true; c.sortingOrder = SortLift;
                t.gameObject.AddComponent<GraphicRaycaster>(); // nút "+" / nút level vẫn bấm được
                lifted[t] = 1;
            }
            else if (n > 0) lifted[t] = n + 1;
        }

        static void Unlift(Transform t)
        {
            if (t == null || !lifted.TryGetValue(t, out int n)) return;
            if (n > 1) { lifted[t] = n - 1; return; }
            lifted.Remove(t);
            var gr = t.GetComponent<GraphicRaycaster>();
            if (gr != null) UnityEngine.Object.DestroyImmediate(gr);
            var c = t.GetComponent<Canvas>();
            if (c != null) UnityEngine.Object.Destroy(c);
        }

        static void ShowCounter(Spec s)
        {
            if (s.counter == null || s.actual == null) return;
            pending.TryGetValue(s.counter, out long p);
            s.counter.text = ShopFormat.Number(Math.Max(0, s.actual() - p));
        }

        static IEnumerator Fly(Spec s)
        {
            // giữ số cũ tới khi vật phẩm bay về
            if (s.counter != null) { pending.TryGetValue(s.counter, out long p0); pending[s.counter] = p0 + s.gain; ShowCounter(s); }
            long left = s.gain;
            if (s.delay > 0f) yield return new WaitForSecondsRealtime(s.delay);

            var fx = new GameObject("RewardFx", typeof(RectTransform), typeof(Canvas));
            var frt = (RectTransform)fx.transform;
            frt.SetParent(s.root.transform, false);
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
            var fcv = fx.GetComponent<Canvas>(); fcv.overrideSorting = true; fcv.sortingOrder = SortFx;
            Lift(s.group);

            float scale = s.root.transform.lossyScale.x;
            Text plus = null;
            if (!string.IsNullOrEmpty(s.plusText))
            {
                plus = NewText(frt, s.plusText, s.counter != null ? s.counter.font : null, s.plusColor);
                plus.transform.position = s.src;
            }

            int n = Mathf.Max(1, s.count);
            var items = new RectTransform[n];
            var spread = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("FlyItem", typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(frt, false);
                rt.sizeDelta = s.size;
                var img = go.GetComponent<Image>(); img.sprite = s.sprite; img.raycastTarget = false; img.preserveAspect = true;
                rt.position = s.src;
                rt.localScale = Vector3.zero;
                float a = (i + UnityEngine.Random.value * 0.6f) * Mathf.PI * 2f / n;
                float r = (45f + UnityEngine.Random.Range(0f, 50f)) * scale;
                spread[i] = s.src + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.8f, 0f);
                items[i] = rt;
            }

            const float burst = 0.28f, fly = 0.55f, stagger = 0.045f;
            float arrive0 = burst + fly;
            float total = burst + fly + stagger * (n - 1);
            float end = total + 0.3f;
            int landed = 0;
            for (float t = 0f; t < end && fx != null; t += Time.unscaledDeltaTime)
            {
                Vector3 dst = s.group != null ? DstOf(s) : s.dst; // đích có thể đang trượt (HUD slide-in)
                for (int i = 0; i < n; i++)
                {
                    var rt = items[i];
                    if (rt == null) continue;
                    if (t < burst)
                    {
                        float k = t / burst, e = 1f - (1f - k) * (1f - k);
                        rt.position = Vector3.Lerp(s.src, spread[i], e);
                        rt.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.1f, e);
                    }
                    else
                    {
                        float k = Mathf.Clamp01((t - burst - i * stagger) / fly);
                        float e = k * k * (3f - 2f * k) * 0.4f + k * k * 0.6f; // chậm lúc đầu, nhanh dần khi tới
                        var p = Vector3.Lerp(spread[i], dst, e);
                        p.x += Mathf.Sin(k * Mathf.PI) * 60f * scale * (i % 2 == 0 ? 1f : -1f); // cong nhẹ
                        rt.position = p;
                        rt.localScale = Vector3.one * Mathf.Lerp(1.1f, 0.55f, e);
                        if (k >= 1f) { UnityEngine.Object.Destroy(rt.gameObject); items[i] = null; landed++; }
                    }
                }

                if (plus != null)
                {
                    plus.transform.position = s.src + new Vector3(0f, 110f * scale * Mathf.Clamp01(t / 0.9f), 0f);
                    var pc = plus.color; pc.a = Mathf.Clamp01((end - t) / 0.5f); plus.color = pc;
                }

                // số đếm dần lên trong lúc vật phẩm chạm vào
                if (s.counter != null)
                {
                    float k = Mathf.Clamp01((t - arrive0) / Mathf.Max(0.01f, total - arrive0));
                    long nowLeft = s.gain - (long)Math.Round(s.gain * (double)k);
                    if (nowLeft != left) { pending[s.counter] -= left - nowLeft; left = nowLeft; }
                    ShowCounter(s);
                }
                if (s.group != null)
                {
                    float since = t - (arrive0 + (landed > 0 ? (landed - 1) * stagger : 0f));
                    float bump = landed > 0 && since < 0.12f ? Mathf.Sin(Mathf.Clamp01(since / 0.12f) * Mathf.PI) * 0.12f : 0f;
                    s.group.localScale = Vector3.one * (1f + bump);
                }
                yield return null;
            }

            if (s.counter != null && left != 0)
            {
                pending[s.counter] -= left;
                if (pending[s.counter] <= 0) pending.Remove(s.counter);
                ShowCounter(s);
            }
            else if (s.counter != null && pending.TryGetValue(s.counter, out long pr) && pr <= 0) pending.Remove(s.counter);
            if (s.group != null) s.group.localScale = Vector3.one;
            Unlift(s.group);
            if (fx != null) UnityEngine.Object.Destroy(fx);
            s.onDone?.Invoke();
        }

        static Vector3 DstOf(Spec s)
        {
            var icon = s.group.Find("Icon");
            return icon != null && s.counter != null ? icon.position : s.group.position;
        }

        static Text NewText(RectTransform parent, string str, Font font, Color color)
        {
            var go = new GameObject("Plus", typeof(RectTransform), typeof(Text), typeof(Outline));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(420f, 70f);
            var t = go.GetComponent<Text>();
            t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = str; t.fontSize = 50; t.color = color; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = go.GetComponent<Outline>(); o.effectColor = new Color32(0x4A, 0x24, 0x10, 0xFF); o.effectDistance = new Vector2(4f, -4f);
            return t;
        }
    }
}
