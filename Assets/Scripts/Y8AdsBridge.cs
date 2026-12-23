using System;
using System.Runtime.InteropServices;
using UnityEngine;

// Bridges Unity C# (WeaponUnlockManager / WeaponShop) with Y8 Minimal SDK 2.0 on WebGL.
public class Y8AdsBridge : MonoBehaviour
{
    public static Y8AdsBridge Instance { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    static extern void Y8_ShowRewardedAd(string adName, string gameObjectName);

    [DllImport("__Internal")]
    static extern void Y8_ShowMidgameAd(string adType, string adName, string gameObjectName);
#endif

    Action pendingRewardedCallback;
    Action<string> pendingRewardedDismissedCallback;
    Action pendingMidgameCallback;

    float savedTimeScale = 1f;
    bool savedAudioPaused;
    bool adActive;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("Y8AdsBridge");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<Y8AdsBridge>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

#if UNITY_WEBGL && !UNITY_EDITOR
        WeaponUnlockManager.OnWatchAdRequested = HandleWeaponRewardedAdRequest;
#endif
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (WeaponUnlockManager.OnWatchAdRequested == HandleWeaponRewardedAdRequest)
                WeaponUnlockManager.OnWatchAdRequested = null;
#endif
            Instance = null;
        }
    }

    void HandleWeaponRewardedAdRequest(int weaponIndex, Action onRewarded)
    {
        var def = WeaponUnlockManager.GetDefinition(weaponIndex);
        string adName = def != null ? "unlock-" + def.displayName.ToLowerInvariant() : "unlock-weapon";
        ShowRewardedAd(adName, onRewarded, reason =>
        {
            if (WeaponShop.Instance != null)
            {
                string msg = reason == "dismissed"
                    ? "Ad skipped. Watch the full ad to unlock the weapon."
                    : "Ad unavailable right now. Try again in a moment.";
                WeaponShop.Instance.SetStatus(msg);
            }
        });
    }

    public static void ShowRewardedAd(string adName, Action onRewarded, Action<string> onDismissed = null)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (Instance == null) AutoInitialize();
        Instance.pendingRewardedCallback = onRewarded;
        Instance.pendingRewardedDismissedCallback = onDismissed;
        Y8_ShowRewardedAd(string.IsNullOrEmpty(adName) ? "reward" : adName, Instance.gameObject.name);
#else
        onRewarded?.Invoke();
#endif
    }

    public static void ShowMidgameAd(string adType, string adName, Action onDone)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (Instance == null) AutoInitialize();
        Instance.pendingMidgameCallback = onDone;
        Y8_ShowMidgameAd(
            string.IsNullOrEmpty(adType) ? "next" : adType,
            string.IsNullOrEmpty(adName) ? "level-complete" : adName,
            Instance.gameObject.name);
#else
        onDone?.Invoke();
#endif
    }

    // Called from Y8Ads.jslib via SendMessage
    public void OnY8BeforeAd(string _)
    {
        if (adActive) return;
        adActive = true;
        savedTimeScale = Time.timeScale;
        savedAudioPaused = AudioListener.pause;
        Time.timeScale = 0f;
        AudioListener.pause = true;
    }

    // Called from Y8Ads.jslib via SendMessage
    public void OnY8AfterAd(string _)
    {
        if (!adActive) return;
        adActive = false;
        Time.timeScale = savedTimeScale;
        AudioListener.pause = savedAudioPaused;
    }

    // Called from Y8Ads.jslib via SendMessage
    public void OnY8RewardViewed(string _)
    {
        OnY8AfterAd(string.Empty);
        Action cb = pendingRewardedCallback;
        pendingRewardedCallback = null;
        pendingRewardedDismissedCallback = null;
        cb?.Invoke();
    }

    // Called from Y8Ads.jslib via SendMessage
    public void OnY8RewardDismissed(string reason)
    {
        OnY8AfterAd(string.Empty);
        Action<string> cb = pendingRewardedDismissedCallback;
        pendingRewardedCallback = null;
        pendingRewardedDismissedCallback = null;
        cb?.Invoke(reason);
    }

    // Called from Y8Ads.jslib via SendMessage
    public void OnY8MidgameDone(string _)
    {
        OnY8AfterAd(string.Empty);
        Action cb = pendingMidgameCallback;
        pendingMidgameCallback = null;
        cb?.Invoke();
    }
}
