using UnityEngine;

namespace LangCo.Tutorial
{
    /// <summary>Chỗ cần khoét sáng + chỉ tay.</summary>
    public enum TutorialTarget
    {
        None,
        HudBuild,           // nút Xây dựng (ngôi nhà)
        HudLand,            // nút Làm đường (ô đất)
        HudLevel,           // ngôi sao level
        HudCollection,      // nút sách tiến trình level
        HudStorage,         // nút Kho
        HudShop,            // giỏ hàng nén vàng
        HudCalendar,        // nút Nhiệm vụ hằng ngày
        HudMedal,           // nút Thành tích
        HudBuilders,        // thanh thợ xây
        ShopTab,            // tab của mục "param" (DanCu / ThuongMai / CongDong / TrangTri)
        ShopCard,           // thẻ công trình id = param
        BuyButton,          // nút mua bằng xu trong popup mua
        PlaceConfirm,       // nút V khi đặt công trình
        PlaceRotate,        // nút Xoay khi đặt công trình
        BuildTimer,         // đồng hồ trên công trình id = param đang xây
        Harvest,            // túi xu trên công trình id = param
        RoadOption,         // loại đường số param (0 rơm)
        RoadConfirm,        // nút V của thanh làm đường
        DailyClose,         // nút đóng popup Nhiệm vụ hằng ngày
        AchievementClose,   // nút đóng popup Thành tích
        SettingsGear,       // bánh răng Cài đặt
        LevelProgressClose, // nút đóng popup tiến trình level (mở bằng ngôi sao)
        SpeedUpButton,      // nút Miễn phí / trả nén trong popup Tăng tốc (mở bằng chạm đồng hồ)
    }

    /// <summary>Điều kiện để sang bước kế tiếp.</summary>
    public enum TutorialDone
    {
        Tap,                // chạm bất kỳ đâu (hoặc nút "Tiếp")
        CameraMoved,        // kéo / zoom bản đồ
        ShopOpened,
        ShopCategory,       // shop đang ở mục param
        BuyPopupOpened,     // popup mua của công trình id = param
        PlacementStarted,   // đang đặt công trình id = param
        Placed,             // đã đặt công trình id = param (bắt đầu xây)
        Built,              // công trình id = param đã xây xong
        RoadBarOpened,
        RoadSelected,       // đang chọn loại đường số amount
        RoadCells,          // đã trải thêm ít nhất amount ô đường trong bước này (đang mở thanh)
        RoadConfirmed,      // bấm V thanh làm đường
        Collected,          // thu lợi nhuận công trình id = param
        DailyOpened,
        DailyClosed,
        AchievementOpened,
        AchievementClosed,
        LevelProgressOpened,
        LevelProgressClosed,
        SpeedUpOpened,      // popup Tăng tốc đã mở (hoặc công trình param đã tự xây xong)
    }

    /// <summary>Bước này cần màn hình nào đang mở; mất (vd. người chơi đóng shop) thì quay về bước rewindTo.</summary>
    public enum TutorialNeeds { Nothing, Shop, BuyPopup, Placing, RoadBar, Daily, Achievement, LevelProgress, SpeedPopup }

    /// <summary>Việc tự làm khi bước bắt đầu.</summary>
    public enum TutorialAction { None, FreeNextBuilding, ProfitNow }

    /// <summary>Bỏ qua bước nếu đã xong sẵn (chơi lại hướng dẫn / nạp game giữa chừng).</summary>
    public enum TutorialSkip { Never, IfPlaced, IfBuilt, IfRoadCells }

    public enum DialogPlace { Bottom, Top }

    /// <summary>
    /// Một bước hướng dẫn. Sửa lời thoại / điều kiện trong Inspector (Assets/Resources/Tutorial/Steps).
    /// Menu "Làng Cổ/Hướng dẫn: tạo lại các bước (ghi đè)" dựng lại từ bản nháp.
    /// </summary>
    [CreateAssetMenu(menuName = "Làng Cổ/Hướng dẫn: 1 bước", fileName = "Step")]
    public class TutorialStep : ScriptableObject
    {
        [Tooltip("Mã bước (dùng cho rewindTo). Không dấu, không trùng.")]
        public string id;
        [TextArea(2, 5)] public string text;
        [Tooltip("Hộp thoại nằm dưới hay trên màn hình (tránh che chỗ cần bấm)")]
        public DialogPlace dialog = DialogPlace.Bottom;

        [Header("Chỉ vào đâu")]
        public TutorialTarget target;
        [Tooltip("Tham số của target / điều kiện: mã công trình (nha_tranh_san_phoi), tên mục (DanCu, ThuongMai...)")]
        public string param;
        [Tooltip("Số lượng (số ô đường, loại đường...)")]
        public int amount;

        [Header("Xong khi")]
        public TutorialDone done = TutorialDone.Tap;
        [Tooltip("Khoá thao tác khác: màn hình tối, chỉ bấm được chỗ khoét sáng. Tắt khi người chơi cần kéo map / đặt nhà.")]
        public bool blockInput = true;
        [Tooltip("Không phủ xám (vd. đang giải thích trên 1 popup cần nhìn rõ)")]
        public bool noDim;

        [Header("Tự xử lý")]
        public TutorialAction action;
        public TutorialSkip skip;
        [Tooltip("Mã công trình cho điều kiện skip (IfPlaced / IfBuilt); trống = dùng param")]
        public string skipId;
        public TutorialNeeds needs;
        [Tooltip("Mất màn hình cần thiết (needs) thì quay về bước có mã này")]
        public string rewindTo;
        [Tooltip("Nạp lại game giữa chừng thì chạy lại từ bước mốc gần nhất")]
        public bool checkpoint;
    }
}
