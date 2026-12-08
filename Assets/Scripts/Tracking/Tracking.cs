using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Firebase;
using Firebase.Analytics;
using Firebase.Extensions;
using UnityEngine;

namespace LangCo.Analytics
{
    /// <summary>
    /// Lớp gửi sự kiện lên Firebase Analytics cho game Làng Cổ.
    /// Mọi sự kiện trong tab "Tracking" (TRK_01 – TRK_40) được gọi qua các hàm ở Tracking.Events.cs.
    /// Sự kiện gọi trước khi Firebase khởi tạo xong sẽ được xếp hàng và gửi sau.
    /// </summary>
    public static partial class Tracking
    {
        /// <summary>Firebase đã sẵn sàng nhận sự kiện.</summary>
        public static bool IsReady { get; private set; }

        /// <summary>Bật để in mọi sự kiện ra Console (nên bật khi test, tắt khi phát hành).</summary>
        public static bool VerboseLog = Debug.isDebugBuild;

        /// <summary>Game gán hàm trả về level hiện tại. Mọi sự kiện tự có tham số player_level.</summary>
        public static Func<int> PlayerLevelProvider;

        /// <summary>Game gán đối tượng cung cấp số dư và chỉ số làng (dùng cho daily_snapshot, session_return).</summary>
        public static ITrackingState State;

        const int MaxQueued = 300;
        const int MaxParams = 25;
        const int MaxNameLength = 40;
        const int MaxStringValue = 100;
        const int MaxUserPropName = 24;
        const int MaxUserPropValue = 36;
        const string GlobalLevelParam = "player_level";

        static readonly Regex NamePattern = new Regex("^[A-Za-z][A-Za-z0-9_]*$");
        static readonly string[] ReservedPrefixes = { "firebase_", "google_", "ga_" };
        static readonly HashSet<string> ReservedEvents = new HashSet<string>
        {
            "ad_activeview", "ad_click", "ad_exposure", "ad_query", "ad_reward", "adunit_exposure",
            "app_background", "app_clear_data", "app_exception", "app_remove", "app_store_refund",
            "app_store_subscription_cancel", "app_store_subscription_convert", "app_store_subscription_renew",
            "app_update", "app_upgrade", "dynamic_link_app_open", "dynamic_link_app_update",
            "dynamic_link_first_open", "error", "first_open", "first_visit", "in_app_purchase",
            "notification_dismiss", "notification_foreground", "notification_open", "notification_receive",
            "os_update", "session_start", "session_start_with_rollout", "user_engagement", "screen_view"
        };

        struct PendingEvent
        {
            public string Name;
            public TParam[] Params;
        }

        struct PendingUserProp
        {
            public string Name;
            public string Value;
        }

        static readonly Queue<PendingEvent> pendingEvents = new Queue<PendingEvent>();
        static readonly Queue<PendingUserProp> pendingUserProps = new Queue<PendingUserProp>();
        static bool initStarted;

        /// <summary>
        /// Gọi một lần khi game mở (TrackingSession tự gọi). An toàn khi gọi nhiều lần.
        /// </summary>
        public static void Init(Action<bool> onDone = null)
        {
            if (initStarted)
            {
                onDone?.Invoke(IsReady);
                return;
            }
            initStarted = true;

            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                bool ok = !task.IsFaulted && !task.IsCanceled && task.Result == DependencyStatus.Available;
                if (ok)
                {
                    FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
                    IsReady = true;
                    Flush();
                }
                else
                {
                    Debug.LogError("[Tracking] Firebase chưa sẵn sàng: " +
                                   (task.IsFaulted ? task.Exception?.ToString() : task.Result.ToString()));
                }
                onDone?.Invoke(ok);
            });
        }

        // ------------------------------------------------------------------
        // Tham số
        // ------------------------------------------------------------------

        /// <summary>Một tham số sự kiện. Dùng P("ten", giaTri) để tạo.</summary>
        public readonly struct TParam
        {
            public readonly string Name;
            public readonly int Kind; // 0 = long, 1 = double, 2 = string
            public readonly long LongValue;
            public readonly double DoubleValue;
            public readonly string StringValue;

            public TParam(string name, long v) { Name = name; Kind = 0; LongValue = v; DoubleValue = 0; StringValue = null; }
            public TParam(string name, double v) { Name = name; Kind = 1; LongValue = 0; DoubleValue = v; StringValue = null; }
            public TParam(string name, string v) { Name = name; Kind = 2; LongValue = 0; DoubleValue = 0; StringValue = v ?? ""; }

            public Parameter ToFirebase()
            {
                switch (Kind)
                {
                    case 0: return new Parameter(Name, LongValue);
                    case 1: return new Parameter(Name, DoubleValue);
                    default: return new Parameter(Name, StringValue);
                }
            }

            public override string ToString()
            {
                switch (Kind)
                {
                    case 0: return Name + "=" + LongValue;
                    case 1: return Name + "=" + DoubleValue.ToString("0.##");
                    default: return Name + "=\"" + StringValue + "\"";
                }
            }
        }

        public static TParam P(string name, long v) { return new TParam(name, v); }
        public static TParam P(string name, int v) { return new TParam(name, (long)v); }
        public static TParam P(string name, double v) { return new TParam(name, Math.Round(v, 2)); }
        public static TParam P(string name, float v) { return new TParam(name, Math.Round((double)v, 2)); }
        public static TParam P(string name, bool v) { return new TParam(name, v ? 1L : 0L); }
        public static TParam P(string name, string v) { return new TParam(name, v); }

        // ------------------------------------------------------------------
        // Gửi sự kiện
        // ------------------------------------------------------------------

        /// <summary>
        /// Gửi một sự kiện. Tự thêm player_level, kiểm tra tên và giới hạn của Firebase.
        /// Nên dùng các hàm có sẵn ở Tracking.Events.cs thay vì gọi trực tiếp.
        /// </summary>
        public static void Log(string eventName, params TParam[] parameters)
        {
            if (!ValidateEventName(eventName)) return;

            var list = new List<TParam>(parameters.Length + 1);
            bool hasLevel = false;
            foreach (var p in parameters)
            {
                if (!ValidateParamName(eventName, p.Name)) continue;
                if (p.Name == GlobalLevelParam) hasLevel = true;
                if (p.Kind == 2 && p.StringValue.Length > MaxStringValue)
                {
                    Debug.LogWarning("[Tracking] " + eventName + "." + p.Name + " dài quá 100 ký tự, đã cắt bớt.");
                    list.Add(new TParam(p.Name, p.StringValue.Substring(0, MaxStringValue)));
                }
                else
                {
                    list.Add(p);
                }
            }

            if (!hasLevel && PlayerLevelProvider != null)
            {
                list.Add(new TParam(GlobalLevelParam, (long)PlayerLevelProvider()));
            }

            if (list.Count > MaxParams)
            {
                Debug.LogError("[Tracking] " + eventName + " có " + list.Count + " tham số, Firebase chỉ nhận 25. Đã bỏ phần thừa.");
                list.RemoveRange(MaxParams, list.Count - MaxParams);
            }

            var ev = new PendingEvent { Name = eventName, Params = list.ToArray() };

            if (VerboseLog)
            {
                Debug.Log("[Tracking] " + eventName + " { " + string.Join(", ", Array.ConvertAll(ev.Params, x => x.ToString())) + " }");
            }

            if (!IsReady)
            {
                if (pendingEvents.Count >= MaxQueued) pendingEvents.Dequeue();
                pendingEvents.Enqueue(ev);
                return;
            }

            Send(ev);
        }

        /// <summary>Đặt thuộc tính người dùng (tối đa 25 thuộc tính, tên ≤ 24 ký tự, giá trị ≤ 36 ký tự).</summary>
        public static void SetUserProperty(string name, string value)
        {
            if (string.IsNullOrEmpty(name) || name.Length > MaxUserPropName || !NamePattern.IsMatch(name))
            {
                Debug.LogError("[Tracking] Tên user property không hợp lệ: " + name);
                return;
            }
            if (value != null && value.Length > MaxUserPropValue) value = value.Substring(0, MaxUserPropValue);

            if (!IsReady)
            {
                pendingUserProps.Enqueue(new PendingUserProp { Name = name, Value = value });
                return;
            }
            FirebaseAnalytics.SetUserProperty(name, value);
        }

        /// <summary>Gắn mã người chơi của game (nếu có hệ thống tài khoản). Không dùng email hay số điện thoại.</summary>
        public static void SetUserId(string playerId)
        {
            if (!IsReady)
            {
                pendingUserProps.Enqueue(new PendingUserProp { Name = null, Value = playerId });
                return;
            }
            FirebaseAnalytics.SetUserId(playerId);
        }

        static void Send(PendingEvent ev)
        {
            try
            {
                if (ev.Params.Length == 0)
                {
                    FirebaseAnalytics.LogEvent(ev.Name);
                    return;
                }
                var fps = new Parameter[ev.Params.Length];
                for (int i = 0; i < ev.Params.Length; i++) fps[i] = ev.Params[i].ToFirebase();
                FirebaseAnalytics.LogEvent(ev.Name, fps);
            }
            catch (Exception e)
            {
                Debug.LogError("[Tracking] Lỗi gửi " + ev.Name + ": " + e);
            }
        }

        static void Flush()
        {
            while (pendingUserProps.Count > 0)
            {
                var up = pendingUserProps.Dequeue();
                if (up.Name == null) FirebaseAnalytics.SetUserId(up.Value);
                else FirebaseAnalytics.SetUserProperty(up.Name, up.Value);
            }
            while (pendingEvents.Count > 0) Send(pendingEvents.Dequeue());
        }

        static bool ValidateEventName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || !NamePattern.IsMatch(name))
            {
                Debug.LogError("[Tracking] Tên sự kiện không hợp lệ: " + name);
                return false;
            }
            if (ReservedEvents.Contains(name) || HasReservedPrefix(name))
            {
                Debug.LogError("[Tracking] Tên sự kiện bị Firebase giữ chỗ: " + name);
                return false;
            }
            return true;
        }

        static bool ValidateParamName(string eventName, string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || !NamePattern.IsMatch(name) || HasReservedPrefix(name))
            {
                Debug.LogError("[Tracking] Tên tham số không hợp lệ ở " + eventName + ": " + name);
                return false;
            }
            return true;
        }

        static bool HasReservedPrefix(string name)
        {
            foreach (var pre in ReservedPrefixes)
            {
                if (name.StartsWith(pre, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Thời gian
        // ------------------------------------------------------------------

        /// <summary>Giây Unix hiện tại (UTC).</summary>
        public static long NowUnix()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        /// <summary>Ngày theo giờ Việt Nam (UTC+7), dạng yyyyMMdd. Khớp giờ làm mới nhiệm vụ hàng ngày (0:00).</summary>
        public static int VietnamDayKey(long unixSeconds)
        {
            var vn = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToOffset(TimeSpan.FromHours(7));
            return vn.Year * 10000 + vn.Month * 100 + vn.Day;
        }
    }
}
