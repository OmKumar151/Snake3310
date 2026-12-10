using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The maze levels of Levels mode. Each level has walls, a food goal and
/// par times for 2 and 3 stars. The board's height depends on the phone,
/// so walls are drawn from the board's size rather than fixed cells: every
/// level keeps its shape on any screen.
///
/// Clearing a level unlocks the next one. Stars are kept per level (best
/// result) and travel with the cloud save.
/// </summary>
public static class Levels
{
    public class Level
    {
        public string name;
        /// <summary>Foods to eat to clear the level.</summary>
        public int goal;
        /// <summary>Seconds per cell at the start (lower = faster).</summary>
        public float startDelay;
        /// <summary>Clear within this many seconds for 3 stars / 2 stars.</summary>
        public int threeStarTime, twoStarTime;
        /// <summary>Coins for clearing it the first time.</summary>
        public int reward;
        /// <summary>Adds the walls for a board of the given size.</summary>
        public Action<Maze> build;
    }

    public static readonly Level[] All = Create();

    public static int Count => All.Length;
    public static int MaxStars => All.Length * 3;

    private const string StarsPrefix = "level_stars_";

    /// <summary>Cloud-saved keys used by levels.</summary>
    public static IEnumerable<string> SaveKeys
    {
        get
        {
            for (int i = 0; i < All.Length; i++) yield return StarsPrefix + i;
        }
    }

    // ---------------- PROGRESS ----------------

    /// <summary>Best stars on a level: 0 = not cleared yet, else 1..3.</summary>
    public static int Stars(int index) => PlayerPrefs.GetInt(StarsPrefix + index, 0);

    public static bool IsCleared(int index) => Stars(index) > 0;

    public static bool IsUnlocked(int index) =>
        index == 0 || (index > 0 && index < All.Length && IsCleared(index - 1));

    public static int TotalStars
    {
        get
        {
            int n = 0;
            for (int i = 0; i < All.Length; i++) n += Stars(i);
            return n;
        }
    }

    public static int ClearedCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < All.Length; i++) if (IsCleared(i)) n++;
            return n;
        }
    }

    /// <summary>The first level not cleared yet (or the last one).</summary>
    public static int NextToPlay
    {
        get
        {
            for (int i = 0; i < All.Length; i++) if (!IsCleared(i)) return i;
            return All.Length - 1;
        }
    }

    /// <summary>Clear time for 3 stars at the chosen game speed (slower speeds get more time).</summary>
    public static float ThreeStarTime(Level level) => RoundTo5(level.threeStarTime * SnakeSpeed.Current.TimeScale);

    /// <summary>Clear time for 2 stars at the chosen game speed.</summary>
    public static float TwoStarTime(Level level) => RoundTo5(level.twoStarTime * SnakeSpeed.Current.TimeScale);

    public static int StarsFor(Level level, float seconds) =>
        seconds <= ThreeStarTime(level) ? 3 : seconds <= TwoStarTime(level) ? 2 : 1;

    /// <summary>Saves a clear. Returns true if it was the first clear of this level.</summary>
    public static bool RecordClear(int index, int stars)
    {
        int old = Stars(index);
        if (stars > old) SaveData.SetSyncedInt(StarsPrefix + index, stars);
        return old == 0;
    }

    // ---------------- WALLS ----------------

    /// <summary>
    /// Wall cells for a level on a board of the given size, around a snake
    /// starting at <paramref name="start"/> heading right with the given length.
    /// Pockets the snake could never reach are filled in, so food never
    /// appears where it cannot be eaten.
    /// </summary>
    public static HashSet<Vector2Int> BuildWalls(Level level, int width, int height, Vector2Int start, int length)
    {
        var maze = new Maze(width, height) { StartY = start.y };
        level.build?.Invoke(maze);

        // Keep the starting row clear: the body, and room to react ahead.
        for (int x = start.x - length - 1; x <= start.x + 4; x++)
            maze.Clear(x, start.y);

        maze.FillUnreachable(start);
        return maze.Cells;
    }

    /// <summary>Helpers for drawing walls on a board of any size.</summary>
    public class Maze
    {
        public readonly int W, H;
        /// <summary>The snake's starting row (kept clear).</summary>
        public int StartY;
        public readonly HashSet<Vector2Int> Cells = new HashSet<Vector2Int>();

        public Maze(int w, int h) { W = w; H = h; }

        /// <summary>Row at a share of the height (0 = bottom, 1 = top).</summary>
        public int Y(float f) => Mathf.Clamp(Mathf.RoundToInt(f * (H - 1)), 0, H - 1);

        /// <summary>Column at a share of the width (0 = left, 1 = right).</summary>
        public int X(float f) => Mathf.Clamp(Mathf.RoundToInt(f * (W - 1)), 0, W - 1);

        public int MidX => W / 2;

        public void Add(int x, int y)
        {
            if (x >= 0 && x < W && y >= 0 && y < H) Cells.Add(new Vector2Int(x, y));
        }

        public void Clear(int x, int y) => Cells.Remove(new Vector2Int(x, y));

        public void Block(int x0, int y0, int x1, int y1)
        {
            for (int x = Mathf.Min(x0, x1); x <= Mathf.Max(x0, x1); x++)
                for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++)
                    Add(x, y);
        }

        public void ClearBlock(int x0, int y0, int x1, int y1)
        {
            for (int x = Mathf.Min(x0, x1); x <= Mathf.Max(x0, x1); x++)
                for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++)
                    Clear(x, y);
        }

        public void HLine(int y, int x0, int x1) => Block(x0, y, x1, y);
        public void VLine(int x, int y0, int y1) => Block(x, y0, x, y1);

        /// <summary>A hollow rectangle.</summary>
        public void Ring(int x0, int y0, int x1, int y1)
        {
            HLine(y0, x0, x1);
            HLine(y1, x0, x1);
            VLine(x0, y0, y1);
            VLine(x1, y0, y1);
        }

        public void FillUnreachable(Vector2Int from)
        {
            var seen = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            Cells.Remove(from);
            seen.Add(from);
            queue.Enqueue(from);

            var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (queue.Count > 0)
            {
                Vector2Int c = queue.Dequeue();
                foreach (Vector2Int d in dirs)
                {
                    Vector2Int n = c + d;
                    if (n.x < 0 || n.y < 0 || n.x >= W || n.y >= H) continue;
                    if (Cells.Contains(n) || !seen.Add(n)) continue;
                    queue.Enqueue(n);
                }
            }

            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (!seen.Contains(c)) Cells.Add(c);
                }
        }
    }

    // ---------------- THE LEVELS ----------------

    private static Level[] Create()
    {
        var list = new List<Level>
        {
            L("Warm Up", 8, m => { }),

            L("Four Posts", 10, m =>
            {
                foreach (float fx in new[] { 0.2f, 0.8f })
                    foreach (float fy in new[] { 0.22f, 0.78f })
                        m.Block(m.X(fx), m.Y(fy), m.X(fx) + 1, m.Y(fy) + 1);
            }),

            L("Shelves", 12, m =>
            {
                m.HLine(m.Y(0.22f), 3, m.W - 4);
                m.HLine(m.Y(0.78f), 3, m.W - 4);
            }),

            L("Corners", 12, m =>
            {
                int a = 2, len = 3;
                int r = m.W - 1 - a, t = m.H - 1 - a;
                m.HLine(a, a, a + len); m.VLine(a, a, a + len);
                m.HLine(a, r - len, r); m.VLine(r, a, a + len);
                m.HLine(t, a, a + len); m.VLine(a, t - len, t);
                m.HLine(t, r - len, r); m.VLine(r, t - len, t);
            }),

            L("Pillars", 14, m =>
            {
                for (int x = 2; x < m.W - 1; x += 3)
                    for (int y = 2; y < m.H - 1; y += 3)
                        m.Add(x, y);
            }),

            L("The Split", 14, m =>
            {
                m.VLine(m.MidX, 1, m.H - 2);
                m.ClearBlock(m.MidX, m.Y(0.25f), m.MidX, m.Y(0.25f) + 1);
                m.ClearBlock(m.MidX, m.Y(0.75f), m.MidX, m.Y(0.75f) + 1);
            }),

            L("The Box", 15, m =>
            {
                int x0 = 3, x1 = m.W - 4, y0 = m.Y(0.25f), y1 = m.Y(0.75f);
                m.Ring(x0, y0, x1, y1);
                m.ClearBlock(m.MidX - 1, y0, m.MidX + 1, y0); // doors top and bottom
                m.ClearBlock(m.MidX - 1, y1, m.MidX + 1, y1);
            }),

            L("Zigzag", 16, m =>
            {
                bool left = true;
                for (int y = 3; y < m.H - 2; y += 4)
                {
                    if (Mathf.Abs(y - m.StartY) <= 1) { left = !left; continue; }
                    if (left) m.HLine(y, 0, m.W - 5);
                    else m.HLine(y, 4, m.W - 1);
                    left = !left;
                }
            }),

            L("Twin Crosses", 16, m =>
            {
                foreach (float fy in new[] { 0.25f, 0.75f })
                {
                    int cx = m.MidX, cy = m.Y(fy);
                    m.HLine(cy, cx - 3, cx + 3);
                    m.VLine(cx, cy - 3, cy + 3);
                }
            }),

            L("The Comb", 18, m =>
            {
                for (int x = 2; x < m.W - 1; x += 3) m.VLine(x, 0, m.Y(0.33f));
                for (int x = 3; x < m.W - 1; x += 3) m.VLine(x, m.Y(0.67f), m.H - 1);
            }),

            L("Four Rooms", 18, m =>
            {
                int low = m.Y(0.3f), high = m.Y(0.7f);
                m.HLine(low, 0, m.W - 1);
                m.HLine(high, 0, m.W - 1);
                m.VLine(m.MidX, 0, low);
                m.VLine(m.MidX, high, m.H - 1);
                m.ClearBlock(2, low, 3, low);                 // doors
                m.ClearBlock(m.W - 4, low, m.W - 3, low);
                m.ClearBlock(2, high, 3, high);
                m.ClearBlock(m.W - 4, high, m.W - 3, high);
            }),

            L("Labyrinth", 20, m =>
            {
                m.Ring(1, 1, m.W - 2, m.H - 2);
                m.ClearBlock(m.MidX - 1, 1, m.MidX + 1, 1);
                m.ClearBlock(m.MidX - 1, m.H - 2, m.MidX + 1, m.H - 2);
                m.ClearBlock(1, m.Y(0.5f) - 1, 1, m.Y(0.5f) + 1);
                m.ClearBlock(m.W - 2, m.Y(0.5f) - 1, m.W - 2, m.Y(0.5f) + 1);
                m.HLine(m.Y(0.25f), 4, m.W - 5);
                m.HLine(m.Y(0.75f), 4, m.W - 5);
                m.VLine(4, m.Y(0.25f), m.Y(0.4f));
                m.VLine(m.W - 5, m.Y(0.6f), m.Y(0.75f));
            }),
        };

        // Difficulty climbs with the level number.
        for (int i = 0; i < list.Count; i++)
        {
            Level l = list[i];
            l.startDelay = 0.2f - 0.0025f * i;
            l.threeStarTime = RoundTo5(l.goal * (3.4f + 0.12f * i));
            l.twoStarTime = RoundTo5(l.goal * (5.5f + 0.18f * i));
            l.reward = 25 + 10 * i;
        }

        return list.ToArray();
    }

    private static Level L(string name, int goal, Action<Maze> build) =>
        new Level { name = name, goal = goal, build = build };

    private static int RoundTo5(float seconds) => Mathf.Max(5, Mathf.RoundToInt(seconds / 5f) * 5);

    /// <summary>"0:42" style time.</summary>
    public static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return (s / 60) + ":" + (s % 60).ToString("00");
    }
}
