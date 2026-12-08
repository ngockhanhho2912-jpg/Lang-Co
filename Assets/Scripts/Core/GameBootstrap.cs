using UnityEngine;
using UnityEngine.Rendering;

namespace LangCo
{
    /// <summary>Cài đặt chung cho bản chạy trên điện thoại.</summary>
    static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            // Tắt bảng gỡ lỗi Rendering Debugger của URP (bật nhầm bằng Ctrl+Backspace
            // hoặc chạm 3 ngón 2 lần). Bảng này vẽ thống kê mỗi frame nên rất tốn hiệu năng.
            DebugManager.instance.enableRuntimeUI = false;
            DebugManager.instance.displayRuntimeUI = false;
        }
    }
}
