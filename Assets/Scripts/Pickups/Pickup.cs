using System;
using UnityEngine;

/// <summary>
/// Something on the board the snake can collect: a food or a power-up.
/// Handles its own pop-in, idle bob, expiry blink and "being eaten" animation.
/// Each food / power-up has its own prefab in Assets/Prefabs/Pickups.
/// </summary>
public class Pickup : MonoBehaviour
{
    [Header("Parts")]
    public SpriteRenderer main;
    public SpriteRenderer glow;

    /// <summary>The prefab this instance came from (for pooling).</summary>
    public Pickup Source { get; set; }

    public Vector2Int Cell { get; private set; }
    public FoodData Food { get; private set; }
    public PowerUpData PowerUp { get; private set; }
    public bool IsPowerUp => PowerUp != null;
    public bool IsBonus => Food != null && Food.bonus;
    public bool Active { get; private set; }
    public Color Color => IsPowerUp ? PowerUp.color : Food.color;

    /// <summary>Raised when a timed pickup runs out.</summary>
    public event Action<Pickup> Expired;

    private float age;
    private float lifetime;
    private float seed;

    private bool collecting;
    private float collectTime;
    private float collectDuration;
    private Vector3 collectFrom;
    private Transform collectTarget;

    private const float SpawnTime = 0.28f;
    private const float Size = 0.86f;

    public void ShowFood(FoodData food, Vector2Int cell)
    {
        Food = food;
        PowerUp = null;
        Begin(food.color, cell, food.bonus ? food.lifetime : 0f);
    }

    public void ShowPowerUp(PowerUpData power, Vector2Int cell, float life)
    {
        Food = null;
        PowerUp = power;
        Begin(power.color, cell, life);
    }

    private void Begin(Color color, Vector2Int cell, float life)
    {
        Cell = cell;
        main.color = Color.white;
        glow.color = color.WithAlpha(IsPowerUp || IsBonus ? 0.55f : 0.3f);

        transform.position = Board.Instance.GridToWorld(cell);
        transform.localScale = Vector3.zero;

        age = 0f;
        lifetime = life;
        seed = UnityEngine.Random.value * 10f;
        collecting = false;
        Active = true;
        gameObject.SetActive(true);
    }

    /// <summary>Plays the eaten animation, flying into <paramref name="target"/>.</summary>
    public void Collect(Transform target, float duration)
    {
        Active = false;
        collecting = true;
        collectTime = 0f;
        collectDuration = Mathf.Max(0.05f, duration);
        collectFrom = transform.position;
        collectTarget = target;
    }

    public void Hide()
    {
        Active = false;
        collecting = false;
        gameObject.SetActive(false);
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        if (collecting)
        {
            collectTime += dt;
            float k = Mathf.Clamp01(collectTime / collectDuration);
            Vector3 to = collectTarget != null ? collectTarget.position : collectFrom;

            transform.position = Vector3.Lerp(collectFrom, to, k * k);
            transform.localScale = Vector3.one * Size * (1f - k) * (1f + 0.3f * Mathf.Sin(k * Mathf.PI));

            if (k >= 1f) Hide();
            return;
        }

        // Pickups freeze with the game (pause, game over).
        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing &&
            GameManager.Instance.State != GameManager.GameState.Countdown)
            return;

        age += dt;

        // Pop in with a little overshoot.
        float spawn = Mathf.Clamp01(age / SpawnTime);
        float pop = 1f + Mathf.Sin(spawn * Mathf.PI) * 0.25f * (1f - spawn);
        float bob = 1f + 0.06f * Mathf.Sin((Time.time + seed) * 4f);

        transform.localScale = Vector3.one * Size * EaseOutBack(spawn) * (spawn < 1f ? pop : bob);

        if (IsPowerUp)
            main.transform.localRotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Sin((Time.time + seed) * 3f));

        glow.transform.localScale = Vector3.one * (1.7f + 0.2f * Mathf.Sin((Time.time + seed) * 5f));

        if (lifetime > 0f)
        {
            float left = lifetime - age;

            // Blink faster as time runs out.
            if (left < 2.5f)
            {
                float rate = Mathf.Lerp(18f, 6f, left / 2.5f);
                bool visible = Mathf.Sin(age * rate) > -0.3f;
                main.color = new Color(1f, 1f, 1f, visible ? 1f : 0.25f);
            }

            if (left <= 0f)
            {
                Hide();
                Expired?.Invoke(this);
            }
        }
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
}
