using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LangCo
{
    /// <summary>
    /// Chuyển scene có hiệu ứng mờ dần.
    /// LoadWithLoadingScreen: đi qua màn Loading (thanh tiến trình chạy theo tiến độ tải thật).
    /// LoadDirect: chỉ mờ dần rồi chuyển thẳng.
    /// </summary>
    public static class SceneLoader
    {
        public const float FadeOutDuration = 0.4f;

        static string pendingScene;
        static bool busy;

        public static bool IsBusy => busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pendingScene = null;
            busy = false;
        }

        public static void LoadWithLoadingScreen(string targetScene)
        {
            if (busy) return;
            pendingScene = targetScene;
            Begin(SceneNames.Loading);
        }

        public static void LoadDirect(string scene)
        {
            if (busy) return;
            Begin(scene);
        }

        /// <summary>Màn Loading gọi hàm này để biết cần tải scene nào.</summary>
        public static string ConsumePendingScene(string fallback)
        {
            string scene = string.IsNullOrEmpty(pendingScene) ? fallback : pendingScene;
            pendingScene = null;
            return scene;
        }

        static void Begin(string scene)
        {
            busy = true;
            ScreenFader.Instance.StartCoroutine(FadeAndLoad(scene));
        }

        static IEnumerator FadeAndLoad(string scene)
        {
            yield return ScreenFader.Instance.FadeOut(FadeOutDuration);
            SceneManager.LoadScene(scene);
            busy = false;
        }
    }
}
