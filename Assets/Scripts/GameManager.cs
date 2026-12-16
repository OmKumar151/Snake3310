using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;


/// <summary>
/// Runs a round in the Game scene: countdown, scoring, pickups, power-ups,
/// pause and game over. UI listens to the events (see GameUI).
/// </summary>
[DefaultExecutionOrder(-50)]
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState
    {
        Countdown,
        Playing,
        Paused,
        GameOver
    }

    [Header("References")]
    public SnakeController snake;
    public SnakeView snakeView;
    public PickupManager pickups;

    [Header("Round")]
    [Tooltip("Seconds of 3-2-1 before a round starts or resumes.")]
    public float countdownSeconds = 3f;

    [Header("Haptics (ms)")]
    public int eatVibrationMs = 12;
    public int powerUpVibrationMs = 25;
    public int deathVibrationMs = 140;

    [Header("Death")]
    [Tooltip("Seconds the dead snake holds still after the hit before the grey starts.")]
    public float deathHitPause = 0f;
    [Tooltip("Seconds for the snake to fade to grey from head to tail.")]
    public float deathWaveTime = 0.25f;

    /// <summary>How long the crash animation runs, from the hit to the whole snake grey.</summary>
    public float DeathSequenceSeconds => deathHitPause + deathWaveTime;

    public GameState State { get; private set; } = GameState.Countdown;
    public GameMode Mode { get; private set; }
    public int Score { get; private set; }
    public int Best { get; private set; }
    public bool IsNewBest { get; private set; }
    public bool BoardCleared { get; private set; }
    public int CoinsEarned { get; private set; }
    public int FoodsEaten { get; private set; }

    // Levels mode
    /// <summary>The maze being played (null outside Levels mode).</summary>
    public Levels.Level CurrentLevel { get; private set; }
    public int LevelIndex { get; private set; }
    public bool LevelWon { get; private set; }
    /// <summary>Stars for this clear (0 if not cleared).</summary>
    public int Stars { get; private set; }
    public bool FirstClear { get; private set; }
    /// <summary>Coins for clearing the level the first time (part of CoinsEarned).</summary>
    public int LevelReward { get; private set; }
    /// <summary>Seconds of play this round (pauses and countdowns don't count).</summary>
    public float RoundTime { get; private set; }

    public bool IsLevels => CurrentLevel != null;

    /// <summary>The round's coins were doubled by watching an ad.</summary>
    public bool CoinsDoubled { get; private set; }

    /// <summary>A crashed round can be continued once, by watching an ad.</summary>
    public bool CanContinue => State == GameState.GameOver && !LevelWon && !BoardCleared && !continued && !CoinsDoubled;
    public bool CanDoubleCoins => State == GameState.GameOver && CoinsEarned > 0 && !CoinsDoubled;

    /// <summary>
    /// A new round shows the how-to-play card and waits here, before the
    /// 3-2-1, until the player taps, swipes or presses a key.
    /// </summary>
    public bool WaitingForTap { get; private set; }

    /// <summary>Turns are only buffered while counting down or playing.</summary>
    public bool AcceptsInput => State == GameState.Playing || State == GameState.Countdown;

    public event Action<GameState> StateChanged;
    public event Action<int, int> ScoreChanged;     // score, delta
    public event Action<int> CountdownTick;         // 3, 2, 1, then 0 for GO
    public event Action<PowerUpData> PowerUpStarted;
    public event Action<PowerUpType> PowerUpEnded;

    private readonly Dictionary<PowerUpType, float> powerUps = new Dictionary<PowerUpType, float>();
    private readonly List<PowerUpType> expired = new List<PowerUpType>();

    private float countdownTimer;
    private int countdownValue;
    private float powerUpTimer;
    private bool resuming;
    private Coroutine deathRoutine;
    private int goldenEaten;
    private int powerUpsTaken;

    // What EndRound has already paid and recorded: a continued round ends twice.
    private bool continued;
    private int coinsPaid, foodsRecorded, goldenRecorded, powerUpsRecorded;

    private GameConfig Config => GameConfig.Instance;

    // ---------------- LIFECYCLE ----------------

    private void Awake()
    {
        Instance = this;

        Mode = GameSession.Mode;
        Best = SaveData.GetBest(Mode);

        if (FindAnyObjectByType<SwipeInput>() == null)
            gameObject.AddComponent<SwipeInput>();

        if (pickups == null) pickups = GetComponent<PickupManager>();
        if (snakeView == null && snake != null) snakeView = snake.GetComponent<SnakeView>();

        if (Mode == GameMode.Levels)
        {
            LevelIndex = Mathf.Clamp(GameSession.Level, 0, Levels.Count - 1);
            CurrentLevel = Levels.All[LevelIndex];
        }
    }

    private void OnEnable()
    {
        SwipeInput.DirectionPressed += OnDirectionPressed;
        if (snake == null) return;
        snake.Stepped += OnSnakeStepped;
        snake.Died += OnSnakeDied;
    }

    private void OnDisable()
    {
        SwipeInput.DirectionPressed -= OnDirectionPressed;
        if (snake == null) return;
        snake.Stepped -= OnSnakeStepped;
        snake.Died -= OnSnakeDied;
    }

    private void Start()
    {
        StartRound();
    }

    private void Update()
    {
        // Escape == Android back button.
        if (Input.GetKeyDown(KeyCode.Escape))
            HandleBack();

        if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Space))
        {
            if (State == GameState.Paused) ResumeGame();
            else PauseGame();
        }

        switch (State)
        {
            case GameState.Countdown:
                if (WaitingForTap)
                {
                    if (TapToStartPressed()) StartCountdownAfterTap();
                }
                else
                {
                    TickCountdown();
                }
                break;

            case GameState.Playing:
                RoundTime += Time.deltaTime;
                TickPowerUps(Time.deltaTime);
                TickPowerUpSpawns(Time.deltaTime);
                break;
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) PauseGame();
    }

#if !UNITY_EDITOR
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) PauseGame();
    }
#endif

    private void HandleBack()
    {
        switch (State)
        {
            case GameState.Countdown:
            case GameState.Playing:
                PauseGame();
                break;
            case GameState.Paused:
                ResumeGame();
                break;
            case GameState.GameOver:
                GoToMenu();
                break;
        }
    }

    // ---------------- STATE CONTROL ----------------

    public void StartRound()
    {
        StopDeath();
        Score = 0;
        CoinsEarned = 0;
        FoodsEaten = 0;
        IsNewBest = false;
        BoardCleared = false;
        LevelWon = false;
        Stars = 0;
        FirstClear = false;
        LevelReward = 0;
        RoundTime = 0f;
        goldenEaten = 0;
        powerUpsTaken = 0;
        continued = false;
        CoinsDoubled = false;
        coinsPaid = foodsRecorded = goldenRecorded = powerUpsRecorded = 0;
        ScoreChanged?.Invoke(Score, 0);

        // Undo the last round's red crash frame and the pause menu's quiet music.
        Board.Instance.SetWrapLook(Mode == GameMode.NoWalls);
        AudioManager.SetMusicDucked(false);

        ClearPowerUps(silent: true);
        powerUpTimer = UnityEngine.Random.Range(Config.powerUpInterval.x, Config.powerUpInterval.y) * 0.6f;

        snake.WrapWalls = Mode == GameMode.NoWalls;

        // Speed from Settings (Relaxed / Normal / Fast); levels get a little faster as they go.
        SnakeSpeed speed = SnakeSpeed.Current;
        snake.minMoveDelay = speed.fastest;
        snake.speedUpPerFood = speed.speedUpPerFood;
        snake.graceTime = speed.grace;
        snake.startMoveDelay = speed.start;

        Board board = Board.Instance;
        if (IsLevels)
        {
            snake.startMoveDelay = speed.start * CurrentLevel.startDelay / SnakeSpeed.All[1].start;
            board.SetWalls(Levels.BuildWalls(CurrentLevel, board.width, board.height,
                snake.StartHead(board), snake.StartLength(board)));
        }
        else
        {
            board.SetWalls(null);
        }

        snake.ResetSnake();
        snakeView.ResetVisuals();

        pickups.ClearAll();
        pickups.SpawnFood();

        resuming = false;
        BeginCountdown();
    }

    public void RestartGame() => StartRound();

    /// <summary>
    /// Carries on after a crash, keeping the score and speed. The snake goes
    /// back to its start position and length, which is always a safe place.
    /// </summary>
    public void ContinueRound()
    {
        if (!CanContinue) return;
        continued = true;
        StopDeath();
        Board.Instance.SetWrapLook(Mode == GameMode.NoWalls);

        snake.Revive();
        snakeView.ResetVisuals();
        pickups.ClearAll();
        pickups.SpawnFood();

        resuming = false;
        BeginCountdown();
    }

    public void DoubleCoins()
    {
        if (!CanDoubleCoins) return;
        CoinsDoubled = true;
        SaveData.AddCoins(CoinsEarned);
        CoinsEarned *= 2;
    }

    public void PauseGame()
    {
        if (State != GameState.Playing && State != GameState.Countdown)
            return;

        snake.Running = false;
        AudioManager.SetMusicDucked(true);
        SetState(GameState.Paused);
    }

    public void ResumeGame()
    {
        if (State != GameState.Paused) return;

        AudioManager.SetMusicDucked(false);
        resuming = true;
        BeginCountdown();
    }

    public void GoToMenu()
    {
        AudioManager.SetMusicDucked(false);
        Services.LoadScene(Services.MenuScene);
    }

    private void BeginCountdown(bool afterTap = false)
    {
        // A fresh round (or a pause before the first tap) waits for a tap.
        if (!afterTap && (!resuming || WaitingForTap))
        {
            WaitingForTap = true;
            SetState(GameState.Countdown);
            return;
        }

        float seconds = resuming ? Mathf.Min(countdownSeconds, 2f) : countdownSeconds;

        if (seconds <= 0f)
        {
            StartPlaying();
            return;
        }

        countdownTimer = seconds;
        countdownValue = Mathf.CeilToInt(countdownTimer);

        SetState(GameState.Countdown);
        CountdownTick?.Invoke(countdownValue);
        AudioManager.Play(Sfx.Tick);
    }

    // A swipe, arrow key or D-pad press also starts the round (and turns).
    private void OnDirectionPressed(Vector2Int dir)
    {
        if (State == GameState.Countdown && WaitingForTap) StartCountdownAfterTap();
    }

    private void StartCountdownAfterTap()
    {
        WaitingForTap = false;
        resuming = false;
        BeginCountdown(afterTap: true);
    }

    private static bool TapToStartPressed()
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.phase == TouchPhase.Began && !OverUI(t.fingerId)) return true;
        }
        if (Input.touchCount == 0 && Input.GetMouseButtonDown(0) && !OverUI(-1)) return true;

        // Keyboard / controller (Escape and P are pause, handled elsewhere).
        return Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1)
               && !Input.GetKeyDown(KeyCode.Escape) && !Input.GetKeyDown(KeyCode.P)
               && !Input.GetKeyDown(KeyCode.Space);
    }

    private static bool OverUI(int pointerId)
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null) return false;
        return pointerId < 0 ? es.IsPointerOverGameObject() : es.IsPointerOverGameObject(pointerId);
    }

    private void TickCountdown()
    {
        countdownTimer -= Time.unscaledDeltaTime;

        if (countdownTimer <= 0f)
        {
            CountdownTick?.Invoke(0);
            AudioManager.Play(Sfx.Go);
            StartPlaying();
            return;
        }

        int value = Mathf.CeilToInt(countdownTimer);
        if (value != countdownValue)
        {
            countdownValue = value;
            CountdownTick?.Invoke(value);
            AudioManager.Play(Sfx.Tick);
        }
    }

    private void StartPlaying()
    {
        snake.Running = true;
        SetState(GameState.Playing);
    }

    private void SetState(GameState newState)
    {
        State = newState;

        bool active = newState == GameState.Playing || newState == GameState.Countdown;
        Screen.sleepTimeout = active ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;

        StateChanged?.Invoke(newState);
    }

    // ---------------- GAMEPLAY ----------------

    private void OnSnakeStepped()
    {
        Vector2Int head = snake.GetHeadPosition();
        int magnet = HasPowerUp(PowerUpType.Magnet) ? Config.magnetRadius : 0;

        List<Pickup> hits = pickups.CollectAt(head, magnet);
        bool needFood = false;

        // Copy: collecting can spawn new pickups.
        var collected = new List<Pickup>(hits);
        foreach (Pickup p in collected)
        {
            p.Collect(snakeView.Head, snake.StepDuration);
            pickups.Release(p);

            if (p.IsPowerUp)
            {
                ActivatePowerUp(p.PowerUp, p.transform.position);
            }
            else
            {
                EatFood(p);
                if (!p.Food.bonus) needFood = true;
            }
        }

        if (IsLevels && FoodsEaten >= CurrentLevel.goal)
        {
            LevelWon = true;
            EndRound();
            return;
        }

        if (needFood && !pickups.SpawnFood())
        {
            // No free cell left: the snake fills the board.
            BoardCleared = true;
            EndRound();
        }
    }

    private void EatFood(Pickup p)
    {
        FoodData food = p.Food;
        int multiplier = HasPowerUp(PowerUpType.Double) ? 2 : 1;
        int points = food.points * multiplier;

        Score += points;
        FoodsEaten++;
        if (food.bonus) goldenEaten++;
        ScoreChanged?.Invoke(Score, points);

        snake.Grow(food.growth);
        snake.SpeedUp();
        snakeView.Pulse();

        Vector3 pos = Board.Instance.GridToWorld(p.Cell);
        FxManager.Burst(pos, food.color, food.bonus ? 18 : 10, food.bonus ? 5f : 3.5f);
        FxManager.FloatText(pos, "+" + points, multiplier > 1 ? Theme.Orange : Theme.Text, food.bonus ? 6f : 4.5f);

        if (food.bonus)
        {
            FxManager.Ring(pos, food.color, 2.6f);
            AudioManager.Play(Sfx.Bonus);
            Haptics.Vibrate(eatVibrationMs * 2, androidOnly: true);
        }
        else
        {
            // Pitch climbs a little as the snake grows: subtle sense of progress.
            AudioManager.Play(Sfx.Eat, 1f + Mathf.Min(0.35f, FoodsEaten * 0.01f));
            Haptics.Vibrate(eatVibrationMs, androidOnly: true);

            if (!pickups.HasBonus && UnityEngine.Random.value < Config.bonusFoodChance)
                pickups.SpawnBonus();
        }
    }

    private void OnSnakeDied()
    {
        ClearPowerUps(silent: true);

        // Everything that says "you died" happens on the hit itself: the head
        // bumps into what it hit, X eyes, a red flash, sound, shake, buzz.
        // Then a short hold and the grey runs down the body. The round is
        // over now; the results panel waits for the animation (GameUI).
        snakeView.Crash();
        snakeView.SetDead(true, deathWaveTime, deathHitPause);
        AudioManager.Play(Sfx.Die);
        Haptics.Vibrate(deathVibrationMs);
        CameraShake.Shake(0.35f, 0.4f);
        Board.Instance.FlashFrame(Theme.Coral);
        FxManager.Burst(snakeView.Head.position + (Vector3)(Vector2)snake.Direction * 0.4f, Theme.Coral, 16, 5f);

        EndRound();

        StopDeath();
        deathRoutine = StartCoroutine(DeathSequence());
    }

    // Small grey puffs that follow the grey down the body, head to tail.
    private IEnumerator DeathSequence()
    {
        yield return new WaitForSeconds(deathHitPause);

        Board board = Board.Instance;
        var grey = new Color(0.6f, 0.6f, 0.66f);
        int last = snake.Length - 1;
        int puffs = Mathf.Min(8, last);
        for (int i = 1; i <= puffs; i++)
        {
            yield return new WaitForSeconds(deathWaveTime / (puffs + 1));
            int cell = Mathf.RoundToInt(i * last / (float)puffs);
            if (cell <= last) FxManager.Burst(board.GridToWorld(snake.Cells[cell]), grey, 5, 2f);
        }

        deathRoutine = null;
    }

    private void StopDeath()
    {
        if (deathRoutine != null) StopCoroutine(deathRoutine);
        deathRoutine = null;
    }

    private void EndRound()
    {
        snake.Running = false;

        if (IsLevels)
        {
            // Levels keep stars instead of a best score.
            if (LevelWon)
            {
                Stars = Levels.StarsFor(CurrentLevel, RoundTime);
                FirstClear = Levels.RecordClear(LevelIndex, Stars);
                if (FirstClear) LevelReward = CurrentLevel.reward;
            }
        }
        else if (Score > Best)
        {
            Best = Score;
            IsNewBest = Score > 0;
            SaveData.SetBest(Mode, Best);
        }

        CoinsEarned = Score * Config.coinsPerPoint + LevelReward;
        if (CoinsEarned > coinsPaid) SaveData.AddCoins(CoinsEarned - coinsPaid);
        coinsPaid = CoinsEarned;

        if (!continued) SaveData.GamesPlayed++;
        PlayerPrefs.Save();

        Achievements.RecordRound(FoodsEaten - foodsRecorded, goldenEaten - goldenRecorded,
            powerUpsTaken - powerUpsRecorded, snake.Length, Score);
        foodsRecorded = FoodsEaten;
        goldenRecorded = goldenEaten;
        powerUpsRecorded = powerUpsTaken;

        SetState(GameState.GameOver);
    }

    // ---------------- POWER-UPS ----------------

    public bool HasPowerUp(PowerUpType type) => powerUps.ContainsKey(type);

    /// <summary>0..1 time remaining for an active power-up (0 if inactive).</summary>
    public float PowerUpFraction(PowerUpType type)
    {
        if (!powerUps.TryGetValue(type, out float left)) return 0f;

        PowerUpData data = Config.GetPowerUp(type);
        return data != null && data.duration > 0f ? Mathf.Clamp01(left / data.duration) : 0f;
    }

    private void ActivatePowerUp(PowerUpData data, Vector3 pos)
    {
        powerUps[data.type] = data.duration;
        powerUpsTaken++;
        ApplyPowerUps();

        AudioManager.Play(Sfx.PowerUp);
        Haptics.Vibrate(powerUpVibrationMs, androidOnly: true);
        FxManager.Burst(pos, data.color, 16, 5f);
        FxManager.Ring(pos, data.color, 3f);
        FxManager.FloatText(pos, data.displayName.ToUpperInvariant() + "!", data.color, 4.5f);
        snakeView.Flash(data.color);
        snakeView.Pulse();

        PowerUpStarted?.Invoke(data);
    }

    private void TickPowerUps(float dt)
    {
        if (powerUps.Count == 0) return;

        expired.Clear();
        var keys = new List<PowerUpType>(powerUps.Keys);
        foreach (PowerUpType type in keys)
        {
            float left = powerUps[type] - dt;
            if (left <= 0f) expired.Add(type);
            else powerUps[type] = left;
        }

        foreach (PowerUpType type in expired)
        {
            powerUps.Remove(type);
            AudioManager.Play(Sfx.PowerDown);
            PowerUpEnded?.Invoke(type);
        }

        if (expired.Count > 0) ApplyPowerUps();
    }

    private void TickPowerUpSpawns(float dt)
    {
        if (Config.powerUps.Length == 0 || pickups.HasPowerUp) return;

        powerUpTimer -= dt;
        if (powerUpTimer > 0f) return;

        pickups.SpawnPowerUp();
        powerUpTimer = UnityEngine.Random.Range(Config.powerUpInterval.x, Config.powerUpInterval.y);
    }

    private void ApplyPowerUps()
    {
        snake.Ghost = HasPowerUp(PowerUpType.Ghost);
        snake.SpeedFactor = HasPowerUp(PowerUpType.Slow) ? Config.slowFactor : 1f;
    }

    private void ClearPowerUps(bool silent)
    {
        var active = new List<PowerUpType>(powerUps.Keys);
        powerUps.Clear();
        ApplyPowerUps();

        if (silent) return;
        foreach (PowerUpType t in active) PowerUpEnded?.Invoke(t);
    }
}
