using UnityEditor;
using UnityEditor.SceneManagement;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Bấm Play trong Unity luôn bắt đầu từ Main Menu (giống khi mở game trên điện thoại),
    /// dù đang mở cảnh nào. Tắt/bật ở menu "Làng Cổ/Play luôn bắt đầu từ Main Menu".
    /// </summary>
    [InitializeOnLoad]
    public static class LangCoPlayFromMenu
    {
        const string MenuPath = "Làng Cổ/Play luôn bắt đầu từ Main Menu";
        const string PrefKey = "LangCo.PlayFromMenu";
        const string MainMenuPath = "Assets/Scenes/MainMenu.unity";

        static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        static LangCoPlayFromMenu() => EditorApplication.delayCall += Apply;

        static void Apply()
        {
            EditorSceneManager.playModeStartScene = Enabled
                ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuPath)
                : null;
        }

        [MenuItem(MenuPath, false, 100)]
        static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
