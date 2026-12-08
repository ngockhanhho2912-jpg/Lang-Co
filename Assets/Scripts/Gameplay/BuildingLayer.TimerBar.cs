using System;
using LangCo.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>
    /// Thanh đếm ngược màu xanh trong khung thời gian (chốt 02/12):
    /// - Phần xanh lá nằm trong ruột nâu của khung, VƠI DẦN từ phải sang trái (đầy lúc bắt đầu, hết lúc xong).
    /// - Chữ thời gian giữ nguyên, nằm trên; khung vẫn co giãn theo chữ.
    /// - Áp dụng: xây mới, nâng cấp, và Ruộng (đếm ngược tới lúc lúa chín; khung này không bấm được).
    /// </summary>
    public partial class BuildingLayer
    {
        [Header("Thanh đếm ngược")]
        [Tooltip("Màu phần xanh trong khung thời gian")]
        public Color timerFillColor = new Color32(0x5D, 0xB8, 0x3A, 0xFF);

        // Ruột nâu của ảnh khung timer_pill (772×324): cách mép trái/phải/trên 26 px, dưới 50 px (đáy viền dày + bóng)
        const float PillSpriteH = 324f, PillInsetSide = 26f, PillInsetTop = 26f, PillInsetBottom = 50f;
        static Sprite fillCapsule;

        /// <summary>Thêm lớp xanh (nằm dưới chữ) vào một khung thời gian.</summary>
        RectTransform AddTimerFill(RectTransform timer)
        {
            var go = new GameObject("GreenFill", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.GetComponent<LayoutElement>().ignoreLayout = true; // không chen vào hàng chữ của khung
            var rt = (RectTransform)go.transform;
            rt.SetParent(timer, false);
            rt.SetAsFirstSibling();                               // vẽ trước chữ
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            var img = go.GetComponent<Image>();
            img.sprite = FillCapsule();
            img.type = Image.Type.Sliced;
            img.color = timerFillColor;
            img.raycastTarget = false;
            return rt;
        }

        /// <summary>Phần xanh còn lại = <paramref name="remaining"/> (0..1), bám mép trái, mép phải lùi dần.</summary>
        static void SetTimerFill(RectTransform timer, RectTransform fill, float remaining)
        {
            if (timer == null || fill == null) return;
            float h = timer.rect.height, w = timer.rect.width;
            float k = h / PillSpriteH;
            float side = PillInsetSide * k, top = PillInsetTop * k, bottom = PillInsetBottom * k;
            float innerW = Mathf.Max(0f, w - 2f * side), innerH = Mathf.Max(1f, h - top - bottom);
            remaining = Mathf.Clamp01(remaining);
            fill.offsetMin = new Vector2(side, bottom);
            fill.offsetMax = new Vector2(side + innerW * remaining, -top);
            fill.GetComponent<Image>().pixelsPerUnitMultiplier = 64f / innerH; // 2 đầu bo tròn hết chiều cao
            bool on = remaining > 0.001f;
            if (fill.gameObject.activeSelf != on) fill.gameObject.SetActive(on);
        }

        /// <summary>Tổng thời gian của lượt xây / nâng cấp đang chạy (giây).</summary>
        static double ConstructionTotal(Building b) =>
            b.upgradeTo > 0 ? ShopRules.UpgradeSeconds(b.item.Level(b.upgradeTo).cost) : b.item.buildSeconds;

        // ---------- Ruộng: khung đếm ngược tới lúc lúa chín ----------

        void UpdateGrowthTimer(Building b)
        {
            bool show = b.built && !b.constructing && HasGrowth(b) && !b.harvestReady && b != ghost && timerTemplate != null
                        && b.stage < b.item.growthStages.Count - 1;
            if (!show) { DestroyGrowthTimer(b); return; }

            if (b.growthTimer == null)
            {
                b.growthTimer = Instantiate(timerTemplate, timerTemplate.parent);
                b.growthTimer.SetSiblingIndex(timerTemplate.GetSiblingIndex() + 1); // dưới HUD / shop / popup
                b.growthTimer.name = "GrowthTimer_" + b.item.id;
                b.growthTimer.gameObject.SetActive(true);
                var btn = b.growthTimer.GetComponent<Button>();
                if (btn != null) btn.enabled = false; // chỉ để xem, không tăng tốc lúa
                b.growthTimerText = b.growthTimer.GetComponentInChildren<Text>();
                b.growthFill = AddTimerFill(b.growthTimer);
            }

            int last = b.item.growthStages.Count - 1;
            double stageSec = Mathf.Max(1, b.item.growthStageSeconds);
            double left = Math.Max(0, (b.nextStageUtc - DateTime.UtcNow).TotalSeconds) + Math.Max(0, last - b.stage - 1) * stageSec;
            double total = last * stageSec;
            if (b.growthTimerText != null) b.growthTimerText.text = ShopFormat.Duration((int)Math.Ceiling(left), false);
            SetTimerFill(b.growthTimer, b.growthFill, (float)(left / Math.Max(1.0, total)));
            PlaceAbove(b, b.growthTimer, timerGap);
        }

        void DestroyGrowthTimer(Building b)
        {
            if (b.growthTimer != null) Destroy(b.growthTimer.gameObject);
            b.growthTimer = null;
            b.growthTimerText = null;
            b.growthFill = null;
        }

        /// <summary>Viên thuốc trắng bo tròn 2 đầu (9-slice) để tô màu xanh.</summary>
        static Sprite FillCapsule()
        {
            if (fillCapsule != null) return fillCapsule;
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
            return fillCapsule = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(31, 31, 31, 31));
        }
    }
}
