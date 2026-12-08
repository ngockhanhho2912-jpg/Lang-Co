using System.Collections.Generic;
using UnityEngine;

namespace LangCo.Tutorial
{
    /// <summary>Lúc hiện 1 mẹo nhỏ (phần B: chỉ hiện lần đầu gặp tính năng).</summary>
    public enum TipTrigger
    {
        LevelAtLeast,       // level >= amount
        UpgradePopupOpened, // lần đầu chạm vào công trình đã xây
        LandPopupOpened,    // lần đầu chạm cột biển khu đất
        StorageHasItem,     // Kho có công trình
        PlacedIdPrefix,     // đặt công trình có mã bắt đầu bằng param (vd. "ruong")
        HouseQuotaEmpty,    // hết lượt mua nhà dân cư bằng xu trong level
        HasShovels,         // có xẻng từ nhiệm vụ hằng ngày
        GoldBelow,          // nén vàng < amount (gợi ý cửa hàng nén vàng)
    }

    /// <summary>Một mẹo nhỏ, chạm ra ngoài là tắt, không khoá thao tác.</summary>
    [CreateAssetMenu(menuName = "Làng Cổ/Hướng dẫn: 1 mẹo", fileName = "Tip")]
    public class TutorialTip : ScriptableObject
    {
        public string id;
        [TextArea(2, 5)] public string text;
        public TipTrigger trigger;
        public string param;
        public int amount;
        [Tooltip("Khoét sáng nút này khi hiện mẹo (None = không)")]
        public TutorialTarget target;
        public DialogPlace dialog = DialogPlace.Bottom;
    }

    /// <summary>Toàn bộ hướng dẫn: người dẫn chuyện, các bước chính (phần A), các mẹo (phần B), quà khi xong.</summary>
    [CreateAssetMenu(menuName = "Làng Cổ/Hướng dẫn: kịch bản", fileName = "TutorialSequence")]
    public class TutorialSequence : ScriptableObject
    {
        [HideInInspector] public int version; // phiên bản bản nháp (editor tự dựng lại khi kịch bản đổi cấu trúc)
        [Tooltip("Tên hiện trên hộp thoại")]
        public string guideName = "Trưởng thôn";
        [Tooltip("Hình người hướng dẫn (Assets/Art/Nhanvat/nhanvathuongdan.png)")]
        public Sprite guideSprite;
        [Tooltip("Hình bàn tay chỉ (trống = mũi tên vàng vẽ bằng code)")]
        public Sprite pointerSprite;

        [Header("Phần A: chạy 1 mạch lần đầu vào game")]
        public List<TutorialStep> steps = new List<TutorialStep>();

        [Header("Phần B: mẹo lần đầu gặp tính năng")]
        public List<TutorialTip> tips = new List<TutorialTip>();
        [Tooltip("Cách nhau ít nhất bao nhiêu giây giữa 2 mẹo")]
        public float tipGapSeconds = 25f;

        [Header("Quà khi xong phần A (chỉ nhận 1 lần)")]
        public int rewardGold = 20;
        public long rewardCoins = 50000;
    }
}
