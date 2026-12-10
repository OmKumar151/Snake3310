using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns, tracks and recycles pickups. Always keeps one regular food on
/// the board; bonus foods and power-ups come and go.
/// </summary>
public class PickupManager : MonoBehaviour
{
    [Tooltip("Where spawned food and power-ups go in the Hierarchy.")]
    public Transform container;

    private readonly List<Pickup> active = new List<Pickup>();
    private readonly List<Pickup> pool = new List<Pickup>();
    private readonly List<Vector2Int> freeCells = new List<Vector2Int>();
    private readonly List<Pickup> hits = new List<Pickup>();

    public IReadOnlyList<Pickup> Active => active;

    private GameConfig Config => GameConfig.Instance;

    public bool HasPowerUp
    {
        get
        {
            foreach (Pickup p in active) if (p.IsPowerUp) return true;
            return false;
        }
    }

    public bool HasBonus
    {
        get
        {
            foreach (Pickup p in active) if (p.IsBonus) return true;
            return false;
        }
    }

    // ---------------- SPAWNING ----------------

    /// <summary>Places a regular food. Returns false if the board is full.</summary>
    public bool SpawnFood()
    {
        FoodData food = PickFood(bonus: false);
        if (food == null || !TryFreeCell(out Vector2Int cell, avoidHead: true)) return false;

        Get(food.prefab).ShowFood(food, cell);
        return true;
    }

    public void SpawnBonus()
    {
        FoodData food = PickFood(bonus: true);
        if (food == null || !TryFreeCell(out Vector2Int cell, avoidHead: true)) return;

        Get(food.prefab).ShowFood(food, cell);
    }

    public void SpawnPowerUp()
    {
        PowerUpData[] all = Config.powerUps;
        if (all.Length == 0 || !TryFreeCell(out Vector2Int cell, avoidHead: true)) return;

        PowerUpData power = all[Random.Range(0, all.Length)];
        Get(power.prefab).ShowPowerUp(power, cell, Config.powerUpLifetime);
    }

    private FoodData PickFood(bool bonus)
    {
        float total = 0f;
        foreach (FoodData f in Config.foods)
            if (f.bonus == bonus) total += Mathf.Max(0f, f.weight);

        if (total <= 0f) return null;

        float roll = Random.value * total;
        foreach (FoodData f in Config.foods)
        {
            if (f.bonus != bonus) continue;
            roll -= Mathf.Max(0f, f.weight);
            if (roll <= 0f) return f;
        }

        return null;
    }

    private bool TryFreeCell(out Vector2Int cell, bool avoidHead)
    {
        Board board = Board.Instance;
        SnakeController snake = GameManager.Instance.snake;

        Vector2Int head = snake.GetHeadPosition();
        freeCells.Clear();

        // First pass keeps a little space in front of the head so food never
        // appears right under the player's nose; second pass takes any free cell.
        for (int pass = 0; pass < 2 && freeCells.Count == 0; pass++)
        {
            for (int x = 0; x < board.width; x++)
            {
                for (int y = 0; y < board.height; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (snake.Occupies(c) || IsTaken(c) || board.IsWall(c)) continue;

                    if (pass == 0 && avoidHead &&
                        Mathf.Abs(c.x - head.x) + Mathf.Abs(c.y - head.y) <= 2)
                        continue;

                    freeCells.Add(c);
                }
            }
        }

        if (freeCells.Count == 0)
        {
            cell = default;
            return false;
        }

        cell = freeCells[Random.Range(0, freeCells.Count)];
        return true;
    }

    private bool IsTaken(Vector2Int c)
    {
        foreach (Pickup p in active)
            if (p.Cell == c) return true;

        return false;
    }

    // ---------------- COLLECTING ----------------

    /// <summary>
    /// Pickups the head reaches this step: the one on the head cell, plus
    /// any food within <paramref name="magnetRadius"/> when the magnet is on.
    /// </summary>
    public List<Pickup> CollectAt(Vector2Int head, int magnetRadius)
    {
        hits.Clear();

        for (int i = active.Count - 1; i >= 0; i--)
        {
            Pickup p = active[i];
            Vector2Int d = p.Cell - head;
            int dist = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y));

            bool reached = dist == 0 || (magnetRadius > 0 && !p.IsPowerUp && dist <= magnetRadius);
            if (!reached) continue;

            active.RemoveAt(i);
            hits.Add(p);
        }

        return hits;
    }

    public void Release(Pickup p)
    {
        active.Remove(p);
        pool.Add(p);
    }

    public void ClearAll()
    {
        foreach (Pickup p in active)
        {
            p.Hide();
            pool.Add(p);
        }

        active.Clear();
    }

    private Pickup Get(Pickup prefab)
    {
        // Reuse an idle copy of the same prefab (skip ones still playing their eaten animation).
        Pickup p = null;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].Source == prefab && !pool[i].gameObject.activeSelf)
            {
                p = pool[i];
                pool.RemoveAt(i);
                break;
            }
        }

        if (p == null)
        {
            p = Instantiate(prefab, container != null ? container : transform);
            p.Source = prefab;
            p.Expired += OnExpired;
        }

        active.Add(p);
        return p;
    }

    private void OnExpired(Pickup p)
    {
        if (active.Remove(p) && !pool.Contains(p))
            pool.Add(p);
    }
}
