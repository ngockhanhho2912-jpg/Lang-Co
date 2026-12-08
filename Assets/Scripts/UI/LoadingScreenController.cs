using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LangCo.UI
{
    /// <summary>
    /// Màn Loading: tải scene đích ở chế độ nền, thanh tiến trình chạy theo tiến độ thật.
    /// Luôn hiện ít nhất minDuration giây để người chơi kịp thấy animation.
    /// </summary>
    public class LoadingScreenController : MonoBehaviour
    {
        public LoadingBar bar;
        [Tooltip("Thời gian hiển thị tối thiểu (giây)")]
        public float minDuration = 2f;
        [Tooltip("Tốc độ tối đa thanh chạy (phần/giây)")]
        public float fillSpeed = 0.8f;
        [Tooltip("Dừng lại bao lâu khi thanh đầy trước khi chuyển cảnh")]
        public float holdAtFull = 0.35f;

        IEnumerator Start()
        {
            string target = SceneLoader.ConsumePendingScene(SceneNames.Game);
            if (!Application.CanStreamedLevelBeLoaded(target))
            {
                Debug.LogError($"[Loading] Scene '{target}' chưa có trong Build Settings.");
                yield break;
            }

            bar.SetProgress(0f);
            yield return null; // vẽ 1 frame trước khi bắt đầu tải

            var op = SceneManager.LoadSceneAsync(target);
            op.allowSceneActivation = false;

            float elapsed = 0f, shown = 0f;
            while (shown < 1f)
            {
                elapsed += Time.unscaledDeltaTime;
                float real = Mathf.Clamp01(op.progress / 0.9f); // Unity dừng ở 0.9 khi chờ kích hoạt
                float timeCap = Mathf.Clamp01(elapsed / minDuration);
                shown = Mathf.MoveTowards(shown, Mathf.Min(real, timeCap), fillSpeed * Time.unscaledDeltaTime);
                bar.SetProgress(shown);
                yield return null;
            }

            AudioManager.PlayLoadingComplete();
            yield return new WaitForSecondsRealtime(holdAtFull);
            yield return ScreenFader.Instance.FadeOut(SceneLoader.FadeOutDuration);
            op.allowSceneActivation = true;
        }
    }
}
