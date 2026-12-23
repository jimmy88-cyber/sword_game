using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Match flow: gold on kills, kill feed, enemy counter and victory screen.
// Enemies do not respawn after dying.
[DisallowMultipleComponent]
public class GameFlowManager : MonoBehaviour
{
    public static GameFlowManager Instance { get; private set; }

    static int completedWaves = 0;
    public static int CompletedWaves => completedWaves;
    public static int CurrentWave => completedWaves + 1;

    [Header("Rules")]
    public int goldPerKill = PlayerWallet.GoldPerKill;
    public int headshotGoldBonus = PlayerWallet.HeadshotBonus;

    [Header("Wave Progression (On Victory)")]
    [Tooltip("จำนวน Enemy เริ่มต้นใน Wave 1 (Wave ถัดไปจะคูณ 2 ไปเรื่อยๆ: 4, 8, 16, 32, 64...)")]
    public int wave1EnemyCount = 4;
    [Tooltip("จำนวน Enemy สูงสุดต่อ Wave เพื่อป้องกันการค้าง")]
    public int maxEnemiesPerWave = 256;
    [Tooltip("ตัวคูณความเร็วเดินของ Enemy ต่อการชนะ 1 Wave (เช่น 0.80 = เดินช้าลง 20% ต่อ Wave)")]
    [Range(0.4f, 0.98f)]
    public float enemySpeedFactorPerWave = 0.80f;
    [Tooltip("สัดส่วนความเร็วเดินต่ำสุดของ Enemy เทียบกับความเร็วเริ่มต้น")]
    [Range(0.2f, 0.9f)]
    public float minEnemySpeedMultiplier = 0.30f;

    [Header("Kill Feed")]
    public int maxFeedLines = 5;
    public float feedLineLifetime = 4f;

    public static void ResetWaves()
    {
        completedWaves = 0;
    }

    public int GetTargetEnemyCountForCurrentWave()
    {
        int baseCount = Mathf.Max(1, wave1EnemyCount);
        int shift = Mathf.Clamp(completedWaves, 0, 10);
        int target = baseCount * (1 << shift);
        return Mathf.Clamp(target, 1, Mathf.Max(baseCount, maxEnemiesPerWave));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetWaveProgressOnGameStart()
    {
        completedWaves = 0;
    }

    sealed class SpawnRecord
    {
        public Actor actor;
        public bool alive = true;
    }

    sealed class FeedLine
    {
        public Text text;
        public float expiresAt;
    }

    readonly List<SpawnRecord> records = new List<SpawnRecord>();
    readonly List<FeedLine> feed = new List<FeedLine>();

    int aliveCount;
    int totalEnemies;
    bool victoryShown;
    int killStreak;
    float lastKillTime = -99f;

    RectTransform feedRoot;
    RectTransform victoryRoot;
    Text victoryDetail;
    Text enemyCounterText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (Instance != null) return;
        if (FindFirstObjectByType<GameFlowManager>() != null) return;

        GameObject gameUI = GameObject.Find("GameUI");
        if (gameUI == null) return;
        gameUI.AddComponent<GameFlowManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        CaptureSpawns();
        totalEnemies = records.Count;
        BuildEnemyCounter();
        BuildKillFeed();
        BuildVictoryScreen();

        Actor.OnActorDied += HandleActorDied;
    }

    void OnApplicationQuit()
    {
        completedWaves = 0;
    }

    void OnDestroy()
    {
        Actor.OnActorDied -= HandleActorDied;
        if (Instance == this) Instance = null;
    }

    void CaptureSpawns()
    {
        Actor[] allActors = FindObjectsByType<Actor>(FindObjectsSortMode.None);
        List<Actor> sceneEnemies = new List<Actor>();
        for (int i = 0; i < allActors.Length; i++)
        {
            Actor actor = allActors[i];
            if (actor == null) continue;
            if (actor.GetComponent<PlayerHealth>() != null) continue;
            sceneEnemies.Add(actor);
        }

        if (sceneEnemies.Count == 0) return;

        // Sort closest to player first so Wave 1's 4 enemies are right in front of the player
        GameObject playerObj = GameObject.Find("Player");
        Vector3 refPos = playerObj != null ? playerObj.transform.position : Vector3.zero;
        sceneEnemies.Sort((a, b) =>
        {
            float da = (a.transform.position - refPos).sqrMagnitude;
            float db = (b.transform.position - refPos).sqrMagnitude;
            return da.CompareTo(db);
        });

        int targetCount = GetTargetEnemyCountForCurrentWave();
        int keepFromScene = Mathf.Min(targetCount, sceneEnemies.Count);

        for (int i = 0; i < sceneEnemies.Count; i++)
        {
            Actor actor = sceneEnemies[i];
            if (i < keepFromScene)
            {
                actor.gameObject.SetActive(true);
                ApplyWaveScaling(actor);
                records.Add(new SpawnRecord
                {
                    actor = actor,
                    alive = !actor.IsDead
                });
                if (!actor.IsDead) aliveCount++;
            }
            else
            {
                actor.gameObject.SetActive(false);
            }
        }

        // If wave target exceeds placed scene enemies (e.g. Wave 5 = 64), clone extras around existing spawn points
        int extraNeeded = targetCount - keepFromScene;
        for (int e = 0; e < extraNeeded; e++)
        {
            Actor template = sceneEnemies[e % sceneEnemies.Count];
            int ringIndex = (e / sceneEnemies.Count) + 1;
            float angle = (e * 137.5f) * Mathf.Deg2Rad;
            float radius = 2.0f + ringIndex * 1.4f;
            Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

            GameObject cloneObj = Instantiate(
                template.gameObject,
                template.transform.position + offset,
                template.transform.rotation);
            cloneObj.name = CleanName(template.name) + "_W" + CurrentWave + "_" + (e + 1);
            cloneObj.SetActive(true);

            Actor cloneActor = cloneObj.GetComponent<Actor>();
            if (cloneActor != null)
            {
                ApplyWaveScaling(cloneActor);
                records.Add(new SpawnRecord
                {
                    actor = cloneActor,
                    alive = !cloneActor.IsDead
                });
                if (!cloneActor.IsDead) aliveCount++;
            }
        }
    }

    void ApplyWaveScaling(Actor actor)
    {
        if (actor == null || completedWaves <= 0) return;

        float speedMult = Mathf.Max(
            Mathf.Clamp(minEnemySpeedMultiplier, 0.2f, 0.95f),
            Mathf.Pow(Mathf.Clamp(enemySpeedFactorPerWave, 0.4f, 0.98f), completedWaves));

        EnemyChase chase = actor.GetComponent<EnemyChase>();
        if (chase != null)
        {
            chase.ApplyWaveModifiers(1f, speedMult);
        }
    }

    void Update()
    {
        TickFeed();
    }

    void HandleActorDied(Actor actor, bool headshot)
    {
        PlayerHealth playerHealth = actor != null ? actor.GetComponent<PlayerHealth>() : null;
        if (playerHealth != null) return;

        int gold = goldPerKill > 0 ? goldPerKill : 50;
        PlayerWallet.Add(gold);

        if (ScoreManager.Instance != null)
            ScoreManager.Instance.RefreshUI();

        float now = Time.unscaledTime;
        killStreak = (now - lastKillTime <= 5f) ? killStreak + 1 : 1;
        lastKillTime = now;

        string callout = BuildKillCallout(gold, headshot, killStreak);
        AddFeedLine(callout, headshot || killStreak >= 2);

        SpawnRecord record = FindRecord(actor);
        if (record != null)
        {
            if (record.alive) aliveCount = Mathf.Max(0, aliveCount - 1);
            record.alive = false;
        }
        else
        {
            aliveCount = Mathf.Max(0, aliveCount - 1);
        }

        RefreshEnemyCounter();
        CheckVictory();
    }

    SpawnRecord FindRecord(Actor actor)
    {
        for (int i = 0; i < records.Count; i++)
        {
            if (records[i].actor == actor) return records[i];
        }
        return null;
    }

    static string CleanName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "Enemy";
        return raw.Replace("(Clone)", string.Empty).Trim();
    }

    void CheckVictory()
    {
        if (victoryShown) return;
        if (aliveCount > 0) return;

        victoryShown = true;
        completedWaves++;
        ShowVictory();
    }

    void BuildEnemyCounter()
    {
        Canvas canvas = FindTargetCanvas();
        if (canvas == null) return;

        GameObject frameGO = new GameObject("EnemyCounterFrame");
        frameGO.layer = canvas.gameObject.layer;
        frameGO.transform.SetParent(canvas.transform, false);

        RectTransform frame = frameGO.AddComponent<RectTransform>();
        frame.anchorMin = new Vector2(0f, 1f);
        frame.anchorMax = new Vector2(0f, 1f);
        frame.pivot = new Vector2(0f, 1f);
        frame.anchoredPosition = new Vector2(24f, -242f);
        frame.sizeDelta = new Vector2(240f, 48f);

        Image bg = frameGO.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.10f, 0.76f);
        bg.raycastTarget = false;

        GameObject textGO = new GameObject("EnemyCounterText");
        textGO.layer = canvas.gameObject.layer;
        textGO.transform.SetParent(frameGO.transform, false);

        RectTransform textRT = textGO.AddComponent<RectTransform>();
        textRT.anchorMin = Vector2.zero;
        textRT.anchorMax = Vector2.one;
        textRT.offsetMin = new Vector2(12f, 4f);
        textRT.offsetMax = new Vector2(-12f, -4f);

        enemyCounterText = textGO.AddComponent<Text>();
        Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (builtinFont != null) enemyCounterText.font = builtinFont;
        enemyCounterText.fontStyle = FontStyle.Bold;
        enemyCounterText.fontSize = 24;
        enemyCounterText.alignment = TextAnchor.MiddleCenter;
        enemyCounterText.color = new Color(1f, 0.90f, 0.35f, 1f);
        enemyCounterText.horizontalOverflow = HorizontalWrapMode.Overflow;
        enemyCounterText.verticalOverflow = VerticalWrapMode.Overflow;
        enemyCounterText.raycastTarget = false;

        Shadow shadow = textGO.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);

        RefreshEnemyCounter();
    }

    void RefreshEnemyCounter()
    {
        if (enemyCounterText == null) return;
        int remaining = Mathf.Max(0, aliveCount);
        enemyCounterText.text = "W" + CurrentWave + " · ENEMIES " + remaining + "/" + Mathf.Max(totalEnemies, remaining);
    }

    void BuildKillFeed()
    {
        Canvas canvas = FindTargetCanvas();
        if (canvas == null) return;

        feedRoot = UIBuilder.CreateBox(canvas.transform, "KillFeed", new Color(0f, 0f, 0f, 0f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-280f, -232f), new Vector2(280f, -12f));
    }

    public void PushFeed(string message, bool highlight = false)
    {
        AddFeedLine(message, highlight);
    }

    static string BuildKillCallout(int gold, bool headshot, int streak)
    {
        string goldTag = "<color=#FFD95A>+" + gold + "G</color>";
        if (headshot)
            return "HEADSHOT · KNIGHT EXECUTED   " + goldTag;

        switch (streak)
        {
            case 1: return "KNIGHT SLAIN   " + goldTag;
            case 2: return "DOUBLE KILL!   " + goldTag;
            case 3: return "TRIPLE KILL!   " + goldTag;
            case 4: return "QUADRA KILL!   " + goldTag;
            case 5: return "RAMPAGE!   " + goldTag;
            default: return "UNSTOPPABLE x" + streak + "!   " + goldTag;
        }
    }

    void AddFeedLine(string message, bool highlight)
    {
        if (feedRoot == null) return;

        Text text = UIBuilder.CreateText(feedRoot, "FeedLine", message, 22, TextAnchor.UpperCenter,
            highlight ? new Color(1f, 0.94f, 0.72f, 1f) : UIBuilder.TextColor);
        text.fontStyle = FontStyle.Bold;
        text.supportRichText = true;
        RectTransform rt = text.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(0f, 26f);
        rt.anchoredPosition = Vector2.zero;

        feed.Add(new FeedLine { text = text, expiresAt = Time.unscaledTime + feedLineLifetime });

        while (feed.Count > Mathf.Max(1, maxFeedLines))
        {
            FeedLine oldest = feed[0];
            feed.RemoveAt(0);
            if (oldest.text != null) Destroy(oldest.text.gameObject);
        }

        LayoutFeed();
    }

    void LayoutFeed()
    {
        for (int i = 0; i < feed.Count; i++)
        {
            if (feed[i].text == null) continue;
            feed[i].text.rectTransform.anchoredPosition = new Vector2(0f, -i * 28f);
        }
    }

    void TickFeed()
    {
        float now = Time.unscaledTime;
        for (int i = feed.Count - 1; i >= 0; i--)
        {
            FeedLine line = feed[i];
            if (line.text == null)
            {
                feed.RemoveAt(i);
                continue;
            }

            float remaining = line.expiresAt - now;
            if (remaining <= 0f)
            {
                Destroy(line.text.gameObject);
                feed.RemoveAt(i);
                continue;
            }

            if (remaining < 1f)
            {
                Color c = line.text.color;
                c.a = Mathf.Clamp01(remaining);
                line.text.color = c;
            }
        }
    }

    void BuildVictoryScreen()
    {
        Canvas canvas = FindTargetCanvas();
        if (canvas == null) return;

        victoryRoot = UIBuilder.CreatePanel(canvas.transform, "VictoryScreen", new Color(0f, 0f, 0f, 0.72f));

        RectTransform window = UIBuilder.CreateBox(victoryRoot, "Window", UIBuilder.PanelColor,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-380f, -220f), new Vector2(380f, 220f));

        RectTransform header = UIBuilder.CreateBox(window, "Header", new Color(0.24f, 0.36f, 0.22f, 1f),
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -92f), Vector2.zero);
        UIBuilder.CreateText(header, "Title", "VICTORY", 44, TextAnchor.MiddleCenter, Color.white);

        victoryDetail = UIBuilder.CreateText(window, "Detail", "", 24, TextAnchor.MiddleCenter, UIBuilder.TextColor);
        victoryDetail.rectTransform.offsetMin = new Vector2(0f, 60f);
        victoryDetail.rectTransform.offsetMax = new Vector2(0f, -110f);

        Button restart = UIBuilder.CreateButton(window, "Restart", "RESTART RUN", new Vector2(260f, 62f), UIBuilder.AccentColor);
        RectTransform restartRect = restart.GetComponent<RectTransform>();
        restartRect.anchorMin = new Vector2(0.5f, 0f);
        restartRect.anchorMax = new Vector2(0.5f, 0f);
        restartRect.pivot = new Vector2(0.5f, 0f);
        restartRect.anchoredPosition = new Vector2(0f, 28f);
        restart.onClick.AddListener(() =>
        {
            if (GameUIStateManager.Instance != null) GameUIStateManager.Instance.RestoreGlobals();
            PlayerWallet.ResetRunProgress();
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        });

        victoryRoot.gameObject.SetActive(false);
    }

    void ShowVictory()
    {
        if (GameUIStateManager.Instance != null) GameUIStateManager.Instance.EnterVictory();

        // Show BLACKSMITH shop directly on Victory before starting the next game
        if (WeaponShop.Instance != null)
        {
            if (victoryRoot != null) victoryRoot.gameObject.SetActive(false);
            WeaponShop.Instance.Show();
            return;
        }

        if (victoryRoot == null) return;

        if (victoryDetail != null)
        {
            int score = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentScore : 0;
            victoryDetail.text = "All enemies defeated\nKILL : " + score + "     GOLD : " + PlayerWallet.Gold;
        }
        victoryRoot.gameObject.SetActive(true);
        victoryRoot.SetAsLastSibling();
    }

    Canvas FindTargetCanvas()
    {
        GameObject gameUI = GameObject.Find("GameUI");
        if (gameUI != null)
        {
            Canvas c = gameUI.GetComponent<Canvas>();
            if (c != null) return c;
        }
        return FindFirstObjectByType<Canvas>();
    }
}
