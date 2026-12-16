/// <summary>
/// The three game speeds players pick in Settings (Relaxed is the default).
/// Times are seconds per cell: the snake starts at <see cref="start"/>, gets
/// a little faster with each bite and never goes faster than <see cref="fastest"/>.
/// </summary>
public readonly struct SnakeSpeed
{
    public readonly string name;
    public readonly float start, fastest, speedUpPerFood;
    /// <summary>How long the snake waits at a wall or its body before crashing, so a late swipe still saves it (0 = crash at once).</summary>
    public readonly float grace;

    private SnakeSpeed(string name, float start, float fastest, float speedUpPerFood, float grace)
    {
        this.name = name;
        this.start = start;
        this.fastest = fastest;
        this.speedUpPerFood = speedUpPerFood;
        this.grace = grace;
    }

    public static readonly SnakeSpeed[] All =
    {
        new SnakeSpeed("RELAXED", 0.24f, 0.14f, 0.002f, 0f),
        new SnakeSpeed("NORMAL", 0.20f, 0.11f, 0.003f, 0f),
        new SnakeSpeed("FAST", 0.17f, 0.08f, 0.004f, 0f),
    };

    public static SnakeSpeed Current => All[UnityEngine.Mathf.Clamp(SaveData.GameSpeed, 0, All.Length - 1)];

    /// <summary>
    /// Level times (stars) are tuned for Normal; slower speeds get
    /// proportionally more time, so stars are fair at every speed.
    /// </summary>
    public float TimeScale => start / All[1].start;
}
