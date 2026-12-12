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
        againButton.onClick.AddListener(gm.RestartGame);
        overHomeButton.onClick.AddListener(gm.GoToMenu);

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
        countdownText.gameObject.SetActive(state == GameManager.GameState.Countdown && !gm.WaitingForTap);
        if (state == GameManager.GameState.Countdown && gm.WaitingForTap) intro.Show();
        else if (state == GameManager.GameState.Countdown || state == GameManager.GameState.Playing) intro.FadeOut();
        else intro.Hide();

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
        yield return new WaitForSecondsRealtime(gm.LevelWon ? resultDelay * 0.5f : resultDelay);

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
