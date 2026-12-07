using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Main menu scene: title, mode picker, play, and the skins / settings /
/// how-to-play / quit popups.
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

    [Header("Popups")]
    public Button[] closeButtons;
    public Button quitYesButton;
    public Button quitNoButton;

    [Header("Other")]
    public SkinShopUI shop;
    public MenuSnakeDecor decor;
    public RectTransform logo;

    private GameMode mode;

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

        foreach (Button b in closeButtons)
            b.onClick.AddListener(CloseAll);

        // iOS apps are not allowed to quit themselves.
        quitButton.gameObject.SetActive(Application.platform != RuntimePlatform.IPhonePlayer);

        if (shop != null && decor != null)
            shop.SkinEquipped += skin => decor.View.ApplySkin(skin);

        SaveData.CoinsChanged += RefreshCoins;

        mainPanel.Show(true);
        skinsPanel.Hide(true);
        settingsPanel.Hide(true);
        helpPanel.Hide(true);
        quitPanel.Hide(true);

        RefreshCoins();
        RefreshMode();

        // First launch: show how to play.
        if (SaveData.GamesPlayed == 0)
            Open(helpPanel);
    }

    private void OnDestroy() => SaveData.CoinsChanged -= RefreshCoins;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (AnyPopupOpen()) CloseAll();
            else if (quitButton.gameObject.activeSelf) Open(quitPanel);
        }

        if (logo != null)
        {
            float s = 1f + 0.02f * Mathf.Sin(Time.unscaledTime * 2f);
            logo.localScale = new Vector3(s, s, 1f);
        }
    }

    private bool AnyPopupOpen() =>
        skinsPanel.IsShown || settingsPanel.IsShown || helpPanel.IsShown || quitPanel.IsShown;

    private void Open(UIPanel panel)
    {
        CloseAll();
        panel.Show();
    }

    private void CloseAll()
    {
        if (skinsPanel.IsShown) skinsPanel.Hide();
        if (settingsPanel.IsShown) settingsPanel.Hide();
        if (helpPanel.IsShown) helpPanel.Hide();
        if (quitPanel.IsShown) quitPanel.Hide();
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

    private void RefreshCoins()
    {
        coinsText.text = SaveData.Coins.ToString();
    }

    private void Play()
    {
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
