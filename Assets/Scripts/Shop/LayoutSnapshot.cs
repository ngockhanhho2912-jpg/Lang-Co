using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Shop
{
    /// <summary>
    /// Thu nhỏ/phóng to một cụm UI bằng cách TÍNH LẠI kích thước, vị trí, cỡ chữ, viền chữ...
    /// thay vì dùng localScale. Chữ (Text) được vẽ ở đúng cỡ thật nên luôn nét,
    /// không bị nhoè như khi bóp ảnh bằng localScale.
    /// Chụp số đo thiết kế 1 lần (Take), rồi Apply(tỉ lệ) bao nhiêu lần cũng được.
    /// Các object được áp phải có cùng cấu trúc với object đã chụp (bản sao của nhau).
    /// </summary>
    public class LayoutSnapshot
    {
        struct Rt { public Vector2 pos, size; }
        struct Txt { public int size, min, max; }
        struct Le { public float minW, minH, prefW, prefH; }

        readonly List<Rt> rts = new List<Rt>();
        readonly List<Txt> texts = new List<Txt>();
        readonly List<Vector2> shadows = new List<Vector2>();
        readonly List<Le> les = new List<Le>();
        readonly List<float> sliced = new List<float>();
        readonly List<float> spacings = new List<float>();

        public static LayoutSnapshot Take(Transform root)
        {
            var s = new LayoutSnapshot();
            foreach (var r in root.GetComponentsInChildren<RectTransform>(true))
                s.rts.Add(new Rt { pos = r.anchoredPosition, size = r.sizeDelta });
            foreach (var t in root.GetComponentsInChildren<Text>(true))
                s.texts.Add(new Txt { size = t.fontSize, min = t.resizeTextMinSize, max = t.resizeTextMaxSize });
            foreach (var sh in root.GetComponentsInChildren<Shadow>(true))
                s.shadows.Add(sh.effectDistance);
            foreach (var l in root.GetComponentsInChildren<LayoutElement>(true))
                s.les.Add(new Le { minW = l.minWidth, minH = l.minHeight, prefW = l.preferredWidth, prefH = l.preferredHeight });
            foreach (var img in root.GetComponentsInChildren<Image>(true))
                s.sliced.Add(img.pixelsPerUnitMultiplier);
            foreach (var g in root.GetComponentsInChildren<HorizontalOrVerticalLayoutGroup>(true))
                s.spacings.Add(g.spacing);
            return s;
        }

        public void Apply(Transform root, float k)
        {
            int i = 0;
            foreach (var r in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (i >= rts.Count) break;
                r.anchoredPosition = rts[i].pos * k;
                r.sizeDelta = rts[i].size * k;
                i++;
            }
            i = 0;
            foreach (var t in root.GetComponentsInChildren<Text>(true))
            {
                if (i >= texts.Count) break;
                t.fontSize = Mathf.Max(1, Mathf.RoundToInt(texts[i].size * k));
                t.resizeTextMinSize = Mathf.Max(1, Mathf.RoundToInt(texts[i].min * k));
                t.resizeTextMaxSize = Mathf.Max(1, Mathf.RoundToInt(texts[i].max * k));
                i++;
            }
            i = 0;
            foreach (var sh in root.GetComponentsInChildren<Shadow>(true))
            {
                if (i >= shadows.Count) break;
                sh.effectDistance = shadows[i++] * k;
            }
            i = 0;
            foreach (var l in root.GetComponentsInChildren<LayoutElement>(true))
            {
                if (i >= les.Count) break;
                var d = les[i++];
                l.minWidth = d.minW < 0 ? d.minW : d.minW * k;
                l.minHeight = d.minH < 0 ? d.minH : d.minH * k;
                l.preferredWidth = d.prefW < 0 ? d.prefW : d.prefW * k;
                l.preferredHeight = d.prefH < 0 ? d.prefH : d.prefH * k;
            }
            i = 0;
            foreach (var img in root.GetComponentsInChildren<Image>(true))
            {
                if (i >= sliced.Count) break;
                // ảnh 9-slice: thẻ nhỏ lại thì viền bo cũng nhỏ lại theo
                img.pixelsPerUnitMultiplier = sliced[i++] / Mathf.Max(0.01f, k);
            }
            i = 0;
            foreach (var g in root.GetComponentsInChildren<HorizontalOrVerticalLayoutGroup>(true))
            {
                if (i >= spacings.Count) break;
                g.spacing = spacings[i++] * k;
            }
        }
    }
}
