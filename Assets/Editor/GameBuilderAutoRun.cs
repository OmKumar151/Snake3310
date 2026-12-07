using System.IO;
using UnityEditor;

/// <summary>
/// Builds the game once, automatically, the first time Unity finds that the
/// MainMenu / Game scenes don't exist yet (e.g. right after this code arrives).
/// After that, use Snake3310 > Build Game to rebuild.
/// </summary>
[InitializeOnLoad]
internal static class GameBuilderAutoRun
{
    private const string DoneKey = "Snake3310.AutoBuildTried";

    static GameBuilderAutoRun()
    {
        EditorApplication.delayCall += TryRun;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += TryRun;
        };
    }

    private static void TryRun()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return; // tried again when play mode ends

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryRun;
            return;
        }

        if (File.Exists(GameBuilder.MenuScenePath) && File.Exists(GameBuilder.GameScenePath))
            return;

        // Only once per editor session, so cancelling the save prompt doesn't loop.
        if (SessionState.GetBool(DoneKey, false))
            return;
        SessionState.SetBool(DoneKey, true);

        GameBuilder.Build(auto: true);
    }
}
