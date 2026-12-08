using UnityEditor;

namespace LangCo.EditorTools
{
    /// <summary>
    /// Khi code thay đổi trong lúc đang Play, đợi DỪNG game rồi mới biên dịch lại.
    /// (Biên dịch giữa lúc Play làm mất trạng thái game → tự lưu có thể ghi đè mất công trình.)
    /// Edit → Preferences → General → Script Changes While Playing = Recompile After Finished Playing.
    /// </summary>
    [InitializeOnLoad]
    static class LangCoPlayModeSafety
    {
        const string Key = "ScriptCompilationDuringPlay"; // 0 = Recompile And Continue, 1 = After Finished Playing, 2 = Stop Playing

        static LangCoPlayModeSafety()
        {
            if (EditorPrefs.GetInt(Key, 0) == 0) EditorPrefs.SetInt(Key, 1);
        }
    }
}
