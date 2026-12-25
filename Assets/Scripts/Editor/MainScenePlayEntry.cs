using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

// Choose the entry point before Play so gameplay never runs behind the menu.
[InitializeOnLoad]
internal static class MainScenePlayEntry
{
    private const string MenuPath = "Assets/Scenes/MainMenu.unity";
    private const string OwnsEntry = "MineVR.MainScenePlayEntry.OwnsEntry";

    static MainScenePlayEntry()
    {
        EditorApplication.delayCall += Refresh;
        EditorSceneManager.activeSceneChangedInEditMode += (_, next) => SetEntry(next);
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                Refresh();
        };
    }

    private static void Refresh()
    {
        SetEntry(SceneManager.GetActiveScene());
    }

    private static void SetEntry(Scene scene)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        var current = EditorSceneManager.playModeStartScene;
        if (scene.path is "Assets/Scenes/Tutorial.unity" or "Assets/Scenes/Lobby.unity"
            or "Assets/Scenes/Level1.unity" or "Assets/Scenes/Level2.unity" or "Assets/Scenes/Level3.unity")
        {
            // Leave any explicitly configured editor startup scene alone.
            if (current != null) return;
            var menu = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuPath);
            if (menu == null) return;
            EditorSceneManager.playModeStartScene = menu;
            SessionState.SetBool(OwnsEntry, true);
        }
        else if (SessionState.GetBool(OwnsEntry, false))
        {
            if (current != null && AssetDatabase.GetAssetPath(current) == MenuPath)
                EditorSceneManager.playModeStartScene = null;
            SessionState.EraseBool(OwnsEntry);
        }
    }
}
