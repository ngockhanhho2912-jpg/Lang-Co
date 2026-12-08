using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LangCo
{
    /// <summary>
    /// Phát nhạc nền theo scene (tự chuyển mượt) và hiệu ứng âm thanh.
    /// Tự tạo khi game khởi động, đọc âm thanh từ Resources/AudioLibrary.
    /// Âm lượng người chơi chỉnh được lưu bằng PlayerPrefs.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        const string MusicVolumeKey = "LangCo.MusicVolume";
        const string SfxVolumeKey = "LangCo.SfxVolume";
        const string MusicOnKey = "LangCo.MusicOn";
        const string SfxOnKey = "LangCo.SfxOn";

        static AudioManager instance;

        AudioLibrary library;
        AudioSource[] musicSources;
        int activeMusic;
        AudioSource sfxSource;
        AudioSource uiSource; // tiếng bấm nút / chạm map, đi vào nhóm UI của mixer
        Coroutine crossfade;
        float musicVolume = 0.7f;
        float sfxVolume = 1f;
        bool musicOn = true, sfxOn = true; // công tắc trong popup Cài đặt

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null) return;
            var go = new GameObject("[AudioManager]");
            DontDestroyOnLoad(go);
            go.AddComponent<AudioManager>();
        }

        void Awake()
        {
            instance = this;
            library = Resources.Load<AudioLibrary>("AudioLibrary");
            if (library != null)
            {
                musicVolume = library.musicVolume;
                sfxVolume = library.sfxVolume;
            }
            musicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, musicVolume);
            sfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, sfxVolume);
            musicOn = PlayerPrefs.GetInt(MusicOnKey, 1) != 0;
            sfxOn = PlayerPrefs.GetInt(SfxOnKey, 1) != 0;

            var lib = library;
            musicSources = new[] { CreateSource(true, lib ? lib.musicGroup : null), CreateSource(true, lib ? lib.musicGroup : null) };
            sfxSource = CreateSource(false, lib ? lib.sfxGroup : null);
            uiSource = CreateSource(false, lib ? (lib.uiGroup ? lib.uiGroup : lib.sfxGroup) : null);
            foreach (var m in musicSources) m.mute = !musicOn;

            SceneManager.sceneLoaded += OnSceneLoaded;
            StartCoroutine(HookAllButtons());
        }

        // Mọi Button trong game (kể cả nút trong popup tạo lúc chạy) đều phát tiếng click.
        // Nút có ButtonJuice thì ButtonJuice đã tự phát, bỏ qua để không kêu 2 lần.
        readonly HashSet<int> hookedButtons = new HashSet<int>();
        IEnumerator HookAllButtons()
        {
            var wait = new WaitForSecondsRealtime(0.25f);
            while (true)
            {
                foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (!hookedButtons.Add(b.GetInstanceID())) continue;
                    if (b.GetComponent<UI.ButtonJuice>() != null || b.GetComponent<UI.ButtonClickSound>() != null) continue;
                    b.gameObject.AddComponent<UI.ButtonClickSound>();
                }
                yield return wait;
            }
        }

        // Scene đầu tiên (xem ghi chú trong ScreenFader.Awake)
        void Start() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }

        AudioSource CreateSource(bool loop, UnityEngine.Audio.AudioMixerGroup group)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.outputAudioMixerGroup = group;
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            return src;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (library == null || mode != LoadSceneMode.Single) return;
            switch (scene.name)
            {
                case SceneNames.MainMenu: PlayMusic(library.menuMusic); break;
                case SceneNames.Game: PlayMusic(library.gameMusic); break;
                case SceneNames.Loading:
                    if (library.loadingMusic != null) PlayMusic(library.loadingMusic);
                    break;
            }
        }

        // ---------- API ----------

        public static void PlayMusic(AudioClip clip)
        {
            if (instance == null) return;
            var current = instance.musicSources[instance.activeMusic];
            if (current.clip == clip && (clip == null || current.isPlaying)) return;
            if (instance.crossfade != null) instance.StopCoroutine(instance.crossfade);
            instance.crossfade = instance.StartCoroutine(instance.Crossfade(clip));
        }

        public static void PlaySfx(AudioClip clip, float volumeScale = 1f) => PlayOn(instance ? instance.sfxSource : null, clip, volumeScale);

        static void PlayOn(AudioSource src, AudioClip clip, float volumeScale)
        {
            if (instance == null || src == null || clip == null || !instance.sfxOn) return;
            src.PlayOneShot(clip, instance.sfxVolume * volumeScale);
        }

        // 2 nguồn cùng phát click trong 1 cú chạm (nút + hệ thống khác) thì chỉ kêu 1 lần
        float lastClickSound = -10f;
        public static void PlayClick()
        {
            if (instance == null || !instance.library) return;
            if (Time.unscaledTime - instance.lastClickSound < 0.08f) return;
            instance.lastClickSound = Time.unscaledTime;
            PlayOn(instance.uiSource, instance.library.buttonClick, instance.library.clickVolume);
        }

        // Nhận nhiều thứ cùng lúc (vd xẻng + thưởng đủ 3 nhiệm vụ) chỉ kêu 1 lần, không chồng tiếng.
        float lastHarvestSound = -10f;
        public static void PlayHarvest()
        {
            if (instance == null || !instance.library) return;
            if (Time.unscaledTime - instance.lastHarvestSound < 0.1f) return;
            instance.lastHarvestSound = Time.unscaledTime;
            PlaySfx(instance.library.harvestCoin, instance.library.harvestVolume);
        }

        // Xây xong: bỏ qua lúc vừa vào màn (công trình xong trong lúc offline được chốt hàng loạt)
        // và không kêu dồn khi nhiều công trình xong cùng lúc.
        float lastBuildSound = -10f;
        public static void PlayBuildComplete()
        {
            if (instance == null || !instance.library) return;
            if (Time.timeSinceLevelLoad < 1.5f || Time.unscaledTime - instance.lastBuildSound < 0.4f) return;
            instance.lastBuildSound = Time.unscaledTime;
            PlaySfx(instance.library.buildComplete, instance.library.buildCompleteVolume);
        }

        // Nhận thưởng: popup "Nhận được..." + xu bay vào HUD cùng lúc chỉ kêu 1 lần
        float lastRewardSound = -10f;
        public static void PlayReward()
        {
            if (instance == null || !instance.library) return;
            if (Time.unscaledTime - instance.lastRewardSound < 0.4f) return;
            instance.lastRewardSound = Time.unscaledTime;
            var lib = instance.library;
            PlaySfx(lib.rewardReceive != null ? lib.rewardReceive : lib.levelUp, lib.rewardVolume);
        }

        public static void PlayLevelUp()
        {
            if (instance == null || !instance.library) return;
            PlaySfx(instance.library.levelUp, instance.library.levelUpVolume);
        }

        public static void PlayLoadingComplete() => PlaySfx(instance != null && instance.library ? instance.library.loadingComplete : null);

        /// <summary>Thời điểm (giây) trong bài nhạc nền đang phát; -1 nếu không có nhạc. Dùng để đồng bộ hiệu ứng theo nhịp.</summary>
        public static float MusicTime
        {
            get
            {
                if (!instance) return -1f;
                var s = instance.musicSources[instance.activeMusic];
                return s != null && s.clip != null && s.isPlaying ? s.time : -1f;
            }
        }

        /// <summary>Công tắc "Âm nhạc" (popup Cài đặt): tắt = câm nhạc nền, giữ nguyên âm lượng. Lưu PlayerPrefs.</summary>
        public static bool MusicOn
        {
            get => instance ? instance.musicOn : PlayerPrefs.GetInt(MusicOnKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(MusicOnKey, value ? 1 : 0);
                if (!instance) return;
                instance.musicOn = value;
                foreach (var m in instance.musicSources) m.mute = !value;
            }
        }

        /// <summary>Công tắc "Hiệu ứng âm thanh" (popup Cài đặt): tắt = không phát tiếng hiệu ứng / click.</summary>
        public static bool SfxOn
        {
            get => instance ? instance.sfxOn : PlayerPrefs.GetInt(SfxOnKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(SfxOnKey, value ? 1 : 0);
                if (!instance) return;
                instance.sfxOn = value;
                if (!value) { instance.sfxSource.Stop(); instance.uiSource.Stop(); }
            }
        }

        public static float MusicVolume
        {
            get => instance ? instance.musicVolume : 0f;
            set
            {
                if (!instance) return;
                instance.musicVolume = Mathf.Clamp01(value);
                instance.musicSources[instance.activeMusic].volume = instance.musicVolume;
                PlayerPrefs.SetFloat(MusicVolumeKey, instance.musicVolume);
            }
        }

        public static float SfxVolume
        {
            get => instance ? instance.sfxVolume : 0f;
            set
            {
                if (!instance) return;
                instance.sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SfxVolumeKey, instance.sfxVolume);
            }
        }

        // ---------- Nội bộ ----------

        void Update()
        {
            TapAnywhereSound();
#if UNITY_EDITOR
            EditorVolumeSync();
#endif
        }

        // Chạm rồi NHẢ TAY ở bất kỳ đâu (map, khoảng trống, panel...) thì phát tiếng click như nút.
        // Kéo map / zoom 2 ngón thì không kêu. Nút đã có ButtonClickSound/ButtonJuice thì nút tự phát
        // (ngay lúc chạm), ở đây bỏ qua để không kêu 2 lần.
        static readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        bool tapTracking;
        Vector2 tapStart;

        void TapAnywhereSound()
        {
            var touch = Touchscreen.current;
            var mouse = Mouse.current;
            bool usingTouch = touch != null && (touch.primaryTouch.press.wasPressedThisFrame || touch.primaryTouch.press.isPressed || touch.primaryTouch.press.wasReleasedThisFrame);

            // Bắt đầu chạm
            bool down = usingTouch ? touch.primaryTouch.press.wasPressedThisFrame : mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (down)
            {
                tapStart = usingTouch ? touch.primaryTouch.position.ReadValue() : mouse.position.ReadValue();
                tapTracking = !OverSoundButton(tapStart);
                return;
            }
            if (!tapTracking) return;

            Vector2 pos = usingTouch ? touch.primaryTouch.position.ReadValue() : mouse != null ? mouse.position.ReadValue() : tapStart;
            float slop = Mathf.Max(12f, Screen.dpi * 0.1f);                     // ~2.5mm: lệch hơn = đang kéo
            if ((pos - tapStart).sqrMagnitude > slop * slop || (usingTouch && TouchCount(touch) > 1))
            {
                tapTracking = false;                                             // kéo map hoặc zoom 2 ngón
                return;
            }

            bool up = usingTouch ? touch.primaryTouch.press.wasReleasedThisFrame : mouse != null && mouse.leftButton.wasReleasedThisFrame;
            if (up)
            {
                tapTracking = false;
                PlayClick();
            }
        }

        static int TouchCount(Touchscreen ts)
        {
            int n = 0;
            foreach (var t in ts.touches) if (t.press.isPressed) n++;
            return n;
        }

        static bool OverSoundButton(Vector2 pos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            uiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = pos }, uiHits);
            if (uiHits.Count == 0) return false;
            var btn = uiHits[0].gameObject.GetComponentInParent<Button>();
            return btn != null && (btn.GetComponent<UI.ButtonClickSound>() != null || btn.GetComponent<UI.ButtonJuice>() != null);
        }

#if UNITY_EDITOR
        // Trong Editor: kéo Music/Sfx Volume ở AudioLibrary lúc đang Play thì nghe thay đổi ngay.
        float lastLibMusic = -1f, lastLibSfx = -1f;
        void EditorVolumeSync()
        {
            if (library == null) return;
            if (lastLibMusic < 0f) { lastLibMusic = library.musicVolume; lastLibSfx = library.sfxVolume; return; }
            if (!Mathf.Approximately(lastLibMusic, library.musicVolume))
            {
                lastLibMusic = library.musicVolume;
                musicVolume = lastLibMusic;
                if (crossfade == null) musicSources[activeMusic].volume = musicVolume;
            }
            if (!Mathf.Approximately(lastLibSfx, library.sfxVolume))
            {
                lastLibSfx = library.sfxVolume;
                sfxVolume = lastLibSfx;
            }
        }
#endif

        IEnumerator Crossfade(AudioClip clip)
        {
            float duration = library != null ? Mathf.Max(0.01f, library.musicCrossfade) : 1f;
            var from = musicSources[activeMusic];
            activeMusic = 1 - activeMusic;
            var to = musicSources[activeMusic];

            to.clip = clip;
            to.volume = 0f;
            if (clip != null) to.Play();

            float fromStart = from.volume;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                from.volume = Mathf.Lerp(fromStart, 0f, k);
                to.volume = Mathf.Lerp(0f, musicVolume, k);
                yield return null;
            }
            from.Stop();
            from.clip = null;
            to.volume = musicVolume;
            crossfade = null;
        }
    }
}
