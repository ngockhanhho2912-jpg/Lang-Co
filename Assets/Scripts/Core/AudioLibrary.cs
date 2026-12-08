using UnityEngine;
using UnityEngine.Audio;

namespace LangCo
{
    /// <summary>
    /// Nơi khai báo toàn bộ âm thanh của game.
    /// File: Assets/Resources/AudioLibrary.asset. Kéo file nhạc/âm thanh vào các ô trong Inspector,
    /// ô nào để trống thì game bỏ qua (không lỗi).
    /// </summary>
    [CreateAssetMenu(fileName = "AudioLibrary", menuName = "Làng Cổ/Audio Library")]
    public class AudioLibrary : ScriptableObject
    {
        [Header("Nhạc nền (tự lặp)")]
        [Tooltip("Nhạc ở Main Menu")]
        public AudioClip menuMusic;
        [Tooltip("Nhạc ở màn Loading. Để trống = giữ nguyên nhạc đang phát")]
        public AudioClip loadingMusic;
        [Tooltip("Nhạc trong màn chơi")]
        public AudioClip gameMusic;

        [Header("Hiệu ứng âm thanh")]
        [Tooltip("Tiếng bấm nút")]
        public AudioClip buttonClick;
        [Tooltip("Phát khi thanh loading chạy đầy")]
        public AudioClip loadingComplete;
        [Tooltip("Phát khi thu lợi nhuận từ công trình")]
        public AudioClip harvestCoin;
        [Tooltip("Phát khi công trình xây xong / nâng cấp xong")]
        public AudioClip buildComplete;
        [Tooltip("Phát khi lên cấp (popup Lên cấp)")]
        public AudioClip levelUp;
        [Tooltip("Phát khi nhận thưởng (nhiệm vụ hằng ngày, thành tích, tiến trình level, công trình thưởng). Trống = dùng tiếng lên cấp")]
        public AudioClip rewardReceive;

        [Header("Âm lượng mặc định")]
        [Range(0f, 1f)] public float musicVolume = 0.7f;
        [Range(0f, 1f)] public float sfxVolume = 1f;
        [Tooltip("Âm lượng riêng của tiếng chạm nút / chạm map (nhân thêm với Sfx Volume)")]
        [Range(0f, 1f)] public float clickVolume = 0.4f;
        [Tooltip("Âm lượng riêng của tiếng thu lợi nhuận (nhân thêm với Sfx Volume)")]
        [Range(0f, 1f)] public float harvestVolume = 0.3f;
        [Tooltip("Âm lượng riêng của tiếng xây xong công trình (nhân thêm với Sfx Volume)")]
        [Range(0f, 1f)] public float buildCompleteVolume = 0.3f;
        [Tooltip("Âm lượng riêng của tiếng lên cấp (nhân thêm với Sfx Volume)")]
        [Range(0f, 1f)] public float levelUpVolume = 0.35f;
        [Tooltip("Âm lượng riêng của tiếng nhận thưởng (nhân thêm với Sfx Volume)")]
        [Range(0f, 1f)] public float rewardVolume = 0.45f;
        [Tooltip("Thời gian chuyển giữa 2 bản nhạc (giây)")]
        public float musicCrossfade = 1f;

        [Header("Audio Mixer (t_AudioMixer)")]
        [Tooltip("Nhóm mixer cho nhạc nền. Trống = phát thẳng ra loa")]
        public AudioMixerGroup musicGroup;
        [Tooltip("Nhóm mixer cho hiệu ứng: thu tiền, xây xong, lên cấp, nhận thưởng")]
        public AudioMixerGroup sfxGroup;
        [Tooltip("Nhóm mixer cho tiếng bấm nút / chạm map")]
        public AudioMixerGroup uiGroup;
    }
}
