using UnityEngine;
using UnityEngine.SceneManagement;

// RuntimeInitializeOnLoadMethod only fires once per play session, so loading a
// scene again (Restart Run, main menu -> Play) would leave GameUI without its
// managers. This bootstrap re-adds them for every gameplay scene load.
static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Bootstrap(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Bootstrap(scene);
    }

    static void Bootstrap(Scene scene)
    {
        if (scene.name == "MainMenu") return;

        GameObject gameUI = GameObject.Find("GameUI");
        if (gameUI == null) return;

        // Without a GraphicRaycaster the canvas never receives pointer events,
        // so shop/pause/respawn buttons look alive but cannot be clicked.
        if (gameUI.GetComponent<UnityEngine.UI.GraphicRaycaster>() == null)
            gameUI.AddComponent<UnityEngine.UI.GraphicRaycaster>();

        if (gameUI.GetComponent<GameUIStateManager>() == null) gameUI.AddComponent<GameUIStateManager>();
        if (gameUI.GetComponent<PauseMenu>() == null) gameUI.AddComponent<PauseMenu>();
        if (gameUI.GetComponent<GameFlowManager>() == null) gameUI.AddComponent<GameFlowManager>();
        if (gameUI.GetComponent<WeaponShop>() == null) gameUI.AddComponent<WeaponShop>();
        if (gameUI.GetComponent<ScoreManager>() == null) gameUI.AddComponent<ScoreManager>();
        if (gameUI.GetComponent<MinimapHUD>() == null) gameUI.AddComponent<MinimapHUD>();
    }
}
