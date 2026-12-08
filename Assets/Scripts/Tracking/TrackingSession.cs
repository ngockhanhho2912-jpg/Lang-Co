using UnityEngine;

namespace LangCo.Analytics
{
    /// <summary>
    /// Đặt component này lên một GameObject trong scene đầu tiên (ví dụ Bootstrap).
    /// Nó khởi tạo Firebase và tự gửi:
    ///   TRK_03 play_session_end, TRK_04 login_streak, TRK_05 session_return,
    ///   TRK_11 + TRK_20 daily_snapshot, và cộng thời gian chơi cho level_up.
    /// Thời gian chỉ tính lúc game đang mở trên màn hình.
    /// </summary>
    public class TrackingSession : MonoBehaviour
    {
        const string PrefLastPause = "trk_last_pause";
        const string PrefDay = "trk_day";
        const string PrefStreak = "trk_streak";
        const string PrefSessionsToday = "trk_sessions_today";
        const string PrefPlayToday = "trk_play_today";
        const string PrefSnapshot = "trk_snapshot";

        [System.Serializable]
        class Snapshot
        {
            public int day;
            public long coin, gold, shovel, population, happiness, jobs;
        }

        static TrackingSession instance;

        bool inSession;
        double sessionSeconds;
        double playSecondsToday;
        int sessionsToday;
        float saveTimer;
        float dayCheckTimer;

        void Awake()
        {
            if (instance != null)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            Tracking.Init();
        }

        void Start()
        {
            BeginSession();
        }

        void Update()
        {
            if (!inSession) return;
            Tracking.TickTiles(false);

            float dt = Time.unscaledDeltaTime;
            sessionSeconds += dt;
            playSecondsToday += dt;
            TrackingLevelStats.Current.playSeconds += dt;

            saveTimer += dt;
            if (saveTimer >= 30f)
            {
                saveTimer = 0f;
                SaveProgress();
            }

            dayCheckTimer += dt;
            if (dayCheckTimer >= 60f)
            {
                dayCheckTimer = 0f;
                RollDayIfNeeded(true);
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) EndSession();
            else BeginSession();
        }

        void OnApplicationFocus(bool focused)
        {
            // Trên điện thoại, kéo thanh thông báo hay hiện hộp thoại mua hàng cũng làm mất focus,
            // còn trong Editor thì mỗi lần bấm sang cửa sổ khác. Không tính những lần đó là hết phiên.
            // Phiên trên điện thoại chỉ kết thúc khi game vào nền (OnApplicationPause).
            if (Application.isMobilePlatform || Application.isEditor) return;

            if (!focused) EndSession();
            else BeginSession();
        }

        void OnApplicationQuit()
        {
            EndSession();
        }

        void BeginSession()
        {
            if (inSession) return;
            inSession = true;
            sessionSeconds = 0;

            long now = Tracking.NowUnix();
            string lastPause = PlayerPrefs.GetString(PrefLastPause, "");

            RollDayIfNeeded(false);

            sessionsToday = PlayerPrefs.GetInt(PrefSessionsToday, 0) + 1;
            playSecondsToday = PlayerPrefs.GetFloat(PrefPlayToday, 0f);
            PlayerPrefs.SetInt(PrefSessionsToday, sessionsToday);

            if (!string.IsNullOrEmpty(lastPause))
            {
                double offlineMin = (now - long.Parse(lastPause)) / 60.0;
                int pending = Tracking.State != null ? Tracking.State.PendingHelpWaves : -1;
                Tracking.SessionReturn(offlineMin, pending);
            }
        }

        void EndSession()
        {
            if (!inSession) return;
            inSession = false;
            Tracking.TickTiles(true);

            if (sessionSeconds >= 1.0)
            {
                Tracking.PlaySessionEnd(sessionSeconds, sessionsToday, playSecondsToday);
            }

            PlayerPrefs.SetString(PrefLastPause, Tracking.NowUnix().ToString());
            SaveSnapshotFromState();
            SaveProgress();
        }

        void SaveProgress()
        {
            PlayerPrefs.SetFloat(PrefPlayToday, (float)playSecondsToday);
            TrackingLevelStats.Save();
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Sang ngày mới (giờ Việt Nam): gửi số dư cuối ngày hôm trước, cập nhật chuỗi đăng nhập,
        /// đặt lại số phiên và thời gian chơi trong ngày.
        /// live = true khi người chơi đang chơi qua 0:00: lấy số dư ngay lúc đó.
        /// </summary>
        void RollDayIfNeeded(bool live)
        {
            int today = Tracking.VietnamDayKey(Tracking.NowUnix());
            int lastDay = PlayerPrefs.GetInt(PrefDay, 0);
            if (today == lastDay) return;

            if (lastDay != 0)
            {
                if (live) SaveSnapshotFromState(lastDay);
                SendSavedSnapshot();
            }

            int streak = PlayerPrefs.GetInt(PrefStreak, 0);
            streak = (lastDay != 0 && IsYesterday(lastDay, today)) ? streak + 1 : 1;
            PlayerPrefs.SetInt(PrefStreak, streak);
            Tracking.LoginStreak(streak);

            PlayerPrefs.SetInt(PrefDay, today);
            PlayerPrefs.SetInt(PrefSessionsToday, live ? 1 : 0);
            PlayerPrefs.SetFloat(PrefPlayToday, 0f);
            playSecondsToday = 0;
            sessionsToday = live ? 1 : 0;
            PlayerPrefs.Save();
        }

        void SaveSnapshotFromState(int dayOverride = 0)
        {
            var st = Tracking.State;
            if (st == null) return;
            var snap = new Snapshot
            {
                day = dayOverride != 0 ? dayOverride : Tracking.VietnamDayKey(Tracking.NowUnix()),
                coin = st.Coin,
                gold = st.Gold,
                shovel = st.Shovel,
                population = st.Population,
                happiness = st.Happiness,
                jobs = st.Jobs
            };
            PlayerPrefs.SetString(PrefSnapshot, JsonUtility.ToJson(snap));
        }

        void SendSavedSnapshot()
        {
            string json = PlayerPrefs.GetString(PrefSnapshot, "");
            if (string.IsNullOrEmpty(json)) return;
            var s = JsonUtility.FromJson<Snapshot>(json);
            if (s == null) return;
            Tracking.DailySnapshot(s.day, s.coin, s.gold, s.shovel, s.population, s.happiness, s.jobs);
            PlayerPrefs.DeleteKey(PrefSnapshot);
        }

        static bool IsYesterday(int lastDay, int today)
        {
            var last = new System.DateTime(lastDay / 10000, lastDay / 100 % 100, lastDay % 100);
            var now = new System.DateTime(today / 10000, today / 100 % 100, today % 100);
            return (now - last).TotalDays == 1;
        }
    }
}
