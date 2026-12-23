using UnityEngine;
using UnityEngine.UI;

// Pause menu (P): freezes the game through GameUIStateManager, offers resume,
// restart and two persisted settings (look sensitivity + master volume).
[DisallowMultipleComponent]
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu Instance { get; private set; }

    public KeyCode toggleKey = KeyCode.P;
    public float baseSensitivity = 0.3f;
    public bool allowSensitivityChange = true;

    RectTransform root;
    RectTransform pauseWindow;
    RectTransform controlsRoot;
    Slider sensitivitySlider;
    Slider volumeSlider;
    Slider musicSlider;
    Slider sfxSlider;
    Text sensitivityValue;
    Text volumeValue;
    Text musicValue;
    Text sfxValue;

    const string SensitivityKey = "settings_sensitivity";
    const string VolumeKey = "settings_volume";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (Instance != null) return;
        if (FindFirstObjectByType<PauseMenu>() != null) return;

        GameObject gameUI = GameObject.Find("GameUI");
        if (gameUI == null) return;
        gameUI.AddComponent<PauseMenu>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        BuildUI();
        Hide();
        ApplySettings();

        GameUIStateManager manager = GameUIStateManager.Ensure();
        if (manager != null) manager.StateChanged += OnStateChanged;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (GameUIStateManager.Instance != null)
            GameUIStateManager.Instance.StateChanged -= OnStateChanged;
    }

    void Update()
    {
        bool togglePressed = Input.GetKeyDown(toggleKey) || Input.GetKeyDown(KeyCode.Escape);
        if (!togglePressed) return;

        GameUIStateManager manager = GameUIStateManager.Ensure();
        if (manager == null) return;

        if (manager.State == GameUIState.Paused) manager.ExitPaused();
        else if (manager.State == GameUIState.Playing) manager.EnterPaused();
    }

    void OnStateChanged(GameUIState state)
    {
        if (state == GameUIState.Paused) Show();
        else Hide();
    }

    void BuildUI()
    {
        Canvas canvas = null;
        GameObject gameUI = GameObject.Find("GameUI");
        if (gameUI != null) canvas = gameUI.GetComponent<Canvas>();
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) return;

        root = UIBuilder.CreatePanel(canvas.transform, "PauseMenu", new Color(0f, 0f, 0f, 0.68f));

        RectTransform window = UIBuilder.CreateBox(root, "Window", UIBuilder.PanelColor,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-330f, -310f), new Vector2(330f, 310f));
        pauseWindow = window;

        RectTransform header = UIBuilder.CreateBox(window, "Header", UIBuilder.AccentColor,
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -84f), Vector2.zero);
        UIBuilder.CreateText(header, "Title", "PAUSED", 36, TextAnchor.MiddleCenter, Color.white);

        UIBuilder.CreateText(window, "Hint", "Press P again to resume", 20, TextAnchor.MiddleCenter, UIBuilder.MutedColor)
            .rectTransform.anchoredPosition = new Vector2(0f, -210f);

        if (allowSensitivityChange)
        {
            sensitivitySlider = CreateSliderRow(window, "MOUSE SENSITIVITY", new Vector2(0f, 150f), 0.05f, 0.90f, out sensitivityValue);
            sensitivitySlider.onValueChanged.AddListener(v =>
            {
                PlayerPrefs.SetFloat(SensitivityKey, v);
                PlayerPrefs.Save();
                ApplySettings();
                UpdateSensitivityLabel(v);
            });
        }

        volumeSlider = CreateSliderRow(window, "MASTER VOLUME", new Vector2(0f, 78f), 0f, 1f, out volumeValue);
        volumeSlider.onValueChanged.AddListener(v =>
        {
            PlayerPrefs.SetFloat(VolumeKey, v);
            PlayerPrefs.Save();
            ApplySettings();
            UpdateVolumeLabel(v);
        });

        musicSlider = CreateSliderRow(window, "MUSIC VOLUME", new Vector2(0f, 6f), 0f, 1f, out musicValue);
        musicSlider.onValueChanged.AddListener(v =>
        {
            BackgroundMusicManager.SetMusicVolume(v);
            UpdateMusicLabel(v);
        });

        sfxSlider = CreateSliderRow(window, "SOUND (SFX) VOLUME", new Vector2(0f, -66f), 0f, 1f, out sfxValue);
        sfxSlider.onValueChanged.AddListener(v =>
        {
            BackgroundMusicManager.SetSfxVolume(v);
            ApplySettings();
            UpdateSfxLabel(v);
        });

        Button resume = CreateBottomButton(window, "Resume", "RESUME", -213f, 130f, UIBuilder.ButtonColor);
        resume.onClick.AddListener(() =>
        {
            if (GameUIStateManager.Instance != null) GameUIStateManager.Instance.ExitPaused();
        });

        Button restart = CreateBottomButton(window, "Restart", "RESTART", -71f, 130f, UIBuilder.AccentColor);
        restart.onClick.AddListener(RestartRun);

        Button controls = CreateBottomButton(window, "Controls", "CONTROLS", 71f, 130f, UIBuilder.ButtonColor);
        controls.onClick.AddListener(ShowControls);

        Button mainMenu = CreateBottomButton(window, "MainMenu", "MAIN MENU", 213f, 130f, UIBuilder.ButtonColor);
        mainMenu.onClick.AddListener(BackToMainMenu);

        BuildControlsPanel();
    }

    Button CreateBottomButton(Transform parent, string name, string label, float x, float width, Color color)
    {
        Button button = UIBuilder.CreateButton(parent, name, label, new Vector2(width, 52f), color);
        Text caption = button.GetComponentInChildren<Text>();
        if (caption != null) caption.fontSize = 19;

        RectTransform rect = button.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(x, 24f);
        return button;
    }

    void BuildControlsPanel()
    {
        controlsRoot = UIBuilder.CreatePanel(root, "ControlsPanel", new Color(0.02f, 0.03f, 0.05f, 0.78f));

        // Subtle outer border frame
        RectTransform border = UIBuilder.CreateBox(controlsRoot, "Border", new Color(0.82f, 0.68f, 0.36f, 0.35f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-472f, -327f), new Vector2(472f, 327f));

        RectTransform window = UIBuilder.CreateBox(border, "Window", new Color(0.07f, 0.09f, 0.13f, 0.97f),
            Vector2.zero, Vector2.one,
            new Vector2(2f, 2f), new Vector2(-2f, -2f));

        // Top gold accent strip
        UIBuilder.CreateBox(window, "TopAccent", new Color(0.88f, 0.72f, 0.34f, 0.90f),
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -4f), Vector2.zero);

        // Header
        Text title = UIBuilder.CreateText(window, "Title", "CONTROLS", 38, TextAnchor.MiddleCenter, Color.white);
        title.fontStyle = FontStyle.Bold;
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.offsetMin = new Vector2(0f, -78f);
        title.rectTransform.offsetMax = new Vector2(0f, -14f);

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

        // Left Column: MOVEMENT + UI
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

        Button back = UIBuilder.CreateButton(window, "Back", "BACK", new Vector2(240f, 52f), new Color(0.20f, 0.24f, 0.32f, 0.98f));
        Text backTxt = back.GetComponentInChildren<Text>();
        if (backTxt != null)
        {
            backTxt.fontSize = 20;
            backTxt.fontStyle = FontStyle.Bold;
        }
        RectTransform backRect = back.GetComponent<RectTransform>();
        backRect.anchorMin = new Vector2(0.5f, 0f);
        backRect.anchorMax = new Vector2(0.5f, 0f);
        backRect.pivot = new Vector2(0.5f, 0f);
        backRect.anchoredPosition = new Vector2(0f, 24f);
        back.onClick.AddListener(HideControls);

        controlsRoot.gameObject.SetActive(false);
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

    public void ShowControls()
    {
        if (pauseWindow != null) pauseWindow.gameObject.SetActive(false);
        if (controlsRoot != null) controlsRoot.gameObject.SetActive(true);
    }

    public void HideControls()
    {
        if (controlsRoot != null) controlsRoot.gameObject.SetActive(false);
        if (pauseWindow != null) pauseWindow.gameObject.SetActive(true);
    }

    Slider CreateSliderRow(Transform parent, string label, Vector2 position, float min, float max, out Text valueText)
    {
        Text caption = UIBuilder.CreateText(parent, "Label_" + label, label, 21, TextAnchor.MiddleLeft, UIBuilder.TextColor);
        RectTransform captionRect = caption.rectTransform;
        captionRect.anchorMin = new Vector2(0f, 0.5f);
        captionRect.anchorMax = new Vector2(0f, 0.5f);
        captionRect.pivot = new Vector2(0f, 0.5f);
        captionRect.anchoredPosition = new Vector2(40f, position.y + 24f);
        captionRect.sizeDelta = new Vector2(260f, 30f);

        valueText = UIBuilder.CreateText(parent, "Value_" + label, "", 21, TextAnchor.MiddleRight, UIBuilder.GoldColor);
        RectTransform valueRect = valueText.rectTransform;
        valueRect.anchorMin = new Vector2(1f, 0.5f);
        valueRect.anchorMax = new Vector2(1f, 0.5f);
        valueRect.pivot = new Vector2(1f, 0.5f);
        valueRect.anchoredPosition = new Vector2(-40f, position.y + 24f);
        valueRect.sizeDelta = new Vector2(120f, 30f);

        GameObject sliderGO = new GameObject("Slider_" + label, typeof(RectTransform), typeof(Slider));
        sliderGO.layer = parent.gameObject.layer;
        sliderGO.transform.SetParent(parent, false);

        RectTransform sliderRect = sliderGO.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0f, 0.5f);
        sliderRect.anchorMax = new Vector2(1f, 0.5f);
        sliderRect.pivot = new Vector2(0.5f, 0.5f);
        sliderRect.offsetMin = new Vector2(40f, position.y - 22f);
        sliderRect.offsetMax = new Vector2(-40f, position.y - 2f);

        RectTransform background = UIBuilder.CreateBox(sliderGO.transform, "Background", new Color(0.10f, 0.11f, 0.14f, 1f),
            new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), Vector2.zero, Vector2.zero);
        background.GetComponent<Image>().raycastTarget = true;

        RectTransform fillArea = UIBuilder.CreateBox(sliderGO.transform, "Fill Area", new Color(1f, 1f, 1f, 0f),
            new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), new Vector2(6f, 0f), new Vector2(-6f, 0f));
        RectTransform fill = UIBuilder.CreateBox(fillArea, "Fill", UIBuilder.GoldColor,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        RectTransform handleArea = UIBuilder.CreateBox(sliderGO.transform, "Handle Slide Area", new Color(1f, 1f, 1f, 0f),
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-10f, 0f));

        GameObject handleGO = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleGO.layer = parent.gameObject.layer;
        handleGO.transform.SetParent(handleArea, false);
        RectTransform handleRect = handleGO.GetComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(18f, 24f);
        Image handleImage = handleGO.GetComponent<Image>();
        handleImage.color = Color.white;

        Slider slider = sliderGO.GetComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        return slider;
    }

    void ApplySettings()
    {
        float sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, baseSensitivity), 0.05f, 0.90f);
        float volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        float musicVol = Mathf.Clamp01(PlayerPrefs.GetFloat(BackgroundMusicManager.MusicVolumeKey, 1f));
        float sfxVol = Mathf.Clamp01(PlayerPrefs.GetFloat(BackgroundMusicManager.SfxVolumeKey, 1f));

        PlayerController controller = FindFirstObjectByType<PlayerController>();
        if (controller != null)
        {
            controller.sensitivity = sensitivity;
            AudioSource playerAudio = controller.GetComponent<AudioSource>();
            if (playerAudio != null) playerAudio.volume = sfxVol;
        }
        AudioListener.volume = volume;
        BackgroundMusicManager.SetMusicVolume(musicVol);
        BackgroundMusicManager.SetSfxVolume(sfxVol);

        if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(sensitivity);
        if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(volume);
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(musicVol);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfxVol);
        UpdateSensitivityLabel(sensitivity);
        UpdateVolumeLabel(volume);
        UpdateMusicLabel(musicVol);
        UpdateSfxLabel(sfxVol);
    }

    void UpdateSensitivityLabel(float value)
    {
        if (sensitivityValue != null) sensitivityValue.text = (value / baseSensitivity * 100f).ToString("0") + "%";
    }

    void UpdateVolumeLabel(float value)
    {
        if (volumeValue != null) volumeValue.text = (value * 100f).ToString("0") + "%";
    }

    void UpdateMusicLabel(float value)
    {
        if (musicValue != null) musicValue.text = (value * 100f).ToString("0") + "%";
    }

    void UpdateSfxLabel(float value)
    {
        if (sfxValue != null) sfxValue.text = (value * 100f).ToString("0") + "%";
    }

    public void BackToMainMenu()
    {
        GameFlowManager.ResetWaves();
        PlayerWallet.ResetRunProgress();
        if (GameUIStateManager.Instance != null) GameUIStateManager.Instance.RestoreGlobals();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }

    public void RestartRun()
    {
        GameFlowManager.ResetWaves();
        PlayerWallet.ResetRunProgress();
        if (GameUIStateManager.Instance != null) GameUIStateManager.Instance.RestoreGlobals();
        UnityEngine.SceneManagement.SceneManager.LoadScene(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    public void Show()
    {
        if (root == null) return;
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        ApplySettings();
    }

    public void Hide()
    {
        HideControls();
        if (root != null) root.gameObject.SetActive(false);
    }
}
