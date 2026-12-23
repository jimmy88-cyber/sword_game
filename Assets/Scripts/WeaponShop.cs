using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Blacksmith upgrades + Weapon Armory unlock screen shown on death and victory.
public class WeaponShop : MonoBehaviour
{
    public static WeaponShop Instance { get; private set; }

    sealed class ShopItem
    {
        public string id;
        public string title;
        public string description;
        public int price;
        public int maxPurchases;
        public string ownedId;
    }

    sealed class ItemView
    {
        public ShopItem item;
        public Text titleText;
        public Text descText;
        public Button button;
    }

    sealed class WeaponCardView
    {
        public WeaponUnlockManager.WeaponUnlockDef def;
        public Image borderImage;
        public RawImage iconImage;
        public Text titleText;
        public Text descText;
        public RectTransform progressFillRect;
        public Image progressFill;
        public Text progressText;
        public Button actionButton;
        public Text actionLabel;
        public Image actionBg;
    }

    readonly List<ShopItem> items = new List<ShopItem>();
    readonly List<ItemView> views = new List<ItemView>();
    readonly List<WeaponCardView> weaponViews = new List<WeaponCardView>();

    static readonly Dictionary<string, int> purchaseCounts = new Dictionary<string, int>();

    RectTransform root;
    Image topAccentImage;
    Text headerTitleText;
    Text killsText;
    Text goldText;
    Text statusText;
    Text respawnLabel;

    GameObject adOverlay;
    Text adCountdownText;
    Coroutine adRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSessionPurchases()
    {
        purchaseCounts.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInitialize()
    {
        if (Instance != null) return;
        if (FindFirstObjectByType<WeaponShop>() != null) return;

        GameObject gameUI = GameObject.Find("GameUI");
        if (gameUI == null) return;
        gameUI.AddComponent<WeaponShop>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        BuildCatalog();
        RestoreSessionPricesAndUpgrades();
        BuildUI();
        Hide();

        GameUIStateManager manager = GameUIStateManager.Ensure();
        if (manager != null) manager.StateChanged += OnStateChanged;
    }

    void OnApplicationQuit()
    {
        purchaseCounts.Clear();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (GameUIStateManager.Instance != null)
            GameUIStateManager.Instance.StateChanged -= OnStateChanged;
    }

    void BuildCatalog()
    {
        items.Add(new ShopItem
        {
            id = "upgrade_blade",
            title = "Blade Honing",
            description = "Sword damage +1 for this run.",
            price = 90,
            maxPurchases = 6
        });
        items.Add(new ShopItem
        {
            id = "upgrade_arrow",
            title = "Iron Arrowheads",
            description = "Arrow damage +1.",
            price = 80,
            maxPurchases = 6
        });
        items.Add(new ShopItem
        {
            id = "upgrade_armor",
            title = "Thick Leather",
            description = "Max health +25 and heal to full.",
            price = 120,
            maxPurchases = 4
        });
        items.Add(new ShopItem
        {
            id = "upgrade_boots",
            title = "Hunter Boots",
            description = "Move speed +0.6.",
            price = 100,
            maxPurchases = 4
        });
        items.Add(new ShopItem
        {
            id = "upgrade_charge",
            title = "Swordsman Focus",
            description = "Charge the sword 12% faster.",
            price = 130,
            maxPurchases = 3
        });
    }

    void BuildUI()
    {
        UIBuilder.EnsureEventSystem();
        Canvas canvas = FindTargetCanvas();
        if (canvas == null) return;

        root = UIBuilder.CreatePanel(canvas.transform, "WeaponShop", new Color(0.02f, 0.03f, 0.05f, 0.76f));
        root.SetAsLastSibling();

        // Outer gold border frame (1380 x 790)
        RectTransform border = UIBuilder.CreateBox(root, "Border", new Color(0.84f, 0.70f, 0.36f, 0.42f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-690f, -395f), new Vector2(690f, 395f));

        RectTransform window = UIBuilder.CreateBox(border, "Window", new Color(0.07f, 0.09f, 0.13f, 0.97f),
            Vector2.zero, Vector2.one,
            new Vector2(2f, 2f), new Vector2(-2f, -2f));

        // Top gold accent strip
        RectTransform accent = UIBuilder.CreateBox(window, "TopAccent", new Color(0.90f, 0.74f, 0.34f, 0.95f),
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -4f), Vector2.zero);
        topAccentImage = accent.GetComponent<Image>();

        // Header bar
        headerTitleText = UIBuilder.CreateText(window, "Title", "BLACKSMITH", 42, TextAnchor.MiddleLeft, Color.white);
        headerTitleText.fontStyle = FontStyle.Bold;
        headerTitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
        headerTitleText.rectTransform.anchorMax = new Vector2(0.58f, 1f);
        headerTitleText.rectTransform.offsetMin = new Vector2(34f, -78f);
        headerTitleText.rectTransform.offsetMax = new Vector2(0f, -12f);

        // Kills badge (top right, left of Gold)
        RectTransform killsBadge = UIBuilder.CreateBox(window, "KillsBadge", new Color(0.14f, 0.16f, 0.22f, 0.95f),
            new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-440f, -68f), new Vector2(-244f, -22f));
        killsText = UIBuilder.CreateText(killsBadge, "Kills", "KILLS : 0", 24, TextAnchor.MiddleCenter, new Color(0.96f, 0.86f, 0.56f, 1f));
        killsText.fontStyle = FontStyle.Bold;

        // Gold badge (top right)
        RectTransform goldBadge = UIBuilder.CreateBox(window, "GoldBadge", new Color(0.14f, 0.16f, 0.22f, 0.95f),
            new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-230f, -68f), new Vector2(-34f, -22f));
        goldText = UIBuilder.CreateText(goldBadge, "Gold", "GOLD : 0g", 24, TextAnchor.MiddleCenter, UIBuilder.GoldColor);
        goldText.fontStyle = FontStyle.Bold;

        // Header divider
        UIBuilder.CreateBox(window, "HeaderDivider", new Color(1f, 1f, 1f, 0.12f),
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(34f, -86f), new Vector2(-34f, -84f));

        // Vertical column divider
        UIBuilder.CreateBox(window, "ColDivider", new Color(1f, 1f, 1f, 0.09f),
            new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(604f, 110f), new Vector2(606f, -102f));

        // ==================== LEFT COLUMN: UPGRADES ====================
        BuildSectionHeader(window, "UPGRADES", 34f, -98f, 544f);

        float y = -146f;
        for (int i = 0; i < items.Count; i++)
        {
            ShopItem item = items[i];
            RectTransform row = UIBuilder.CreateBox(window, "Row_" + item.id, new Color(0.11f, 0.13f, 0.18f, 0.96f),
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, y - 92f), new Vector2(578f, y));
            y -= 103f;

            ItemView view = new ItemView { item = item };
            view.titleText = UIBuilder.CreateText(row, "Name", item.title, 25, TextAnchor.UpperLeft, UIBuilder.TextColor);
            view.titleText.fontStyle = FontStyle.Bold;
            view.titleText.rectTransform.offsetMin = new Vector2(18f, 40f);
            view.titleText.rectTransform.offsetMax = new Vector2(-160f, -10f);

            Text desc = UIBuilder.CreateText(row, "Desc", item.description, 19, TextAnchor.LowerLeft, UIBuilder.MutedColor);
            desc.rectTransform.offsetMin = new Vector2(18f, 10f);
            desc.rectTransform.offsetMax = new Vector2(-160f, -46f);
            view.descText = desc;

            view.button = UIBuilder.CreateButton(row, "Buy", item.price + " G", new Vector2(136f, 52f), UIBuilder.ButtonColor);
            Text btnTxt = view.button.GetComponentInChildren<Text>();
            if (btnTxt != null) { btnTxt.fontSize = 22; btnTxt.fontStyle = FontStyle.Bold; }
            RectTransform buttonRect = view.button.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(1f, 0.5f);
            buttonRect.anchorMax = new Vector2(1f, 0.5f);
            buttonRect.pivot = new Vector2(1f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(-14f, 0f);

            ShopItem captured = item;
            view.button.onClick.AddListener(() => Buy(captured));
            views.Add(view);
        }

        // ==================== RIGHT COLUMN: WEAPON ARMORY ====================
        BuildSectionHeader(window, "WEAPON ARMORY  ·  KILL UNLOCKS", 632f, -98f, 710f);

        float wy = -146f;
        var defs = WeaponUnlockManager.UnlockableWeapons;
        for (int i = 0; i < defs.Length; i++)
        {
            var def = defs[i];
            float cardH = 160f;

            RectTransform cardBorder = UIBuilder.CreateBox(window, "WeaponCard_" + def.slotNumber, new Color(0.84f, 0.70f, 0.36f, 0.28f),
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(632f, wy - cardH), new Vector2(1342f, wy));
            wy -= (cardH + 16f);

            RectTransform card = UIBuilder.CreateBox(cardBorder, "Inner", new Color(0.11f, 0.13f, 0.18f, 0.97f),
                Vector2.zero, Vector2.one,
                new Vector2(1.5f, 1.5f), new Vector2(-1.5f, -1.5f));

            // Weapon 3D Icon frame
            RectTransform iconBorder = UIBuilder.CreateBox(card, "IconFrame", new Color(0.84f, 0.70f, 0.36f, 0.45f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(14f, -62f), new Vector2(138f, 62f));

            RectTransform iconBg = UIBuilder.CreateBox(iconBorder, "IconBg", new Color(0.06f, 0.08f, 0.12f, 1f),
                Vector2.zero, Vector2.one,
                new Vector2(1.5f, 1.5f), new Vector2(-1.5f, -1.5f));

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(iconBg, false);
            RectTransform iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(6f, 6f);
            iconRect.offsetMax = new Vector2(-6f, -6f);
            RawImage iconImg = iconGo.GetComponent<RawImage>();
            iconImg.raycastTarget = false;
            Texture2D iconTex = Resources.Load<Texture2D>(def.iconResourcePath);
            if (iconTex != null)
            {
                iconImg.texture = iconTex;
                iconImg.color = Color.white;
            }
            else
            {
                iconImg.color = new Color(1f, 1f, 1f, 0.08f);
            }

            // Weapon Name + Subtitle
            Text titleTxt = UIBuilder.CreateText(card, "Name", def.displayName, 27, TextAnchor.UpperLeft, UIBuilder.GoldColor);
            titleTxt.fontStyle = FontStyle.Bold;
            titleTxt.rectTransform.offsetMin = new Vector2(154f, 108f);
            titleTxt.rectTransform.offsetMax = new Vector2(-186f, -10f);

            Text subTxt = UIBuilder.CreateText(card, "Sub", def.subtitle, 17, TextAnchor.UpperLeft, new Color(0.75f, 0.80f, 0.88f, 0.92f));
            subTxt.rectTransform.offsetMin = new Vector2(154f, 82f);
            subTxt.rectTransform.offsetMax = new Vector2(-186f, -44f);

            // Description
            Text descTxt = UIBuilder.CreateText(card, "Desc", def.description, 18, TextAnchor.UpperLeft, UIBuilder.TextColor);
            descTxt.rectTransform.offsetMin = new Vector2(154f, 40f);
            descTxt.rectTransform.offsetMax = new Vector2(-186f, -68f);

            // Kill Progress Bar
            RectTransform barBg = UIBuilder.CreateBox(card, "ProgressBg", new Color(0.05f, 0.06f, 0.09f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(154f, 12f), new Vector2(-190f, 36f));

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBg, false);
            RectTransform fillRect = fillGo.GetComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = new Vector2(1f, 1f);
            fillRect.offsetMax = new Vector2(-1f, -1f);
            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.color = new Color(0.86f, 0.68f, 0.24f, 1f);

            Text progTxt = UIBuilder.CreateText(barBg, "ProgTxt", "0 / " + def.requiredKills + " KILLS", 16, TextAnchor.MiddleCenter, Color.white);
            progTxt.fontStyle = FontStyle.Bold;

            // Watch Ad / Unlocked Button
            Button actionBtn = UIBuilder.CreateButton(card, "ActionBtn", "WATCH AD", new Vector2(162f, 58f), new Color(0.18f, 0.52f, 0.30f, 1f));
            Text actLbl = actionBtn.GetComponentInChildren<Text>();
            if (actLbl != null)
            {
                actLbl.fontSize = 20;
                actLbl.fontStyle = FontStyle.Bold;
            }
            RectTransform actRect = actionBtn.GetComponent<RectTransform>();
            actRect.anchorMin = new Vector2(1f, 0.5f);
            actRect.anchorMax = new Vector2(1f, 0.5f);
            actRect.pivot = new Vector2(1f, 0.5f);
            actRect.anchoredPosition = new Vector2(-14f, 0f);

            var capturedDef = def;
            actionBtn.onClick.AddListener(() => OnWatchAdClicked(capturedDef));

            weaponViews.Add(new WeaponCardView
            {
                def = def,
                borderImage = cardBorder.GetComponent<Image>(),
                iconImage = iconImg,
                titleText = titleTxt,
                descText = descTxt,
                progressFillRect = fillRect,
                progressFill = fillImg,
                progressText = progTxt,
                actionButton = actionBtn,
                actionLabel = actLbl,
                actionBg = actionBtn.GetComponent<Image>()
            });
        }

        // Bottom divider + Status + Respawn
        UIBuilder.CreateBox(window, "BottomDivider", new Color(1f, 1f, 1f, 0.10f),
            new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(34f, 98f), new Vector2(-34f, 100f));

        statusText = UIBuilder.CreateText(window, "Status", "", 21, TextAnchor.MiddleLeft, new Color(0.88f, 0.90f, 0.94f, 0.95f));
        statusText.rectTransform.anchorMin = new Vector2(0f, 0f);
        statusText.rectTransform.anchorMax = new Vector2(0.68f, 0f);
        statusText.rectTransform.offsetMin = new Vector2(36f, 22f);
        statusText.rectTransform.offsetMax = new Vector2(0f, 78f);

        Button respawn = UIBuilder.CreateButton(window, "Respawn", "RESPAWN", new Vector2(280f, 60f), UIBuilder.AccentColor);
        Text respawnTxt = respawn.GetComponentInChildren<Text>();
        if (respawnTxt != null) { respawnTxt.fontSize = 25; respawnTxt.fontStyle = FontStyle.Bold; }
        RectTransform respawnRect = respawn.GetComponent<RectTransform>();
        respawnRect.anchorMin = new Vector2(1f, 0f);
        respawnRect.anchorMax = new Vector2(1f, 0f);
        respawnRect.pivot = new Vector2(1f, 0f);
        respawnRect.anchoredPosition = new Vector2(-34f, 19f);
        respawn.onClick.AddListener(OnContinueButtonClicked);
        respawnLabel = respawnTxt;

        BuildAdPreviewOverlay(window);
    }

    static void BuildSectionHeader(RectTransform parent, string title, float x, float y, float width)
    {
        Text header = UIBuilder.CreateText(parent, "Sec_" + title, title, 22, TextAnchor.MiddleLeft, UIBuilder.GoldColor);
        header.fontStyle = FontStyle.Bold;
        header.rectTransform.anchorMin = new Vector2(0f, 1f);
        header.rectTransform.anchorMax = new Vector2(0f, 1f);
        header.rectTransform.offsetMin = new Vector2(x + 2f, y - 30f);
        header.rectTransform.offsetMax = new Vector2(x + width, y);

        UIBuilder.CreateBox(parent, "SecLine_" + title, new Color(0.95f, 0.80f, 0.35f, 0.35f),
            new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(x, y - 35f), new Vector2(x + width, y - 33f));
    }

    void BuildAdPreviewOverlay(RectTransform parent)
    {
        RectTransform overlay = UIBuilder.CreatePanel(parent, "AdOverlay", new Color(0.02f, 0.03f, 0.05f, 0.88f));
        adOverlay = overlay.gameObject;

        RectTransform boxBorder = UIBuilder.CreateBox(overlay, "AdBorder", new Color(0.90f, 0.74f, 0.34f, 0.65f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-240f, -110f), new Vector2(240f, 110f));

        RectTransform box = UIBuilder.CreateBox(boxBorder, "AdBox", new Color(0.08f, 0.10f, 0.15f, 0.98f),
            Vector2.zero, Vector2.one,
            new Vector2(2f, 2f), new Vector2(-2f, -2f));

        Text adHeader = UIBuilder.CreateText(box, "AdTitle", "REWARDED AD", 26, TextAnchor.MiddleCenter, UIBuilder.GoldColor);
        adHeader.fontStyle = FontStyle.Bold;
        adHeader.rectTransform.offsetMin = new Vector2(16f, 110f);
        adHeader.rectTransform.offsetMax = new Vector2(-16f, -24f);

        adCountdownText = UIBuilder.CreateText(box, "AdBody", "Watching ad to unlock weapon...", 19, TextAnchor.MiddleCenter, UIBuilder.TextColor);
        adCountdownText.rectTransform.offsetMin = new Vector2(20f, 24f);
        adCountdownText.rectTransform.offsetMax = new Vector2(-20f, -92f);

        adOverlay.SetActive(false);
    }

    void OnWatchAdClicked(WeaponUnlockManager.WeaponUnlockDef def)
    {
        if (WeaponUnlockManager.IsWeaponUnlocked(def.weaponIndex)) return;

        // If a real Ads SDK is integrated, delegate to it and unlock when rewarded
        if (WeaponUnlockManager.OnWatchAdRequested != null)
        {
            SetStatus("Loading rewarded ad for " + def.displayName + "...");
            WeaponUnlockManager.OnWatchAdRequested.Invoke(def.weaponIndex, () =>
            {
                WeaponUnlockManager.UnlockViaAd(def.weaponIndex);
                SetStatus("Unlocked " + def.displayName + " via Ad! Press [" + def.slotNumber + "] in battle.");
                RefreshAll();
            });
            return;
        }

        // Built-in ad preview flow until Ads SDK is connected
        if (adRoutine != null) StopCoroutine(adRoutine);
        adRoutine = StartCoroutine(SimulateRewardedAd(def));
    }

    IEnumerator SimulateRewardedAd(WeaponUnlockManager.WeaponUnlockDef def)
    {
        if (adOverlay != null) adOverlay.SetActive(true);
        float remaining = 1.5f;
        while (remaining > 0f)
        {
            if (adCountdownText != null)
                adCountdownText.text = "Watching Ad for " + def.displayName + "... (" + Mathf.CeilToInt(remaining) + "s)";
            yield return new WaitForSecondsRealtime(0.1f);
            remaining -= 0.1f;
        }
        if (adOverlay != null) adOverlay.SetActive(false);

        WeaponUnlockManager.UnlockViaAd(def.weaponIndex);
        SetStatus("Unlocked " + def.displayName + " via Ad! Press [" + def.slotNumber + "] in battle.");
        RefreshAll();
        adRoutine = null;
    }

    void OnContinueButtonClicked()
    {
        bool isVictory = GameUIStateManager.Instance != null && GameUIStateManager.Instance.IsVictory;
        if (isVictory)
        {
            if (GameUIStateManager.Instance != null) GameUIStateManager.Instance.RestoreGlobals();
            PlayerWallet.ResetRunProgress();
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            return;
        }

        if (GameUIStateManager.Instance != null)
            GameUIStateManager.Instance.RespawnPlayer();
    }

    void RestoreSessionPricesAndUpgrades()
    {
        for (int i = 0; i < items.Count; i++)
        {
            ShopItem item = items[i];
            int bought;
            if (purchaseCounts.TryGetValue(item.id, out bought) && bought > 0)
            {
                for (int b = 0; b < bought; b++)
                {
                    item.price *= 2;
                    ApplyPurchase(item);
                }
            }
        }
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

    void OnStateChanged(GameUIState state)
    {
        if (state == GameUIState.Dead || state == GameUIState.Victory)
        {
            Show();
            RefreshAll();
            if (state == GameUIState.Victory)
            {
                SetStatus("All enemies defeated! Upgrade at BLACKSMITH before starting the next game.");
            }
        }
        else
        {
            Hide();
        }
    }

    public void Show()
    {
        if (root == null) return;
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        bool isVictory = GameUIStateManager.Instance != null && GameUIStateManager.Instance.IsVictory;
        SetStatus(isVictory ? "All enemies defeated! Upgrade at BLACKSMITH before starting the next game." : string.Empty);
        RefreshAll();
    }

    public void Hide()
    {
        if (adRoutine != null)
        {
            StopCoroutine(adRoutine);
            adRoutine = null;
        }
        if (adOverlay != null) adOverlay.SetActive(false);
        if (root != null) root.gameObject.SetActive(false);
    }

    public bool IsOpen => root != null && root.gameObject.activeSelf;

    void RefreshAll()
    {
        bool isVictory = GameUIStateManager.Instance != null && GameUIStateManager.Instance.IsVictory;
        int currentKills = WeaponUnlockManager.GetCurrentKills();

        if (headerTitleText != null)
            headerTitleText.text = isVictory ? "VICTORY  ·  BLACKSMITH" : "BLACKSMITH";
        if (topAccentImage != null)
            topAccentImage.color = isVictory ? new Color(0.35f, 0.80f, 0.45f, 0.95f) : new Color(0.90f, 0.74f, 0.34f, 0.95f);
        if (killsText != null) killsText.text = "KILLS : " + currentKills;
        if (goldText != null) goldText.text = "GOLD : " + PlayerWallet.Gold + "g";
        if (respawnLabel != null) respawnLabel.text = isVictory ? "NEXT WAVE" : "RESPAWN";

        for (int i = 0; i < views.Count; i++)
        {
            ItemView view = views[i];
            int bought;
            purchaseCounts.TryGetValue(view.item.id, out bought);
            bool soldOut = view.item.maxPurchases > 0 && bought >= view.item.maxPurchases;
            bool owned = view.item.ownedId != null && PlayerWallet.IsOwned(view.item.ownedId);
            bool affordable = PlayerWallet.Gold >= view.item.price;

            if (view.descText != null)
            {
                string suffix = view.item.maxPurchases > 1
                    ? "  (" + bought + "/" + view.item.maxPurchases + ")"
                    : "";
                view.descText.text = view.item.description + suffix;
            }

            string label;
            if (owned || soldOut) label = owned ? "OWNED" : "MAXED";
            else label = view.item.price + " G";

            Text labelText = view.button.GetComponentInChildren<Text>();
            if (labelText != null) labelText.text = label;

            bool canBuy = !owned && !soldOut && affordable;
            view.button.interactable = canBuy;
            Image img = view.button.GetComponent<Image>();
            if (img != null) img.color = canBuy ? UIBuilder.ButtonColor : UIBuilder.ButtonDisabled;
        }

        for (int i = 0; i < weaponViews.Count; i++)
        {
            WeaponCardView wv = weaponViews[i];
            bool unlocked = WeaponUnlockManager.IsWeaponUnlocked(wv.def.weaponIndex);
            bool viaAd = WeaponUnlockManager.IsUnlockedByAd(wv.def.weaponIndex);
            float ratio = unlocked ? 1f : Mathf.Clamp01((float)currentKills / Mathf.Max(1, wv.def.requiredKills));

            if (wv.progressFillRect != null)
            {
                wv.progressFillRect.anchorMax = new Vector2(ratio, 1f);
                wv.progressFillRect.gameObject.SetActive(ratio > 0.001f);
            }
            if (wv.progressFill != null)
            {
                wv.progressFill.color = unlocked
                    ? new Color(0.24f, 0.68f, 0.36f, 1f)
                    : new Color(0.86f, 0.68f, 0.24f, 1f);
            }

            if (wv.progressText != null)
            {
                if (unlocked)
                    wv.progressText.text = viaAd ? "UNLOCKED VIA AD" : "UNLOCKED  (" + wv.def.requiredKills + " KILLS)";
                else
                    wv.progressText.text = currentKills + " / " + wv.def.requiredKills + " KILLS";
            }

            if (wv.borderImage != null)
            {
                wv.borderImage.color = unlocked
                    ? new Color(0.32f, 0.78f, 0.44f, 0.55f)
                    : new Color(0.84f, 0.70f, 0.36f, 0.30f);
            }

            if (wv.iconImage != null)
            {
                wv.iconImage.color = unlocked ? Color.white : new Color(0.75f, 0.78f, 0.84f, 0.85f);
            }

            if (wv.actionButton != null)
            {
                wv.actionButton.interactable = !unlocked;
            }
            if (wv.actionLabel != null)
            {
                wv.actionLabel.text = unlocked ? "UNLOCKED" : "WATCH AD";
            }
            if (wv.actionBg != null)
            {
                wv.actionBg.color = unlocked
                    ? new Color(0.18f, 0.38f, 0.24f, 0.90f)
                    : new Color(0.76f, 0.54f, 0.14f, 1f);
            }
        }
    }

    public void SetStatus(string message)
    {
        if (statusText != null) statusText.text = message;
    }

    void Buy(ShopItem item)
    {
        int bought;
        purchaseCounts.TryGetValue(item.id, out bought);
        if (item.maxPurchases > 0 && bought >= item.maxPurchases)
        {
            SetStatus("Already maxed out.");
            return;
        }
        if (item.ownedId != null && PlayerWallet.IsOwned(item.ownedId))
        {
            SetStatus("You already own this.");
            return;
        }
        if (!PlayerWallet.Spend(item.price))
        {
            SetStatus("Not enough gold (need " + item.price + " G)");
            return;
        }

        purchaseCounts[item.id] = bought + 1;
        item.price *= 2;
        ApplyPurchase(item);
        if (ScoreManager.Instance != null)
            ScoreManager.Instance.RefreshUI();
        SetStatus("Purchased " + item.title);
        RefreshAll();
    }

    void ApplyPurchase(ShopItem item)
    {
        PlayerController controller = FindFirstObjectByType<PlayerController>();
        PlayerHealth health = FindFirstObjectByType<PlayerHealth>();

        switch (item.id)
        {
            case "upgrade_blade":
                if (controller != null) controller.attackDamage += 1;
                break;
            case "upgrade_arrow":
                if (controller != null) controller.arrowDamage += 1;
                break;
            case "upgrade_armor":
                if (health != null)
                {
                    health.maxHealth += 25;
                    health.Heal(health.maxHealth);
                }
                break;
            case "upgrade_boots":
                if (controller != null) controller.moveSpeed += 0.6f;
                break;
            case "upgrade_charge":
                if (controller != null)
                    controller.swordChargeDuration = Mathf.Max(0.55f, controller.swordChargeDuration * 0.88f);
                break;
        }
    }
}
