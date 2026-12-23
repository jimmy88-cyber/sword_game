using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class MinimapHUD : MonoBehaviour
{
    public static MinimapHUD Instance { get; private set; }

    [Header("Minimap Layout (Top-Left)")]
    public Vector2 mapSize = new Vector2(210f, 210f);
    public Vector2 topLeftOffset = new Vector2(24f, -24f);
    public float mapPadding = 12f;

    [Header("World Bounds (XZ)")]
    public Vector2 worldMinXZ = new Vector2(-56f, -46f);
    public Vector2 worldMaxXZ = new Vector2(56f, 84f);

    [Header("Dot Appearance")]
    public Color playerDotColor = new Color(1f, 0.92f, 0.12f, 1f);
    public Color enemyDotColor = new Color(1f, 0.18f, 0.18f, 1f);
    public float playerDotSize = 13f;
    public float enemyDotSize = 11f;

    Transform playerTransform;
    RectTransform mapAreaRect;
    RectTransform playerDotRect;
    Sprite circleSprite;
    Sprite mapBgSprite;

    readonly List<RectTransform> enemyDotPool = new List<RectTransform>();
    readonly List<Transform> activeEnemies = new List<Transform>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu") return;
        if (Instance != null) return;
        if (FindFirstObjectByType<MinimapHUD>() != null) return;

        GameObject gameUI = GameObject.Find("GameUI");
        if (gameUI == null)
        {
            Canvas canvas = FindFirstObjectByType<Canvas>();
            if (canvas != null) gameUI = canvas.gameObject;
        }
        if (gameUI != null)
        {
            gameUI.AddComponent<MinimapHUD>();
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

        circleSprite = CreateCircleSprite(64);
        mapBgSprite = CreateMapBackgroundSprite(256);
        BuildOrBindMinimapUI();
        FindPlayer();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void LateUpdate()
    {
        if (mapAreaRect == null)
        {
            BuildOrBindMinimapUI();
            if (mapAreaRect == null) return;
        }

        if (playerTransform == null)
            FindPlayer();

        UpdatePlayerDot();
        UpdateEnemyDots();
    }

    void FindPlayer()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null) playerObj = GameObject.Find("Player");
        if (playerObj == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerObj = pc.gameObject;
        }
        if (playerObj != null)
            playerTransform = playerObj.transform;
    }

    void BuildOrBindMinimapUI()
    {
        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null)
        {
            GameObject gameUI = GameObject.Find("GameUI");
            if (gameUI != null) canvas = gameUI.GetComponent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
        }
        if (canvas == null) return;

        Transform existingFrame = canvas.transform.Find("MinimapFrame");
        if (existingFrame != null)
        {
            Destroy(existingFrame.gameObject);
        }

        // Outer Square Box Frame at Top-Left
        GameObject frameGO = new GameObject("MinimapFrame");
        frameGO.layer = canvas.gameObject.layer;
        frameGO.transform.SetParent(canvas.transform, false);

        RectTransform frameRT = frameGO.AddComponent<RectTransform>();
        frameRT.anchorMin = new Vector2(0f, 1f);
        frameRT.anchorMax = new Vector2(0f, 1f);
        frameRT.pivot = new Vector2(0f, 1f);
        frameRT.anchoredPosition = topLeftOffset;
        frameRT.sizeDelta = mapSize;

        Image borderImg = frameGO.AddComponent<Image>();
        borderImg.color = new Color(0.82f, 0.76f, 0.58f, 0.92f);
        borderImg.raycastTarget = false;

        Outline frameOutline = frameGO.AddComponent<Outline>();
        frameOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        frameOutline.effectDistance = new Vector2(2f, -2f);

        // Inner Square Map Area
        GameObject areaGO = new GameObject("MinimapArea");
        areaGO.layer = canvas.gameObject.layer;
        areaGO.transform.SetParent(frameGO.transform, false);

        mapAreaRect = areaGO.AddComponent<RectTransform>();
        mapAreaRect.anchorMin = Vector2.zero;
        mapAreaRect.anchorMax = Vector2.one;
        mapAreaRect.offsetMin = new Vector2(3f, 3f);
        mapAreaRect.offsetMax = new Vector2(-3f, -3f);

        Image areaImg = areaGO.AddComponent<Image>();
        areaImg.sprite = mapBgSprite;
        areaImg.color = Color.white;
        areaImg.raycastTarget = false;

        // Player Dot (Yellow)
        playerDotRect = CreateDot("PlayerDot", mapAreaRect, playerDotColor, playerDotSize);
    }

    RectTransform CreateDot(string dotName, RectTransform parent, Color color, float size)
    {
        GameObject dotGO = new GameObject(dotName);
        dotGO.layer = parent.gameObject.layer;
        dotGO.transform.SetParent(parent, false);

        RectTransform rt = dotGO.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);

        Image img = dotGO.AddComponent<Image>();
        img.sprite = circleSprite;
        img.color = color;
        img.raycastTarget = false;

        Outline outline = dotGO.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(1f, -1f);

        return rt;
    }

    Vector2 WorldToMinimapPosition(Vector3 worldPos)
    {
        float width = Mathf.Max(10f, mapAreaRect.rect.width - mapPadding * 2f);
        float height = Mathf.Max(10f, mapAreaRect.rect.height - mapPadding * 2f);

        float nx = Mathf.InverseLerp(worldMinXZ.x, worldMaxXZ.x, worldPos.x);
        float nz = Mathf.InverseLerp(worldMinXZ.y, worldMaxXZ.y, worldPos.z);

        nx = Mathf.Clamp01(nx);
        nz = Mathf.Clamp01(nz);

        float px = (nx - 0.5f) * width;
        float py = (nz - 0.5f) * height;
        return new Vector2(px, py);
    }

    void UpdatePlayerDot()
    {
        if (playerDotRect == null) return;
        if (playerTransform == null)
        {
            playerDotRect.gameObject.SetActive(false);
            return;
        }

        playerDotRect.gameObject.SetActive(true);
        playerDotRect.anchoredPosition = WorldToMinimapPosition(playerTransform.position);
        playerDotRect.SetAsLastSibling();
    }

    void CollectAliveEnemies()
    {
        activeEnemies.Clear();

        Actor[] actors = FindObjectsByType<Actor>(FindObjectsSortMode.None);
        for (int i = 0; i < actors.Length; i++)
        {
            Actor a = actors[i];
            if (a == null || !a.gameObject.activeInHierarchy || a.IsDead) continue;
            if (a.GetComponent<PlayerHealth>() != null) continue;
            if (playerTransform != null && (a.transform == playerTransform || a.transform.IsChildOf(playerTransform)))
                continue;

            Ragdoll rag = a.GetComponent<Ragdoll>();
            if (rag != null && rag.IsActive) continue;

            activeEnemies.Add(a.transform);
        }

        EnemyChase[] chasers = FindObjectsByType<EnemyChase>(FindObjectsSortMode.None);
        for (int i = 0; i < chasers.Length; i++)
        {
            EnemyChase ec = chasers[i];
            if (ec == null || !ec.gameObject.activeInHierarchy) continue;
            Ragdoll rag = ec.GetComponent<Ragdoll>();
            if (rag != null && rag.IsActive) continue;
            Actor a = ec.GetComponent<Actor>();
            if (a != null && a.IsDead) continue;

            if (!activeEnemies.Contains(ec.transform))
                activeEnemies.Add(ec.transform);
        }
    }

    void UpdateEnemyDots()
    {
        CollectAliveEnemies();

        while (enemyDotPool.Count < activeEnemies.Count)
        {
            RectTransform dot = CreateDot("EnemyDot_" + enemyDotPool.Count, mapAreaRect, enemyDotColor, enemyDotSize);
            enemyDotPool.Add(dot);
        }

        for (int i = 0; i < enemyDotPool.Count; i++)
        {
            RectTransform dot = enemyDotPool[i];
            if (dot == null) continue;

            if (i < activeEnemies.Count && activeEnemies[i] != null)
            {
                dot.gameObject.SetActive(true);
                dot.anchoredPosition = WorldToMinimapPosition(activeEnemies[i].position);
            }
            else
            {
                dot.gameObject.SetActive(false);
            }
        }

        if (playerDotRect != null)
            playerDotRect.SetAsLastSibling();
    }

    static Sprite CreateCircleSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        float radius = size * 0.45f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01((radius - dist) * 1.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    Sprite CreateMapBackgroundSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color baseBg = new Color(0.07f, 0.09f, 0.12f, 0.86f);
        Color gridColor = new Color(0.16f, 0.20f, 0.26f, 0.88f);
        Color castleFloor = new Color(0.13f, 0.16f, 0.20f, 0.90f);
        Color castleWall = new Color(0.28f, 0.32f, 0.38f, 0.95f);
        Color keepColor = new Color(0.22f, 0.25f, 0.30f, 0.95f);

        for (int y = 0; y < size; y++)
        {
            float wz = Mathf.Lerp(worldMinXZ.y, worldMaxXZ.y, y / (float)(size - 1));
            for (int x = 0; x < size; x++)
            {
                float wx = Mathf.Lerp(worldMinXZ.x, worldMaxXZ.x, x / (float)(size - 1));
                Color c = baseBg;

                // Subtle grid lines every 32 pixels
                if (x % 32 == 0 || y % 32 == 0)
                    c = gridColor;

                // Castle Courtyard area (x: -42..42, z: 25..75)
                if (wx >= -42f && wx <= 42f && wz >= 25f && wz <= 75f)
                {
                    c = castleFloor;
                    bool onOuterWall = Mathf.Abs(wx) >= 39.2f || wz <= 27.8f || wz >= 72.2f;
                    if (onOuterWall) c = castleWall;
                }

                // Castle Keep area (x: -20..20, z: 36..64)
                if (wx >= -20f && wx <= 20f && wz >= 36f && wz <= 64f)
                {
                    c = keepColor;
                }

                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
