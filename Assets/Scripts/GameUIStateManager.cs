using System;
using System.Collections;
using UnityEngine;

public enum GameUIState
{
    Playing,
    Paused,
    Dead,
    Victory
}

// Single owner of time scale, cursor lock and input gating.
// Pause menu, death shop and victory screen all go through this class,
// so nothing else may write Time.timeScale.
[DisallowMultipleComponent]
public class GameUIStateManager : MonoBehaviour
{
    public static GameUIStateManager Instance { get; private set; }

    [Header("Death Shop")]
    [Tooltip("Seconds the death ragdoll/killcam is visible before the shop opens.")]
    public float deathShopDelay = 1.25f;
    [Tooltip("Pause audio while the game is paused (not while the death shop is open).")]
    public bool pauseAudioWhenPaused = true;

    public GameUIState State { get; private set; } = GameUIState.Playing;
    public bool ControlsEnabled => State == GameUIState.Playing;

    public static bool InputBlocked => Instance != null && Instance.State != GameUIState.Playing;

    public event Action<GameUIState> StateChanged;

    Coroutine deathRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu") return;
        if (Instance != null) return;

        GameUIStateManager existing = FindFirstObjectByType<GameUIStateManager>();
        if (existing != null)
        {
            Instance = existing;
            return;
        }

        GameObject gameUI = GameObject.Find("GameUI");
        if (gameUI == null)
        {
            GameObject canvas = GameObject.Find("Canvas");
            gameUI = canvas != null ? canvas : new GameObject("GameUI");
        }

        Instance = gameUI.AddComponent<GameUIStateManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        ApplyCursor();

        // Death now leads to the shop, so the player waits for RespawnPlayer().
        PlayerHealth health = FindFirstObjectByType<PlayerHealth>();
        if (health != null) health.autoRespawn = false;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }

    public static GameUIStateManager Ensure()
    {
        if (Instance == null) AutoInitialize();
        return Instance;
    }

    void SetState(GameUIState next)
    {
        if (State == next) return;
        State = next;
        ApplyCursor();
        AudioListener.pause = pauseAudioWhenPaused && next == GameUIState.Paused;
        if (StateChanged != null) StateChanged(next);
    }

    void ApplyCursor()
    {
        bool playing = State == GameUIState.Playing;
        Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !playing;
    }

    public void EnterPaused()
    {
        if (State != GameUIState.Playing) return;
        Time.timeScale = 0f;
        SetState(GameUIState.Paused);
    }

    public void ExitPaused()
    {
        if (State != GameUIState.Paused) return;
        Time.timeScale = 1f;
        SetState(GameUIState.Playing);
    }

    // Called by PlayerHealth when the player dies. Keeps the ragdoll/killcam
    // visible for a moment, then freezes the game and opens the shop.
    public void NotifyPlayerDied()
    {
        if (State == GameUIState.Dead) return;
        if (deathRoutine != null) StopCoroutine(deathRoutine);
        deathRoutine = StartCoroutine(OpenShopAfterDelay());
    }

    IEnumerator OpenShopAfterDelay()
    {
        float t = 0f;
        while (t < deathShopDelay)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        deathRoutine = null;

        // The player may have already respawned (auto respawn) or a victory happened.
        PlayerHealth health = FindFirstObjectByType<PlayerHealth>();
        if (health == null || !health.IsDead) yield break;

        Time.timeScale = 0f;
        SetState(GameUIState.Dead);
    }

    // Leaves the death-shop state and brings the player back.
    public void RespawnPlayer()
    {
        if (deathRoutine != null)
        {
            StopCoroutine(deathRoutine);
            deathRoutine = null;
        }

        Time.timeScale = 1f;
        SetState(GameUIState.Playing);

        PlayerHealth health = FindFirstObjectByType<PlayerHealth>();
        if (health != null) health.RespawnNow();
    }

    public bool IsVictory { get { return State == GameUIState.Victory; } }

    public void EnterVictory()
    {
        if (State == GameUIState.Victory) return;
        if (deathRoutine != null)
        {
            StopCoroutine(deathRoutine);
            deathRoutine = null;
        }
        Time.timeScale = 0f;
        SetState(GameUIState.Victory);
    }

    // Used by the victory screen and "back to main menu"; always restores globals.
    public void RestoreGlobals()
    {
        if (deathRoutine != null)
        {
            StopCoroutine(deathRoutine);
            deathRoutine = null;
        }
        Time.timeScale = 1f;
        AudioListener.pause = false;
        State = GameUIState.Playing;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
