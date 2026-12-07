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

    /// <summary>The snake only moves while this is true.</summary>
    public bool Running { get; set; }

    /// <summary>Walls wrap around instead of killing.</summary>
    public bool WrapWalls { get; set; }

    /// <summary>The snake can pass through its own body.</summary>
    public bool Ghost { get; set; }

    /// <summary>Multiplies the time per step (above 1 = slower).</summary>
    public float SpeedFactor { get; set; } = 1f;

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

        moveTimer += Time.deltaTime;

        // A long frame could cover more than one step; keep the grid honest.
        int guard = 0;
        while (moveTimer >= StepDuration && !IsDead && guard++ < 4)
        {
            moveTimer -= StepDuration;
            Step();
        }
    }

    // ---------------- INPUT ----------------

    private void QueueTurn(Vector2Int dir)
    {
        if (IsDead || GameManager.Instance == null || !GameManager.Instance.AcceptsInput)
            return;

        // Compare against the last *queued* turn so quick double-swipes work.
        Vector2Int last = turnQueue.Count > 0 ? turnQueue[turnQueue.Count - 1] : direction;

        if (dir == last || dir == -last || turnQueue.Count >= maxQueuedTurns)
            return;

        turnQueue.Add(dir);
    }

    // ---------------- MOVEMENT ----------------

    private void Step()
    {
        Board board = Board.Instance;

        if (turnQueue.Count > 0)
        {
            direction = turnQueue[0];
            turnQueue.RemoveAt(0);
            Turned?.Invoke();
        }

        Vector2Int next = cells[0] + direction;

        if (!board.IsInside(next))
        {
            if (WrapWalls)
            {
                next = board.Wrap(next);
            }
            else
            {
                Die();
                return;
            }
        }

        bool tailMoves = pendingGrowth == 0;

        if (!Ghost && HitsBody(next, tailMoves))
        {
            Die();
            return;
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
        moveTimer = 0f;
        moveDelay = startMoveDelay;
        pendingGrowth = 0;

        int length = Mathf.Clamp(startLength, 2, board.width - 2);
        Vector2Int head = new Vector2Int(
            Mathf.Clamp(board.width / 2, length, board.width - 2),
            board.height / 2);

        cells.Clear();
        for (int i = 0; i < length; i++)
            cells.Add(head - direction * i);

        // Pretend the snake just stepped, so the first frame draws it mid-glide.
        tailFrom = cells[cells.Count - 1] - direction;
    }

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
