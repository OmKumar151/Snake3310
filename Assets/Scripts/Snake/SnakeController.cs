using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Grid logic for the snake: cells, turning, stepping, growing and dying.
/// It knows nothing about sprites; <see cref="SnakeView"/> draws it, using
/// <see cref="Progress"/> to glide smoothly between grid steps.
/// </summary>
public class SnakeController : MonoBehaviour
{
    [Header("Speed")]
    [FormerlySerializedAs("moveDelay")]
    [Tooltip("Seconds per cell at the start of a round.")]
    public float startMoveDelay = 0.2f;

    [Tooltip("Fastest the snake can get (seconds per cell).")]
    public float minMoveDelay = 0.075f;

    [FormerlySerializedAs("speedUpPerApple")]
    [Tooltip("How much faster each food makes the snake (seconds).")]
    public float speedUpPerFood = 0.004f;

    [Header("Body")]
    public int startLength = 4;

    [Header("Forgiveness")]
    [Tooltip("Seconds the snake holds at a wall or its body before crashing, so a late swipe still saves it.")]
    public float graceTime = 0.25f;

    [Header("Input")]
    [Tooltip("How many turns can be buffered ahead of the next step.")]
    public int maxQueuedTurns = 2;

    /// <summary>Raised after every step the snake survives.</summary>
    public event Action Stepped;

    /// <summary>Raised once when the snake crashes.</summary>
    public event Action Died;

    /// <summary>Raised when the snake actually changes direction.</summary>
    public event Action Turned;

    private readonly List<Vector2Int> cells = new List<Vector2Int>();
    private readonly List<Vector2Int> turnQueue = new List<Vector2Int>();

    private Vector2Int direction = Vector2Int.right;
    private Vector2Int tailFrom;
    private float moveTimer;
    private float moveDelay;
    private int pendingGrowth;
    private bool stalled;
    private float stallTimer;
    private bool turnDeferred;
    private float speedFactor = 1f;

    /// <summary>The snake only moves while this is true.</summary>
    public bool Running { get; set; }

    /// <summary>Walls wrap around instead of killing.</summary>
    public bool WrapWalls { get; set; }

    /// <summary>The snake can pass through its own body.</summary>
    public bool Ghost { get; set; }

    /// <summary>Multiplies the time per step (above 1 = slower).</summary>
    public float SpeedFactor
    {
        get => speedFactor;
        set
        {
            // Keep the place within the current step, so the snake doesn't
            // jump when slow motion starts or ends halfway between cells.
            if (speedFactor > 0f) moveTimer *= value / speedFactor;
            speedFactor = value;
        }
    }

    public bool IsDead { get; private set; }
    public int Length => cells.Count;
    public Vector2Int Direction => direction;
    public IReadOnlyList<Vector2Int> Cells => cells;

    /// <summary>The cell the tail left on the last step (equal to the tail when growing).</summary>
    public Vector2Int TailFrom => tailFrom;

    public float StepDuration => moveDelay * SpeedFactor;

    /// <summary>0..1: how far the snake is through the current step.</summary>
    public float Progress => IsDead ? 1f : Mathf.Clamp01(moveTimer / StepDuration);

    private void OnEnable() => SwipeInput.DirectionPressed += QueueTurn;
    private void OnDisable() => SwipeInput.DirectionPressed -= QueueTurn;

    private void Update()
    {
        if (!Running || IsDead || cells.Count == 0 || Board.Instance == null)
            return;

        // Waiting at a wall or the body: a swipe now still saves the snake.
        if (stalled)
        {
            stallTimer -= Time.deltaTime;
            if (TryStep())
            {
                stalled = false;
                moveTimer = 0f;
            }
            else if (stallTimer <= 0f)
            {
                Die();
            }
            return;
        }

        moveTimer += Time.deltaTime;

        // A long frame could cover more than one step; keep the grid honest.
        int guard = 0;
        // (Running turns off when a step ends the round, e.g. a level is won.)
        while (moveTimer >= StepDuration && !IsDead && Running && guard++ < 4)
        {
            moveTimer -= StepDuration;
            if (TryStep()) continue;

            // No grace time: crash at once, without a frame of standing still.
            if (graceTime <= 0f)
            {
                Die();
                break;
            }

            // About to crash: hold at the cell edge for a moment first.
            stalled = true;
            stallTimer = graceTime;
            turnDeferred = true; // any swipe now is taken at once
            moveTimer = StepDuration;
            break;
        }
    }

    // ---------------- INPUT ----------------

    private void QueueTurn(Vector2Int dir)
    {
        if (IsDead || GameManager.Instance == null || !GameManager.Instance.AcceptsInput)
            return;

        // While holding before a crash, the newest swipe replaces any other.
        if (stalled)
        {
            if (dir == direction || dir == -direction) return;
            turnQueue.Clear();
            turnQueue.Add(dir);
            return;
        }

        // Compare against the last *queued* turn so quick double-swipes work.
        Vector2Int last = turnQueue.Count > 0 ? turnQueue[turnQueue.Count - 1] : direction;

        if (dir == last || dir == -last || turnQueue.Count >= maxQueuedTurns)
            return;

        turnQueue.Add(dir);
    }

    // ---------------- MOVEMENT ----------------

    /// <summary>
    /// Moves one cell. Returns false (without moving) if that would crash.
    /// A turn swiped a step too early, which would crash where going straight
    /// is safe, waits one step and is taken on the next cell instead.
    /// </summary>
    private bool TryStep()
    {
        bool tailMoves = pendingGrowth == 0;
        Vector2Int dir = direction;
        bool usesTurn = false;

        if (turnQueue.Count > 0)
        {
            Vector2Int turn = turnQueue[0];
            if (turnDeferred || IsSafe(Ahead(turn), tailMoves) || !IsSafe(Ahead(direction), tailMoves))
            {
                dir = turn;
                usesTurn = true;
            }
            else
            {
                turnDeferred = true;
            }
        }

        Vector2Int next = Ahead(dir);
        if (!IsSafe(next, tailMoves))
            return false;

        if (usesTurn)
        {
            turnQueue.RemoveAt(0);
            turnDeferred = false;
            direction = dir;
            Turned?.Invoke();
        }

        cells.Insert(0, next);

        if (tailMoves)
        {
            tailFrom = cells[cells.Count - 1];
            cells.RemoveAt(cells.Count - 1);
        }
        else
        {
            // Growing: the tail stays where it is this step.
            pendingGrowth--;
            tailFrom = cells[cells.Count - 1];
        }

        Stepped?.Invoke();
        return true;
    }

    /// <summary>The cell one step from the head (wrapped in No Walls mode).</summary>
    private Vector2Int Ahead(Vector2Int dir)
    {
        Vector2Int next = cells[0] + dir;
        Board board = Board.Instance;
        if (!board.IsInside(next) && WrapWalls) next = board.Wrap(next);
        return next;
    }

    private bool IsSafe(Vector2Int cell, bool tailMoves)
    {
        Board board = Board.Instance;
        if (!board.IsInside(cell)) return false;
        if (board.IsWall(cell)) return false;   // maze walls stop even a ghost
        return Ghost || !HitsBody(cell, tailMoves);
    }

    private bool HitsBody(Vector2Int position, bool tailMoves)
    {
        // The tail moves out of the way this step unless we're growing,
        // so moving into it is allowed.
        int count = tailMoves ? cells.Count - 1 : cells.Count;

        for (int i = 0; i < count; i++)
        {
            if (cells[i] == position)
                return true;
        }

        return false;
    }

    private void Die()
    {
        IsDead = true;
        Running = false;
        stalled = false;
        turnQueue.Clear();
        moveTimer = StepDuration;

        Died?.Invoke();
    }

    // ---------------- API ----------------

    public void Grow(int amount = 1)
    {
        pendingGrowth += Mathf.Max(0, amount);
    }

    public void SpeedUp()
    {
        moveDelay = Mathf.Max(minMoveDelay, moveDelay - speedUpPerFood);
    }

    public void ResetSnake()
    {
        Board board = Board.Instance;

        IsDead = false;
        Running = false;
        Ghost = false;
        SpeedFactor = 1f;
        direction = Vector2Int.right;
        turnQueue.Clear();
        stalled = false;
        turnDeferred = false;
        moveTimer = 0f;
        moveDelay = startMoveDelay;
        pendingGrowth = 0;

        int length = StartLength(board);
        Vector2Int head = StartHead(board);

        cells.Clear();
        for (int i = 0; i < length; i++)
            cells.Add(head - direction * i);

        // Pretend the snake just stepped, so the first frame draws it mid-glide.
        tailFrom = cells[cells.Count - 1] - direction;
    }

    /// <summary>Back to the start, short again, but as fast as it was when it crashed.</summary>
    public void Revive()
    {
        float delay = moveDelay;
        ResetSnake();
        moveDelay = delay;
    }

    /// <summary>Length of the snake at the start of a round.</summary>
    public int StartLength(Board board) => Mathf.Clamp(startLength, 2, board.width - 2);

    /// <summary>Where the head starts (the body trails to the left of it).</summary>
    public Vector2Int StartHead(Board board) => new Vector2Int(
        Mathf.Clamp(board.width / 2, StartLength(board), board.width - 2),
        board.height / 2);

    public Vector2Int GetHeadPosition() => cells[0];

    /// <summary>The cell the snake will enter next (ignoring walls).</summary>
    public Vector2Int NextCell()
    {
        Vector2Int dir = turnQueue.Count > 0 ? turnQueue[0] : direction;
        return cells[0] + dir;
    }

    public bool Occupies(Vector2Int cell)
    {
        for (int i = 0; i < cells.Count; i++)
            if (cells[i] == cell) return true;

        return false;
    }
}
