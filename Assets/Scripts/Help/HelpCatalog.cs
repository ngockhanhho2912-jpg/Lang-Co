using System.Collections.Generic;
using UnityEngine;

namespace LangCo.Help
{
    /// <summary>Bảng lời nhờ + luật chung. Menu "Làng Cổ/Giúp dân: nhập 50 lời nhờ từ Excel" ghi đè danh sách.</summary>
    [CreateAssetMenu(menuName = "Làng Cổ/Help Catalog")]
    public class HelpCatalog : ScriptableObject
    {
        public const string ResourcePath = "Help/HelpCatalog";

        public List<HelpQuest> quests = new List<HelpQuest>();

        [Header("Luật sinh theo đợt (Excel tab Gameplay giúp dân, chốt 08/12)")]
        public int unlockLevel = 3;
        public string firstQuest = "HELP_04";
        [Tooltip("Mỗi đợt hiện bấy nhiêu bong bóng cùng lúc (ô AD10)")] public int batchSize = 3;
        [Tooltip("Tối đa bấy nhiêu đợt chưa làm cùng lúc; đợt mới thay đợt cũ nhất (ô AD14)")] public int maxPendingBatches = 2;
        [Tooltip("Khoảng cách giữa 2 đợt (phút) = a × √(giờ ở level) (ô AD11)")] public float batchA = 12f;
        [Tooltip("Khoảng cách tối thiểu (phút) (ô AD12)")] public float minBatchMinutes = 5f;
        [Tooltip("Khoảng cách tối đa (phút) (ô AD13)")] public float maxBatchMinutes = 60f;
        [Tooltip("Lượt giúp thứ mấy trong level thì có XP; lượt đó là lời nhờ lặp thì XP chuyển sang lượt kế tiếp chưa lặp")] public int[] xpSlots = { 1, 4, 8 };
        [Tooltip("Thời gian ước lượng ở mỗi level (giờ), Lv 1 → 49: tab Level XP cột L (= cột V tab Gameplay giúp dân)")]
        public float[] levelHours =
        {
            0.105f, 0.13f, 0.1125f, 1.1854f, 1.6188f, 2.3977f, 4.0003f, 6.1402f, 7.0453f, 8.6570f,
            8.1480f, 9.2006f, 9.5312f, 9.9731f, 10.4718f, 10.8407f, 11.2736f, 11.4415f, 11.8133f, 12.5480f,
            12.7123f, 12.8144f, 12.8647f, 13.0593f, 13.0179f, 13.1114f, 13.1601f, 13.3153f, 13.1484f, 12.9701f,
            12.7828f, 13.1594f, 12.9280f, 13.0044f, 13.9162f, 14.3721f, 14.8279f, 15.7397f, 16.1956f, 17.1074f,
            17.5632f, 18.4750f, 18.9309f, 19.8426f, 20.2985f, 21.2103f, 21.6662f, 22.5779f, 23.4897f,
        };

        public float LevelHours(int level) => levelHours.Length == 0 ? 1f : levelHours[Mathf.Clamp(level - 1, 0, levelHours.Length - 1)];

        /// <summary>Khoảng cách giữa 2 đợt (phút) = a × √giờ, giới hạn 5–60 (cột W).</summary>
        public float BatchMinutes(int level) => Mathf.Round(Mathf.Clamp(batchA * Mathf.Sqrt(LevelHours(level)), minBatchMinutes, maxBatchMinutes)); // làm tròn phút như cột W

        /// <summary>Số đợt của level = giờ × 60 ÷ khoảng cách, làm tròn lên (cột X).</summary>
        public int BatchCount(int level) => Mathf.Max(1, Mathf.CeilToInt(LevelHours(level) * 60f / BatchMinutes(level) - 0.0001f));
        [Tooltip("Giúp xong bao nhiêu giây (sau khi bấm Nhận) thì bong bóng tới hạn mới được hiện")] public float refillSeconds = 3f;
        [Tooltip("Không ra lại nhiệm vụ vừa làm trong bao nhiêu lượt sinh")] public int noRepeatSpawns = 3;
        [Range(0f, 1f)] public float rareChance = 0.05f;
        [Tooltip("Hệ số XP theo độ khó: Dễ, Vừa, Khó")] public float[] xpFactor = { 0.05f, 0.075f, 0.10f };
        [Tooltip("Bong bóng chưa giúp sau bấy nhiêu giờ thì buồn")] public float sadAfterHours = 2f;
        [Tooltip("Mỗi bong bóng buồn làm Hạnh phúc giảm bấy nhiêu % mỗi giờ")] public float sadDrainPerHour = 2f;
        [Tooltip("Hạnh phúc cộng thêm vào chỉ số mặt cười tối đa bấy nhiêu % (phương án 1a)")] public float happinessCap = 50f;
        [Tooltip("Hạnh phúc tụt thấp nhất bấy nhiêu % so với điểm gốc (docs: sàn 50% → −50)")] public float happinessMin = -50f;
        [Tooltip("Dưới mức này thương mại −10% lợi nhuận (docs: dưới 70% → −30)")] public float penaltyBelow = -30f;
        [Tooltip("Lời nhờ Vẽ đường chỉ sinh khi có ít nhất bấy nhiêu ô đường")] public int minRoadCellsForDraw = 5;
        [Tooltip("Lời nhờ Nâng cấp: giá nhân hệ số này (0,8 = giảm 20%)")] public float upgradeDiscount = 0.8f;
        [Tooltip("Vẽ đường 'ngắn nhất': dài hơn đường ngắn nhất bao nhiêu lần thì chỉ được 80% thưởng")] public float longPathRatio = 1.5f;

        public HelpQuest Get(string id) => quests.Find(q => q.id == id);

        public static HelpCatalog Load() => Resources.Load<HelpCatalog>(ResourcePath);
    }
}
