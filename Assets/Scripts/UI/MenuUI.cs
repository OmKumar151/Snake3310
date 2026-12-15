using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Main menu scene: title, mode picker, play, and the profile / skins /
/// settings / how-to-play / quit popups.
/// </summary>
public class MenuUI : MonoBehaviour
{
    [Header("Panels")]
    public UIPanel mainPanel;
    public UIPanel skinsPanel;
    public UIPanel settingsPanel;
    public UIPanel helpPanel;
    public UIPanel quitPanel;

    [Header("Main")]
    public TMP_Text coinsText;
    public TMP_Text bestText;
    public TMP_Text modeNameText;
    public TMP_Text modeDescText;
    public Image modeIcon;
    public Sprite classicIcon;
    public Sprite noWallsIcon;
    public Button playButton;
    public Button prevModeButton;
    public Button nextModeButton;
    public Button skinsButton;
    public Button settingsButton;
    public Button helpButton;
    public Button quitButton;

    [Header("Profile")]
    public UIPanel profilePanel;
    [Tooltip("Avatar button on the main panel; opens the profile.")]
    public Button profileButton;
    public SkinPreview profileAvatar;
    [Tooltip("Large avatar inside the profile popup.")]
    public SkinPreview profileBigAvatar;
    public TMP_Text profileNameText;
    public TMP_Text profileStatusText;
    public Button signInButton;
    [Tooltip("Avatar tiles. Each has a SkinPreview, a \"Lock\" and a \"Selected\" child.")]
    public Button[] avatarButtons = new Button[0];
    [Tooltip("Per tile: a skin id, or \"google\" for the Google Play profile picture.")]
    public string[] avatarIds = new string[0];

    [Header("Daily reward")]
    public UIPanel dailyPanel;
    public Button dailyButton;
    [Tooltip("Red dot on the daily button, shown while a reward is waiting.")]
    public GameObject dailyDot;

    [Header("Popups")]
    public Button[] closeButtons;
    public Button quitYesButton;
    public Button quitNoButton;

    [Header("Other")]
    public SkinShopUI shop;
    public MenuSnakeDecor decor;
    public RectTransform logo;

    private GameMode mode;
    private ExtrasMenu extras;
    private ProfileNameField nameField;

    // Auto-open the daily popup only once per app launch, not on every return to the menu.
    private static bool dailyShownThisRun;

    private void Start()
    {
        mode = SaveData.LastMode;

        playButton.onClick.AddListener(Play);
        prevModeButton.onClick.AddListener(() => ChangeMode(-1));
        nextModeButton.onClick.AddListener(() => ChangeMode(1));
        skinsButton.onClick.AddListener(() => Open(skinsPanel));
        settingsButton.onClick.AddListener(() => Open(settingsPanel));
        helpButton.onClick.AddListener(() => Open(helpPanel));
        quitButton.onClick.AddListener(() => Open(quitPanel));
        quitYesButton.onClick.AddListener(Quit);
        quitNoButton.onClick.AddListener(CloseAll);
        profileButton.onClick.AddListener(() => Open(profilePanel));
        signInButton.onClick.AddListener(SignIn);
        dailyButton.onClick.AddListener(() => Open(dailyPanel));

        for (int i = 0; i < avatarButtons.Length && i < avatarIds.Length; i++)
        {
            string id = avatarIds[i];
            avatarButtons[i].onClick.AddListener(() => SaveData.Avatar = id);
        }

        foreach (Button b in closeButtons)
            b.onClick.AddListener(CloseAll);

        // iOS apps are not allowed to quit themselves.
        quitButton.gameObject.SetActive(Application.platform != RuntimePlatform.IPhonePlayer);

        if (shop != null && decor != null)
            shop.SkinEquipped += skin => decor.View.ApplySkin(skin);
        if (shop != null)
            shop.SkinEquipped += _ => RefreshProfile();

        // Level select, achievements and board themes (built in code).
        extras = gameObject.AddComponent<ExtrasMenu>();
        extras.Build(this);
        nameField = ProfileNameField.Build(profileNameText, RefreshProfile);

        // Banner ad at the bottom: the bottom group moves up to make room.
        var panelRt = (RectTransform)mainPanel.transform;
        gameObject.AddComponent<MenuBanner>().Init(panelRt, new[]
        {
            panelRt.Find("ModeCard") as RectTransform,
            (RectTransform)playButton.transform,
            (RectTransform)skinsButton.transform,
            (RectTransform)quitButton.transform,
        }, decor, AnyPopupOpen);

        SaveData.CoinsChanged += RefreshCoins;
        SaveData.AvatarChanged += RefreshProfile;
        Services.AccountChanged += RefreshProfile;
        DailyReward.Claimed += RefreshDaily;

        mainPanel.Show(true);
        skinsPanel.Hide(true);
        settingsPanel.Hide(true);
        helpPanel.Hide(true);
        quitPanel.Hide(true);
        profilePanel.Hide(true);
        dailyPanel.Hide(true);

        RefreshCoins();
        RefreshMode();
        RefreshProfile();
        RefreshDaily();

        // Catch up on anything already earned (e.g. skins bought before achievements existed).
        Achievements.Check();

        // First launch: show how to play. After that, greet a returning player
        // with their daily reward (once per menu visit, while it is unclaimed).
        if (SaveData.GamesPlayed == 0)
            Open(helpPanel);
        else if (DailyReward.CanClaim && !dailyShownThisRun)
        {
            dailyShownThisRun = true;
            Open(dailyPanel);
        }
    }

    private void OnDestroy()
    {
        SaveData.CoinsChanged -= RefreshCoins;
        SaveData.AvatarChanged -= RefreshProfile;
        Services.AccountChanged -= RefreshProfile;
        DailyReward.Claimed -= RefreshDaily;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (AnyPopupOpen()) CloseAll();
            else if (quitButton.gameObject.activeSelf) Open(quitPanel);
        }

        // A new day can start while the menu is open.
        if (dailyDot != null && !dailyDot.activeSelf && DailyReward.CanClaim)
            dailyDot.SetActive(true);

        if (logo != null)
        {
            float s = 1f + 0.02f * Mathf.Sin(Time.unscaledTime * 2f);
            logo.localScale = new Vector3(s, s, 1f);
        }
    }

    private bool AnyPopupOpen()
    {
        if (skinsPanel.IsShown || settingsPanel.IsShown || helpPanel.IsShown || quitPanel.IsShown ||
            profilePanel.IsShown || dailyPanel.IsShown)
            return true;

        foreach (UIPanel p in extras.Panels)
            if (p.IsShown) return true;
        return false;
    }

    /// <summary>Opens a popup (closing any other); also used by ExtrasMenu.</summary>
    public void OpenPanel(UIPanel panel)
    {
        if (panel != null) Open(panel);
    }

    public void CloseAllPanels() => CloseAll();

    /// <summary>Starts a maze level (Levels mode).</summary>
    public void PlayLevel(int index)
    {
        if (!Levels.IsUnlocked(index)) return;

        GameSession.Mode = GameMode.Levels;
        GameSession.Level = index;
        Services.LoadScene(Services.GameScene);
    }

    private void Open(UIPanel panel)
    {
        CloseAll();
        if (panel == profilePanel) RefreshProfile();
        extras.Refresh(panel);
        panel.Show();
    }

    private void CloseAll()
    {
        foreach (UIPanel p in extras.Panels)
            if (p.IsShown) p.Hide();

        if (skinsPanel.IsShown) skinsPanel.Hide();
        if (settingsPanel.IsShown) settingsPanel.Hide();
        if (helpPanel.IsShown) helpPanel.Hide();
        if (quitPanel.IsShown) quitPanel.Hide();
        if (profilePanel.IsShown) profilePanel.Hide();
        if (dailyPanel.IsShown) dailyPanel.Hide();
    }

    private void ChangeMode(int delta)
    {
        int count = System.Enum.GetValues(typeof(GameMode)).Length;
        mode = (GameMode)(((int)mode + delta + count) % count);
        SaveData.LastMode = mode;
        RefreshMode();
    }

    private void RefreshMode()
    {
        if (mode == GameMode.Levels)
        {
            modeNameText.text = "LEVELS";
            modeDescText.text = Levels.Count + " mazes to clear";
            modeNameText.color = Theme.Yellow;

            if (modeIcon != null)
            {
                ExtrasArt art = ExtrasArt.Instance;
                if (art != null && art.maze != null) modeIcon.sprite = art.maze;
                modeIcon.color = Theme.Yellow;
            }

            bestText.text = "STARS  " + Levels.TotalStars + " / " + Levels.MaxStars;
            return;
        }

        bool classic = mode == GameMode.Classic;

        modeNameText.text = classic ? "CLASSIC" : "NO WALLS";
        modeDescText.text = classic ? "Walls are deadly" : "Slip through the edges";
        modeNameText.color = classic ? Theme.Pink : Theme.Cyan;

        if (modeIcon != null)
        {
            modeIcon.sprite = classic ? classicIcon : noWallsIcon;
            modeIcon.color = modeNameText.color;
        }

        bestText.text = "BEST  " + SaveData.GetBest(mode);
    }

    private void RefreshDaily()
    {
        if (dailyDot != null) dailyDot.SetActive(DailyReward.CanClaim);
    }

    private void RefreshCoins()
    {
        coinsText.text = SaveData.Coins.ToString();
    }

    // ---------------- PROFILE ----------------

    private void SignIn()
    {
        if (Services.Instance != null) Services.Instance.SignIn();
    }

    private void RefreshProfile()
    {
        Services services = Services.Instance;
        GameConfig config = GameConfig.Instance;
        if (config == null) return;

        bool signedIn = services != null && services.IsSignedIn;
        Texture photo = signedIn ? services.Photo : null;

        // Resolve the chosen avatar: the Google picture needs a sign-in, and a
        // skin head needs that skin unlocked; otherwise use the equipped skin.
        string chosen = SaveData.Avatar;
        bool usePhoto = chosen == SaveData.GoogleAvatar && photo != null;
        SkinData skin = config.SelectedSkin;
        if (!usePhoto && !string.IsNullOrEmpty(chosen) && chosen != SaveData.GoogleAvatar)
        {
            SkinData picked = config.GetSkin(chosen);
            if (picked.id == chosen && SaveData.IsUnlocked(picked)) skin = picked;
        }
        string shownId = usePhoto ? SaveData.GoogleAvatar : skin.id;

        ShowAvatar(profileAvatar, usePhoto, photo, skin);
        ShowAvatar(profileBigAvatar, usePhoto, photo, skin);

        string googleName = signedIn && !string.IsNullOrEmpty(services.PlayerName)
            ? services.PlayerName
            : "GUEST";
        if (nameField != null) nameField.Refresh(googleName);
        else if (profileNameText != null) profileNameText.text = googleName;

        if (profileStatusText != null)
            profileStatusText.text = signedIn
                ? "Signed in with Google Play.\nYour progress is saved to your account."
                : Services.AccountsAvailable
                    ? "Sign in to keep your progress\non every phone."
                    : "Playing as guest.\nProgress is saved on this phone.";

        if (signInButton != null)
            signInButton.gameObject.SetActive(!signedIn && Services.AccountsAvailable);

        for (int i = 0; i < avatarButtons.Length && i < avatarIds.Length; i++)
        {
            Button tile = avatarButtons[i];
            string id = avatarIds[i];
            var preview = tile.GetComponentInChildren<SkinPreview>(true);
            Transform lockIcon = tile.transform.Find("Lock");
            Transform ring = tile.transform.Find("Selected");

            bool unlocked;
            if (id == SaveData.GoogleAvatar)
            {
                // Only offered once the profile picture has arrived.
                unlocked = photo != null;
                tile.gameObject.SetActive(unlocked);
                if (unlocked && preview != null) preview.ShowPhoto(photo);
            }
            else
            {
                SkinData tileSkin = config.GetSkin(id);
                unlocked = SaveData.IsUnlocked(tileSkin);
                if (preview != null) preview.Show(tileSkin, !unlocked);
            }

            tile.interactable = unlocked;
            if (lockIcon != null) lockIcon.gameObject.SetActive(!unlocked);
            if (ring != null) ring.gameObject.SetActive(id == shownId);
        }
    }

    private static void ShowAvatar(SkinPreview preview, bool usePhoto, Texture photo, SkinData skin)
    {
        if (preview == null) return;
        if (usePhoto) preview.ShowPhoto(photo);
        else preview.Show(skin);
    }

    private void Play()
    {
        // Levels mode: pick a maze first.
        if (mode == GameMode.Levels && extras.LevelsPanel != null)
        {
            Open(extras.LevelsPanel);
            return;
        }

        GameSession.Mode = mode;
        Services.LoadScene(Services.GameScene);
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
