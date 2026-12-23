using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Minimal main menu: builds its own canvas so the scene only needs a camera.
public class MainMenuController : MonoBehaviour
{
    public string gameSceneName = "Main";
    public string title = "LAST KNIGHT STANDING";

    GameObject mainMenuGroup;
    GameObject controlsPanel;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        UIBuilder.EnsureEventSystem();
        BuildUI();
    }

    void Update()
    {
        if (controlsPanel != null && controlsPanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseControls();
        }
    }

    void BuildUI()
    {
        GameObject canvasGo = new GameObject("MenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Subtle dark veil so the live orbiting island background stays vivid while UI stays legible
        RectTransform root = UIBuilder.CreatePanel(canvasGo.transform, "Root", new Color(0.03f, 0.05f, 0.09f, 0.24f));

        BuildMainMenuGroup(root);
        BuildControlsPanel(root);
    }

    void BuildMainMenuGroup(RectTransform root)
    {
        GameObject groupGo = new GameObject("MainMenuGroup", typeof(RectTransform));
        groupGo.transform.SetParent(root, false);
        RectTransform groupRect = groupGo.GetComponent<RectTransform>();
        groupRect.anchorMin = Vector2.zero;
        groupRect.anchorMax = Vector2.one;
        groupRect.offsetMin = Vector2.zero;
        groupRect.offsetMax = Vector2.zero;
        mainMenuGroup = groupGo;

        Text titleText = UIBuilder.CreateText(groupRect, "Title", title, 72, TextAnchor.MiddleCenter, Color.white);
        titleText.fontStyle = FontStyle.Bold;
        titleText.rectTransform.anchoredPosition = new Vector2(0f, 115f);
        AddTitleOutlineAndShadow(titleText.gameObject);

        Text subtitleText = UIBuilder.CreateText(groupRect, "Subtitle", "Hold the courtyard. Survive the hall.", 26, TextAnchor.MiddleCenter, new Color(0.95f, 0.96f, 0.98f, 0.95f));
        subtitleText.rectTransform.anchoredPosition = new Vector2(0f, 2f);
        AddDropShadow(subtitleText.gameObject);

        Button play = UIBuilder.CreateButton(groupRect, "Play", "PLAY", new Vector2(320f, 72f), new Color(UIBuilder.ButtonColor.r, UIBuilder.ButtonColor.g, UIBuilder.ButtonColor.b, 0.92f));
        RectTransform playRect = play.GetComponent<RectTransform>();
        playRect.anchorMin = new Vector2(0.5f, 0.5f);
        playRect.anchorMax = new Vector2(0.5f, 0.5f);
        playRect.anchoredPosition = new Vector2(0f, -95f);
        play.onClick.AddListener(Play);

        Button controlsBtn = UIBuilder.CreateButton(groupRect, "Controls", "CONTROLS", new Vector2(320f, 64f), new Color(0.16f, 0.18f, 0.23f, 0.90f));
        RectTransform controlsRect = controlsBtn.GetComponent<RectTransform>();
        controlsRect.anchorMin = new Vector2(0.5f, 0.5f);
        controlsRect.anchorMax = new Vector2(0.5f, 0.5f);
        controlsRect.anchoredPosition = new Vector2(0f, -185f);
        controlsBtn.onClick.AddListener(OpenControls);
    }

    void BuildControlsPanel(RectTransform root)
    {
        RectTransform overlay = UIBuilder.CreatePanel(root, "ControlsOverlay", new Color(0.02f, 0.03f, 0.05f, 0.65f));
        controlsPanel = overlay.gameObject;

        // Subtle outer gold border frame
        RectTransform border = UIBuilder.CreateBox(overlay, "Border", new Color(0.82f, 0.68f, 0.36f, 0.38f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-472f, -327f), new Vector2(472f, 327f));

        RectTransform window = UIBuilder.CreateBox(border, "ControlsCard", new Color(0.07f, 0.09f, 0.13f, 0.96f),
            Vector2.zero, Vector2.one,
            new Vector2(2f, 2f), new Vector2(-2f, -2f));

        // Top gold accent strip
        UIBuilder.CreateBox(window, "TopAccent", new Color(0.88f, 0.72f, 0.34f, 0.90f),
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -4f), Vector2.zero);

        // Header
        Text header = UIBuilder.CreateText(window, "Header", "CONTROLS", 38, TextAnchor.MiddleCenter, Color.white);
        header.fontStyle = FontStyle.Bold;
        header.rectTransform.anchorMin = new Vector2(0f, 1f);
        header.rectTransform.anchorMax = new Vector2(1f, 1f);
        header.rectTransform.offsetMin = new Vector2(0f, -78f);
        header.rectTransform.offsetMax = new Vector2(0f, -14f);

        Text sub = UIBuilder.CreateText(window, "Subtitle", "KEYBINDINGS & COMBAT GUIDE", 15, TextAnchor.MiddleCenter, new Color(0.75f, 0.78f, 0.84f, 0.85f));
        sub.rectTransform.anchorMin = new Vector2(0f, 1f);
        sub.rectTransform.anchorMax = new Vector2(1f, 1f);
        sub.rectTransform.offsetMin = new Vector2(0f, -104f);
        sub.rectTransform.offsetMax = new Vector2(0f, -74f);

        UIBuilder.CreateBox(window, "HeaderDivider", new Color(1f, 1f, 1f, 0.12f),
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(44f, -116f), new Vector2(-44f, -114f));

        // Vertical center divider between Left & Right columns
        UIBuilder.CreateBox(window, "ColumnDivider", new Color(1f, 1f, 1f, 0.08f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
            new Vector2(-1f, 108f), new Vector2(1f, -134f));

        // Left Column: MOVEMENT + SYSTEM
        float leftX = 44f;
        float colWidth = 406f;
        float yLeft = -140f;
        yLeft = AddControlSectionHeader(window, "MOVEMENT", leftX, yLeft, colWidth);
        yLeft = AddControlRow(window, "W A S D", "Move", leftX, yLeft, colWidth, true);
        yLeft = AddControlRow(window, "SHIFT", "Sprint", leftX, yLeft, colWidth, false);
        yLeft = AddControlRow(window, "SPACE", "Jump", leftX, yLeft, colWidth, true);
        yLeft = AddControlRow(window, "MOUSE", "Look Around", leftX, yLeft, colWidth, false);

        yLeft -= 22f;
        yLeft = AddControlSectionHeader(window, "SYSTEM", leftX, yLeft, colWidth);
        yLeft = AddControlRow(window, "P / ESC", "Pause / Resume", leftX, yLeft, colWidth, true);

        // Right Column: COMBAT
        float rightX = 490f;
        float yRight = -140f;
        yRight = AddControlSectionHeader(window, "COMBAT", rightX, yRight, colWidth);
        yRight = AddControlRow(window, "LMB", "Attack (Hold to Charge)", rightX, yRight, colWidth, true);
        yRight = AddControlRow(window, "RMB", "Block", rightX, yRight, colWidth, false);
        yRight = AddControlRow(window, "RMB + LMB", "Bash", rightX, yRight, colWidth, true);
        yRight = AddControlRow(window, "F", "Kick", rightX, yRight, colWidth, false);
        yRight = AddControlRow(window, "1 - 5", "Switch Weapon", rightX, yRight, colWidth, true);
        yRight = AddControlRow(window, "SCROLL", "Cycle Weapon", rightX, yRight, colWidth, false);

        // Bottom divider
        UIBuilder.CreateBox(window, "BottomDivider", new Color(1f, 1f, 1f, 0.10f),
            new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(44f, 96f), new Vector2(-44f, 98f));

        Button backBtn = UIBuilder.CreateButton(window, "Back", "BACK", new Vector2(240f, 52f), new Color(0.20f, 0.24f, 0.32f, 0.98f));
        Text backTxt = backBtn.GetComponentInChildren<Text>();
        if (backTxt != null)
        {
            backTxt.fontSize = 20;
            backTxt.fontStyle = FontStyle.Bold;
        }
        RectTransform backRect = backBtn.GetComponent<RectTransform>();
        backRect.anchorMin = new Vector2(0.5f, 0f);
        backRect.anchorMax = new Vector2(0.5f, 0f);
        backRect.pivot = new Vector2(0.5f, 0f);
        backRect.anchoredPosition = new Vector2(0f, 24f);
        backBtn.onClick.AddListener(CloseControls);

        controlsPanel.SetActive(false);
    }

    static float AddControlSectionHeader(RectTransform parent, string title, float x, float y, float width)
    {
        Text header = UIBuilder.CreateText(parent, "Sec_" + title, title, 18, TextAnchor.MiddleLeft, UIBuilder.GoldColor);
        header.fontStyle = FontStyle.Bold;
        header.rectTransform.anchorMin = new Vector2(0f, 1f);
        header.rectTransform.anchorMax = new Vector2(0f, 1f);
        header.rectTransform.offsetMin = new Vector2(x + 4f, y - 28f);
        header.rectTransform.offsetMax = new Vector2(x + width, y);

        UIBuilder.CreateBox(parent, "SecLine_" + title, new Color(0.95f, 0.80f, 0.35f, 0.35f),
            new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(x, y - 32f), new Vector2(x + width, y - 30f));

        return y - 44f;
    }

    static float AddControlRow(RectTransform parent, string key, string action, float x, float y, float width, bool shaded)
    {
        float rowH = 44f;
        if (shaded)
        {
            UIBuilder.CreateBox(parent, "Row_" + key, new Color(1f, 1f, 1f, 0.04f),
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, y - rowH), new Vector2(x + width, y));
        }

        float badgeW = 136f;
        float badgeH = 30f;
        float padY = (rowH - badgeH) * 0.5f;

        RectTransform badgeOutline = UIBuilder.CreateBox(parent, "KeyOut_" + key, new Color(0.88f, 0.74f, 0.38f, 0.32f),
            new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(x + 8f, y - rowH + padY), new Vector2(x + 8f + badgeW, y - padY));

        RectTransform badge = UIBuilder.CreateBox(badgeOutline, "KeyBg", new Color(0.16f, 0.19f, 0.26f, 0.98f),
            Vector2.zero, Vector2.one,
            new Vector2(1.5f, 1.5f), new Vector2(-1.5f, -1.5f));

        Text keyText = UIBuilder.CreateText(badge, "KeyTxt", key, 16, TextAnchor.MiddleCenter, new Color(0.98f, 0.89f, 0.58f, 1f));
        keyText.fontStyle = FontStyle.Bold;

        Text actionText = UIBuilder.CreateText(parent, "Act_" + key, action, 19, TextAnchor.MiddleLeft, UIBuilder.TextColor);
        actionText.rectTransform.anchorMin = new Vector2(0f, 1f);
        actionText.rectTransform.anchorMax = new Vector2(0f, 1f);
        actionText.rectTransform.offsetMin = new Vector2(x + 8f + badgeW + 18f, y - rowH);
        actionText.rectTransform.offsetMax = new Vector2(x + width - 8f, y);

        return y - (rowH + 6f);
    }

    static void AddTitleOutlineAndShadow(GameObject go)
    {
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.65f);
        outline.effectDistance = new Vector2(2f, -2f);

        Shadow shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(4f, -4f);
    }

    static void AddDropShadow(GameObject go)
    {
        Shadow shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
        shadow.effectDistance = new Vector2(2f, -2f);
    }

    public void OpenControls()
    {
        if (mainMenuGroup != null) mainMenuGroup.SetActive(false);
        if (controlsPanel != null) controlsPanel.SetActive(true);
    }

    public void CloseControls()
    {
        if (controlsPanel != null) controlsPanel.SetActive(false);
        if (mainMenuGroup != null) mainMenuGroup.SetActive(true);
    }

    public void Play()
    {
        GameFlowManager.ResetWaves();
        SceneManager.LoadScene(gameSceneName);
    }
}
