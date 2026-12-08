using UnityEngine;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>
    /// Bộ cỡ chữ chuẩn cho popup (chốt 06/12). Đơn vị = điểm canvas với Canvas Scaler 1920x1080, khớp chiều cao,
    /// nên trên điện thoại cầm ngang: 1 đơn vị ≈ 0,36pt iOS / 0,33dp Android.
    /// Sàn 32 ≈ 11,5pt (Apple khuyên tối thiểu 11pt). Chữ tự co không bao giờ nhỏ hơn MinReadable.
    /// </summary>
    public static class UiFont
    {
        public const int Title = 60;      // tiêu đề popup
        public const int Subtitle = 48;   // tiêu đề phụ, tên công trình lớn
        public const int Button = 42;     // chữ trên nút
        public const int Number = 40;     // giá, tiền, phần thưởng
        public const int Body = 38;       // nội dung, dòng chỉ số, mô tả nhiệm vụ
        public const int Caption = 32;    // chú thích, nhãn phụ — SÀN của chữ trong popup
        public const int Badge = 28;      // số trong chấm đỏ / nhãn bé trên công tắc (chỗ quá hẹp)

        /// <summary>Chữ tự co (Best Fit) không nhỏ hơn mức này — vẫn đọc được khi cầm máy chơi.</summary>
        public const int MinReadable = 28;

        /// <summary>Chiều cao 1 dòng của Baloo 2 so với cỡ chữ (ascender 1078 + descender 524 / 1000).</summary>
        public const float LineHeight = 1.61f;

        /// <summary>Cỡ nhỏ nhất khi tự co: 80% cỡ chuẩn nhưng không dưới MinReadable.</summary>
        public static int MinFor(int size) => Mathf.Min(size, Mathf.Max(MinReadable, Mathf.RoundToInt(size * 0.8f)));

        /// <summary>
        /// Bật tự co chữ cho khung cố định: cỡ tối đa = size, tối thiểu = MinFor(size) (hoặc min nếu truyền vào).
        /// Best Fit của Text chỉ hoạt động khi Wrap + Truncate, nên khung phải đủ cao cho ít nhất 1 dòng ở cỡ nhỏ nhất:
        /// nếu khung (cao cố định) thấp hơn thì nới chiều cao ra (giữ tâm).
        /// </summary>
        public static Text Fit(Text t, int size, int min = 0)
        {
            if (t == null) return t;
            int lo = min > 0 ? Mathf.Min(min, size) : MinFor(size);
            t.fontSize = size;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = size;
            t.resizeTextMinSize = lo;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            var rt = t.rectTransform;
            float need = Mathf.Ceil(lo * LineHeight * Mathf.Max(1f, t.lineSpacing)) + 2f;
            if (Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y) && rt.sizeDelta.y < need)
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, need);
            return t;
        }
    }
}
