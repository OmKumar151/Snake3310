using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Game scene UI: HUD, countdown, D-pad, pause and game-over panels.
/// Listens to GameManager events and forwards button presses to it.
/// </summary>
public class GameUI : MonoBehaviour
{
    [Header("HUD")]
    public TMP_Text scoreText;
    public TMP_Text bestText;
    public TMP_Text modeText;
    public Button pauseButton;
    [Tooltip("Every PowerUpIndicator under this row is used.")]
    public RectTransform powerUpRow;

    [Header("Countdown")]
    public TMP_Text countdownText;
    public GameObject hint;
    public TMP_Text hintText;

    [Header("Controls")]
    public GameObject dpad;

    [Header("Pause")]
    public UIPanel pausePanel;
    public Button resumeButton;
    public Button pauseRestartButton;
    public Button pauseHomeButton;

    [Header("Game Over")]
    public UIPanel gameOverPanel;
    public TMP_Text resultTitle;
    public TMP_Text finalScoreText;
    public TMP_Text finalBestText;
    public GameObject newBestBadge;
    public TMP_Text coinsEarnedText;
    public Button againButton;
    public Button overHomeButton;

    [Tooltip("Pause after dying before the result panel appears.")]
    public float resultDelay = 0.9f;

    private GameManager gm;
    private readonly List<PowerUpIndicator> indicators = new List<PowerUpIndicator>();
    private Coroutine resultRoutine;
    private Coroutine scorePunch;
    private Coroutine countPunch;
    private VictoryScreen victory;
    private RoundIntro intro;

    // "Watch an ad" buttons on the game-over card (built in code).
    private Button continueButton, doubleButton;
    private bool adRowShown;
    private const float AdRowHeight = 150f;

    // Awake (not Start): GameManager runs earlier and starts the first
    // countdown in its Start, so we must be subscribed before that.
    private void Awake()
    {
        gm = GameManager.Instance;

        gm.StateChanged += OnStateChanged;
        gm.ScoreChanged += OnScoreChanged;
        gm.CountdownTick += OnCountdownTick;

        pauseButton.onClick.AddListener(gm.PauseGame);
        resumeButton.onClick.AddListener(gm.ResumeGame);
        pauseRestartButton.onClick.AddListener(gm.RestartGame);
        pauseHomeButton.onClick.AddListener(gm.GoToMenu);
        againButton.onClick.AddListener(() => Ads.BetweenRounds(gm.RestartGame));
        overHomeButton.onClick.AddListener(() => Ads.BetweenRounds(gm.GoToMenu));
        BuildAdButtons();

        dpad.SetActive(SaveData.Controls == ControlScheme.DPad);
        // The old one-line hint is replaced by the round intro card below.
        hint.SetActive(false);
        modeText.text = gm.IsLevels ? "LEVEL " + (gm.LevelIndex + 1)
            : gm.Mode == GameMode.Classic ? "CLASSIC" : "NO WALLS";
        modeText.color = gm.IsLevels ? Theme.Yellow : gm.Mode == GameMode.Classic ? Theme.Pink : Theme.Cyan;

        // Win screen for cleared levels and full boards (built in code).
        victory = gameObject.AddComponent<VictoryScreen>();
        victory.Build((RectTransform)transform, gm);

        // How-to-play card that waits for a tap at the start of every round,
        // centred where the countdown number shows (in the hint's parent).
        var introParent = (RectTransform)hint.transform.parent;
        var corners = new Vector3[4];
        countdownText.rectTransform.GetWorldCorners(corners);
        Vector3 center = introParent.InverseTransformPoint((corners[0] + corners[2]) * 0.5f);
        intro = gameObject.AddComponent<RoundIntro>();
        intro.Build(introParent, center, gm);

        indicators.AddRange(powerUpRow.GetComponentsInChildren<PowerUpIndicator>(true));

        pausePanel.Hide(true);
        gameOverPanel.Hide(true);

        OnScoreChanged(gm.Score, 0);
        OnStateChanged(gm.State);
    }

    private void OnDestroy()
    {
        Ads.ShowBanner(false); // leaving the game scene
        if (gm == null) return;
        gm.StateChanged -= OnStateChanged;
        gm.ScoreChanged -= OnScoreChanged;
        gm.CountdownTick -= OnCountdownTick;
    }

    private void Update()
    {
        foreach (PowerUpIndicator ind in indicators)
            ind.SetFraction(gm.PowerUpFraction(ind.Type));
    }

    // ---------------- EVENTS ----------------

    private void OnStateChanged(GameManager.GameState state)
    {
        if (resultRoutine != null)
        {
            StopCoroutine(resultRoutine);
            resultRoutine = null;
        }

        bool inRound = state == GameManager.GameState.Countdown || state == GameManager.GameState.Playing;

        pauseButton.gameObject.SetActive(inRound);
        // When play starts the text stays up for "GO!", which hides itself (FadeOutGo).
        if (state != GameManager.GameState.Playing)
            countdownText.gameObject.SetActive(state == GameManager.GameState.Countdown && !gm.WaitingForTap);
        if (state == GameManager.GameState.Countdown && gm.WaitingForTap) intro.Show();
        else if (state == GameManager.GameState.Countdown || state == GameManager.GameState.Playing) intro.FadeOut();
        else intro.Hide();

        // Banner ad only while the snake moves (after the tap-anywhere intro
        // card), in the space left for it (below the board, or below the
        // D-pad); never under a panel's buttons.
        Ads.ShowBanner(inRound && !gm.WaitingForTap && Board.Instance != null && Board.Instance.HasBannerSpace);

        pausePanel.SetShown(state == GameManager.GameState.Paused);

        if (state == GameManager.GameState.GameOver)
            resultRoutine = StartCoroutine(ShowResult());
        else
        {
            if (gameOverPanel.IsShown) gameOverPanel.Hide();
            victory.Hide();
        }

        RefreshBest();
    }

    // In Levels mode the BEST line shows progress toward the level's goal.
    private void RefreshBest()
    {
        bestText.text = gm.IsLevels
            ? "GOAL " + Mathf.Min(gm.FoodsEaten, gm.CurrentLevel.goal) + "/" + gm.CurrentLevel.goal
            : "BEST " + gm.Best;
    }

    private void OnScoreChanged(int score, int delta)
    {
        scoreText.text = score.ToString();
        if (gm.IsLevels) RefreshBest();

        if (delta > 0)
        {
            if (scorePunch != null) StopCoroutine(scorePunch);
            scorePunch = StartCoroutine(Punch(scoreText.rectTransform, 0.25f));
        }
    }

    private void OnCountdownTick(int value)
    {
        countdownText.gameObject.SetActive(true);
        countdownText.text = value > 0 ? value.ToString() : "GO!";
        countdownText.color = value > 0 ? Theme.Text : Theme.Mint;

        if (countPunch != null) StopCoroutine(countPunch);
        countPunch = StartCoroutine(value > 0
            ? Punch(countdownText.rectTransform, 0.4f)
            : FadeOutGo());
    }

    private IEnumerator FadeOutGo()
    {
        RectTransform rt = countdownText.rectTransform;
        for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.45f;
            rt.localScale = Vector3.one * Mathf.Lerp(1.3f, 1.8f, k);
            countdownText.alpha = 1f - k;
            yield return null;
        }

        countdownText.alpha = 1f;
        rt.localScale = Vector3.one;
        countdownText.gameObject.SetActive(false);
        countPunch = null;
    }

    private IEnumerator ShowResult()
    {
        // A crash plays its whole death animation first, then a short beat.
        bool crashed = !gm.LevelWon && !gm.BoardCleared;
        float delay = gm.LevelWon ? resultDelay * 0.5f
                    : crashed ? gm.DeathSequenceSeconds + resultDelay * 0.5f
                    : resultDelay;
        yield return new WaitForSecondsRealtime(delay);

        if ((gm.LevelWon || gm.BoardCleared) && TryShowVictory())
        {
            resultRoutine = null;
            yield break;
        }

        resultTitle.text = gm.IsLevels ? "TRY AGAIN" : gm.BoardCleared ? "BOARD CLEARED!" : "GAME OVER";
        resultTitle.color = gm.BoardCleared ? Theme.Mint : Theme.Coral;
        finalScoreText.text = gm.Score.ToString();
        finalBestText.text = gm.IsLevels
            ? "GOAL  " + gm.FoodsEaten + " / " + gm.CurrentLevel.goal
            : "BEST  " + gm.Best;
        newBestBadge.SetActive(gm.IsNewBest);
        coinsEarnedText.text = "+" + gm.CoinsEarned;

        RefreshAdButtons(true);
        gameOverPanel.Show();

        if (gm.IsNewBest) AudioManager.Play(Sfx.NewBest);
        else if (gm.CoinsEarned > 0) AudioManager.Play(Sfx.Coin);

        // Count the score up for a bit of drama.
        for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
        {
            finalScoreText.text = Mathf.RoundToInt(Mathf.Lerp(0, gm.Score, t / 0.6f)).ToString();
            yield return null;
        }

        finalScoreText.text = gm.Score.ToString();
        resultRoutine = null;
    }

    // ---------------- AD BUTTONS ----------------

    private void BuildAdButtons()
    {
        var again = (RectTransform)againButton.transform;
        Vector2 pos = new Vector2(0f, again.anchoredPosition.y + again.rect.height * (1f - again.pivot.y) + 30f);
        ExtrasArt art = ExtrasArt.Instance;
        if (art == null) return;

        continueButton = UiKit.PillButton(again.parent, "ContinueAdButton", "CONTINUE (AD)", art.play,
            Theme.Cyan, Theme.Ink, UiKit.Bottom, pos, new Vector2(400, 120), 36);
        doubleButton = UiKit.PillButton(again.parent, "DoubleAdButton", "2X COINS (AD)", art.coin,
            Theme.Yellow, Theme.Ink, UiKit.Bottom, pos, new Vector2(400, 120), 36);

        continueButton.onClick.AddListener(() => Watch(gm.ContinueRound));
        doubleButton.onClick.AddListener(() => Watch(() =>
        {
            gm.DoubleCoins();
            coinsEarnedText.text = "+" + gm.CoinsEarned;
            AudioManager.Play(Sfx.Coin);
        }));

        continueButton.gameObject.SetActive(false);
        doubleButton.gameObject.SetActive(false);
    }

    private void Watch(System.Action reward)
    {
        // One ad per result: neither offer can be tapped again.
        continueButton.interactable = doubleButton.interactable = false;
        Ads.ShowRewarded(earned =>
        {
            if (earned) reward();
            if (gm.State == GameManager.GameState.GameOver) RefreshAdButtons(false);
        });
    }

    /// <summary>Shows the offers that apply; the card is taller while there are any.</summary>
    private void RefreshAdButtons(bool offer)
    {
        if (continueButton == null) return;

        bool canContinue = offer && Ads.RewardedReady && gm.CanContinue;
        bool canDouble = offer && Ads.RewardedReady && gm.CanDoubleCoins;

        continueButton.interactable = doubleButton.interactable = true;
        continueButton.gameObject.SetActive(canContinue);
        doubleButton.gameObject.SetActive(canDouble);
        SetX(continueButton, canDouble ? -210f : 0f);
        SetX(doubleButton, canContinue ? 210f : 0f);

        bool show = canContinue || canDouble;
        if (show == adRowShown) return;
        adRowShown = show;

        var grow = new Vector2(0f, show ? AdRowHeight : -AdRowHeight);
        var card = (RectTransform)againButton.transform.parent;
        card.sizeDelta += grow;
        if (card.parent is RectTransform fit && fit.GetComponent<FitInParent>() != null) fit.sizeDelta += grow;
    }

    private static void SetX(Button b, float x)
    {
        var rt = (RectTransform)b.transform;
        rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
    }

    private bool TryShowVictory()
    {
        if (ExtrasArt.Instance == null) return false;
        victory.Show();
        return true;
    }

    private static IEnumerator Punch(RectTransform rt, float amount)
    {
        for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.25f;
            rt.localScale = Vector3.one * (1f + amount * (1f - k) * (1f - k));
            yield return null;
        }

        rt.localScale = Vector3.one;
    }
}
