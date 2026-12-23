using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class PlayModeStartSceneSetup
{
    const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

    static PlayModeStartSceneSetup()
    {
        EditorApplication.delayCall += ApplyStartScene;
    }

    static void ApplyStartScene()
    {
        SceneAsset startScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath);
        if (startScene != null)
        {
            EditorSceneManager.playModeStartScene = startScene;
        }
    }
}
