using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Header("Score Settings")]
    [Tooltip("จำนวน Kill ที่ได้ต่อการฆ่า Enemy 1 ตัว")]
    public int pointsPerKill = 1;
    [Tooltip("รูปแบบข้อความแสดงจำนวน Kill ที่มุมขวาบน")]
    public string scorePrefix = "KILL : ";
    [Tooltip("รูปแบบข้อความนำหน้าจำนวนเงิน g ที่มุมขวาบน")]
    public string goldPrefix = "GOLD : ";
    [Tooltip("หน่วยเงินที่ต่อท้ายจำนวนเงินที่มุมขวาบน")]
    public string goldSuffix = "g";

    [Header("UI References")]
    public Text scoreText;
    public RectTransform scoreContainer;
    public Text goldText;
    public RectTransform goldContainer;

    public const string KillScorePrefKey = "totalKills";
    private static int sessionScore = 0;

    private int currentScore;
    private int killCount;
    private int lastDisplayedGold = int.MinValue;
    private float popTimer;
    private const float PopDuration = 0.22f;

    public int CurrentScore => currentScore;
    public int KillCount => killCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnGameStart()
    {
        sessionScore = 0;
        PlayerWallet.ResetToZero();
        if (PlayerPrefs.HasKey(KillScorePrefKey))
        {
            PlayerPrefs.DeleteKey(KillScorePrefKey);
            PlayerPrefs.Save();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (Instance == null)
        {
            ScoreManager existing = FindFirstObjectByType<ScoreManager>();
            if (existing != null)
            {
                Instance = existing;
            }
            else
            {
                GameObject gameUI = GameObject.Find("GameUI");
                if (gameUI != null)
                {
                    Instance = gameUI.AddComponent<ScoreManager>();
                }
            }
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        currentScore = sessionScore;
        killCount = sessionScore;

        EnsureScoreUI();
        RefreshUI();
    }

    void OnApplicationQuit()
    {
        sessionScore = 0;
        PlayerWallet.ResetToZero();
        if (PlayerPrefs.HasKey(KillScorePrefKey))
        {
            PlayerPrefs.DeleteKey(KillScorePrefKey);
            PlayerPrefs.Save();
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Update()
    {
        if (popTimer > 0f)
        {
            popTimer = Mathf.Max(0f, popTimer - Time.unscaledDeltaTime);
            if (scoreContainer != null)
            {
                float t = popTimer / PopDuration;
                float scale = 1f + 0.22f * Mathf.Sin(t * Mathf.PI);
                scoreContainer.localScale = new Vector3(scale, scale, 1f);
            }
            if (goldContainer != null)
            {
                float t = popTimer / PopDuration;
                float scale = 1f + 0.18f * Mathf.Sin(t * Mathf.PI);
                goldContainer.localScale = new Vector3(scale, scale, 1f);
            }
        }

        if (PlayerWallet.Gold != lastDisplayedGold)
        {
            RefreshUI();
        }
    }

    public static void AddKillScore(int points = 1)
    {
        if (Instance == null)
        {
            AutoInitialize();
        }
        if (Instance != null)
        {
            Instance.AddScoreInternal(points);
        }
        else
        {
            sessionScore += Mathf.Max(1, points);
        }
    }

    public void AddScoreInternal(int points)
    {
        int add = points > 0 ? points : pointsPerKill;
        sessionScore += add;
        currentScore = sessionScore;
        killCount = sessionScore;

        popTimer = PopDuration;
        RefreshUI();
    }

    public void ResetScore()
    {
        // Keep accumulated kills within the current play session, reset only on game close/start
        currentScore = sessionScore;
        killCount = sessionScore;
        popTimer = 0f;
        if (scoreContainer != null)
            scoreContainer.localScale = Vector3.one;
        if (goldContainer != null)
            goldContainer.localScale = Vector3.one;
        RefreshUI();
    }

    public void EnsureScoreUI()
    {
        Canvas targetCanvas = GetComponentInParent<Canvas>();
        if (targetCanvas == null)
        {
            GameObject gameUIGO = GameObject.Find("GameUI");
            if (gameUIGO != null) targetCanvas = gameUIGO.GetComponent<Canvas>();
        }
        if (targetCanvas == null)
        {
            targetCanvas = FindFirstObjectByType<Canvas>();
        }
        if (targetCanvas == null) return;

        Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (scoreText == null || scoreContainer == null)
        {
            Transform existingFrame = targetCanvas.transform.Find("ScoreFrame");
            if (existingFrame != null)
            {
                scoreContainer = existingFrame.GetComponent<RectTransform>();
                scoreText = existingFrame.GetComponentInChildren<Text>(true);
            }
            else
            {
                GameObject frameGO = new GameObject("ScoreFrame");
                frameGO.layer = targetCanvas.gameObject.layer;
                frameGO.transform.SetParent(targetCanvas.transform, false);

                scoreContainer = frameGO.AddComponent<RectTransform>();
                scoreContainer.anchorMin = new Vector2(1f, 1f);
                scoreContainer.anchorMax = new Vector2(1f, 1f);
                scoreContainer.pivot = new Vector2(1f, 1f);
                scoreContainer.anchoredPosition = new Vector2(-28f, -24f);
                scoreContainer.sizeDelta = new Vector2(280f, 54f);

                Image bgImage = frameGO.AddComponent<Image>();
                bgImage.color = new Color(0.08f, 0.08f, 0.10f, 0.76f);
                bgImage.raycastTarget = false;

                GameObject textGO = new GameObject("ScoreText");
                textGO.layer = targetCanvas.gameObject.layer;
                textGO.transform.SetParent(frameGO.transform, false);

                RectTransform textRT = textGO.AddComponent<RectTransform>();
                textRT.anchorMin = Vector2.zero;
                textRT.anchorMax = Vector2.one;
                textRT.offsetMin = new Vector2(16f, 4f);
                textRT.offsetMax = new Vector2(-18f, -4f);

                scoreText = textGO.AddComponent<Text>();
                if (builtinFont != null) scoreText.font = builtinFont;
                scoreText.fontStyle = FontStyle.Bold;
                scoreText.fontSize = 30;
                scoreText.alignment = TextAnchor.MiddleRight;
                scoreText.color = new Color(1f, 0.90f, 0.35f, 1f);
                scoreText.horizontalOverflow = HorizontalWrapMode.Overflow;
                scoreText.verticalOverflow = VerticalWrapMode.Overflow;
                scoreText.raycastTarget = false;

                Shadow shadow = textGO.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                shadow.effectDistance = new Vector2(2f, -2f);
            }
        }

        if (goldText == null || goldContainer == null)
        {
            Transform existingGoldFrame = targetCanvas.transform.Find("GoldFrame");
            if (existingGoldFrame != null)
            {
                goldContainer = existingGoldFrame.GetComponent<RectTransform>();
                goldText = existingGoldFrame.GetComponentInChildren<Text>(true);
            }
            else
            {
                GameObject goldFrameGO = new GameObject("GoldFrame");
                goldFrameGO.layer = targetCanvas.gameObject.layer;
                goldFrameGO.transform.SetParent(targetCanvas.transform, false);

                goldContainer = goldFrameGO.AddComponent<RectTransform>();
                goldContainer.anchorMin = new Vector2(1f, 1f);
                goldContainer.anchorMax = new Vector2(1f, 1f);
                goldContainer.pivot = new Vector2(1f, 1f);
                goldContainer.anchoredPosition = new Vector2(-28f, -84f);
                goldContainer.sizeDelta = new Vector2(280f, 54f);

                Image goldBg = goldFrameGO.AddComponent<Image>();
                goldBg.color = new Color(0.08f, 0.08f, 0.10f, 0.76f);
                goldBg.raycastTarget = false;

                GameObject goldTextGO = new GameObject("GoldText");
                goldTextGO.layer = targetCanvas.gameObject.layer;
                goldTextGO.transform.SetParent(goldFrameGO.transform, false);

                RectTransform goldTextRT = goldTextGO.AddComponent<RectTransform>();
                goldTextRT.anchorMin = Vector2.zero;
                goldTextRT.anchorMax = Vector2.one;
                goldTextRT.offsetMin = new Vector2(16f, 4f);
                goldTextRT.offsetMax = new Vector2(-18f, -4f);

                goldText = goldTextGO.AddComponent<Text>();
                if (builtinFont != null) goldText.font = builtinFont;
                goldText.fontStyle = FontStyle.Bold;
                goldText.fontSize = 30;
                goldText.alignment = TextAnchor.MiddleRight;
                goldText.color = new Color(1f, 0.84f, 0.25f, 1f);
                goldText.horizontalOverflow = HorizontalWrapMode.Overflow;
                goldText.verticalOverflow = VerticalWrapMode.Overflow;
                goldText.raycastTarget = false;

                Shadow goldShadow = goldTextGO.AddComponent<Shadow>();
                goldShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                goldShadow.effectDistance = new Vector2(2f, -2f);
            }
        }
    }

    public void RefreshUI()
    {
        if (scoreText == null || goldText == null)
            EnsureScoreUI();

        if (scoreText != null)
        {
            scoreText.text = scorePrefix + currentScore;
        }

        if (goldText != null)
        {
            lastDisplayedGold = PlayerWallet.Gold;
            goldText.text = goldPrefix + lastDisplayedGold + goldSuffix;
        }
    }
}
