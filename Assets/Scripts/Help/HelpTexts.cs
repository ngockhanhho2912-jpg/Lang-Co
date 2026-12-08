using System.Collections.Generic;

namespace LangCo.Help
{
    /// <summary>
    /// Câu tả từng công trình cho lời nhờ "Chạm đúng nhà" (CN). Người dùng đồng ý để Claude viết (07/12), chờ duyệt.
    /// Câu tả đọc tiếp sau "Nhà tôi ...", viết thường, không chấm câu cuối.
    /// </summary>
    public static class HelpTexts
    {
        public static readonly Dictionary<string, string> Describe = new Dictionary<string, string>
        {
            // Viết lại 07/12 theo ĐÚNG ảnh (người dùng: nhà 3 gian khó nhận → "có chum ở góc sân").
            // Mỗi câu nêu chi tiết riêng nhìn thấy được; mấy nhà tranh đều có đụn rơm nên không dùng đụn rơm làm điểm nhận.
            // Dân cư – nhà tranh (rào tre)
            { "nha_tranh_san_phoi",    "mái tranh nhỏ, trước hiên có nong thóc phơi và cái cối giã gạo" },
            { "nha_tranh_dun_rom",     "mái tranh dài, có đụn rơm ngay trước cửa, sân vắng không chum không gà" },
            { "nha_tranh_chuong_ga",   "mái tranh, có chuồng gà nhỏ và cây chuối ở góc sân" },
            { "nha_tranh_3_gian",      "mái tranh, có chum ở góc sân, gà trống gà mái dạo trước hiên" },
            { "nha_tranh_co_chai",     "mái tranh, có chái nhỏ chìa ra bên hông, gà trống đứng trước sân" },
            { "nha_tranh_gian_bau",    "mái tranh tường vàng, có giàn bầu và cây chuối ở góc sân" },
            { "nha_tranh_gian_bep",    "mái tranh, có gian bếp nhỏ bốc khói và giếng nước sau nhà" },
            { "nha_tranh_ao_vit",      "mái tranh, có ao vịt nhỏ trước sân và giàn bầu trước hiên" },
            // Dân cư – nhà ngói
            { "nha_ngoi_vuon_rau",     "mái ngói nhưng rào bằng tre, có luống rau xanh ở góc sân" },
            { "nha_ngoi_tuong_hoa",    "mái ngói, tường gạch hoa thấp, trước hiên có mấy chậu cây tròn" },
            { "nha_ngoi_co_dan_ga",    "mái ngói dài, có đàn gà nhởn nhơ dưới mái hiên" },
            { "nha_ngoi_phoi_thoc",    "mái ngói, cả sân trước phơi thóc vàng, có cái cào thóc" },
            { "nha_ngoi_hang_cau",     "mái ngói, có hai cây cau cao vút trước nhà" },
            { "nha_ngoi_co_vai_tuong", "mái ngói, có mấy chiếc vại tương ở góc sân và lối đá vào nhà" },
            { "nha_ngoi_chu_l",        "mái ngói, dựng hình chữ L, có mấy chum vại giữa hai dãy nhà" },
            { "nha_ngoi_tuong_bao",    "mái ngói thấp, tường gạch bao kín, có cây to và mấy chum ở góc trong" },
            { "nha_ngoi_chuong_trau",  "mái ngói, tường gạch bao, có chuồng trâu và cổng vòm ở góc sân" }, // ảnh y hệt cổng gạch: phân biệt bằng dữ kiện phụ (HelpClues.LookAlike)
            { "nha_ngoi_cong_gach",    "mái ngói, tường gạch bao, có chuồng trâu và cổng vòm ở góc sân" },
            // Dân cư – nhà vườn, nhà lớn (tường gạch)
            { "nha_vuon_cay_trai",     "là nhà vườn, quanh tường trồng đủ thứ cây trái" },
            { "nha_vuon_cay_canh",     "là nhà vườn, giữa sân có cây cảnh trong bồn vuông" },
            { "nha_co_be_can",         "là nhà cổ ba dãy, có bể cạn tròn ngay giữa sân" },
            { "phu_ao_sen",            "là phủ lớn, có ao sen nhỏ phía sau sân" },
            { "dinh_co_nha_quan",      "là dinh cơ to nhất làng, sân gạch rộng, ao sen ở góc" },
        };

        /// <summary>
        /// Ngoại hình người đứng bán ở sạp (ảnh Resources/Menu/People, người bán do BuildingLayer.Vendor chọn) — người dùng 08/12:
        /// "có rất nhiều sạp hoa quả, phải mô tả thêm ngoại hình người đứng bán". Tả theo đúng ảnh.
        /// </summary>
        public static readonly Dictionary<string, string> Seller = new Dictionary<string, string>
        {
            { "nhanvat_01", "cô áo nâu, khăn vấn nâu" },
            { "nhanvat_02", "cô áo tím sẫm, khăn vấn đen" },
            { "nhanvat_03", "cô áo xanh lá, khăn vấn nâu" },
            { "nhanvat_04", "cô mặc áo dài xanh lam" },
            { "nhanvat_05", "cô áo cam, thắt dải lụa đỏ" },
            { "nhanvat_06", "cô áo xanh lá quẩy đôi quang gánh" },
            { "nhanvat_07", "anh áo hồng, khăn xếp hồng" },
            { "nhanvat_08", "anh áo xanh lam, khăn xếp xanh" },
            { "nhanvat_09", "anh áo xám, khăn xếp hồng" },
            { "nhanvat_10", "anh mặc áo dài xanh đen" },
            { "nhanvat_11", "anh mặc áo dài tím" },
        };

        /// <summary>Câu tả công trình id; chưa có thì dùng tên hiển thị.</summary>
        public static string Of(string id, string displayName) =>
            id != null && Describe.TryGetValue(id, out var d) ? d : "là " + (displayName ?? "ngôi nhà ấy").ToLowerInvariant();

        /// <summary>Lời cảm ơn trong popup khi giúp xong (chưa có câu riêng thì dùng câu chung).</summary>
        public static string Thanks(string questId) =>
            questId != null && ThanksById.TryGetValue(questId, out var s) ? s : "Cảm ơn cháu nhiều lắm! Làng mình có cháu thật là vui.";

        static readonly Dictionary<string, string> ThanksById = new Dictionary<string, string>
        {
            { "HELP_04", "Đúng nhà tôi rồi! Già rồi hay quên quá, may mà có cháu. Cảm ơn cháu nhiều nhé!" },
            { "HELP_10", "Thư đến tận tay cả rồi! Không có cháu chắc tôi còn đi lòng vòng mãi. Cảm ơn cháu!" },
        };

        /// <summary>Gợi ý khi chạm sai nhà (không phạt).</summary>
        public static readonly string[] WrongTap =
        {
            "Không phải nhà này đâu cháu ơi. Nhà tôi {0}.",
            "Ơ, nhà này lạ quá. Nhà tôi {0} cơ mà.",
            "Chưa đúng rồi. Cháu nhớ giúp tôi: nhà tôi {0}.",
        };
    }
}
