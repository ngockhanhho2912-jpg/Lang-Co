using UnityEngine;
using UnityEngine.UI;

namespace LangCo.UI
{
    /// <summary>Main Menu: bấm CHƠI thì qua màn Loading rồi vào Game.</summary>
    public class MainMenuController : MonoBehaviour
    {
        public Button playButton;

        void Awake()
        {
            if (playButton != null) playButton.onClick.AddListener(OnPlay);
            // Nền: cây đung đưa theo nhịp nhạc + bóng mây trôi (không cần dựng lại scene)
            var bg = transform.Find("BackgroundRoot/Background");
            if (bg != null && bg.GetComponent<MenuBackgroundFx>() == null) bg.gameObject.AddComponent<MenuBackgroundFx>();
            if (bg != null && bg.GetComponent<MenuWalkers>() == null) bg.gameObject.AddComponent<MenuWalkers>(); // dân làng đi lại
        }

        void OnPlay()
        {
            playButton.interactable = false;
            SceneLoader.LoadWithLoadingScreen(SceneNames.Game);
        }
    }
}
