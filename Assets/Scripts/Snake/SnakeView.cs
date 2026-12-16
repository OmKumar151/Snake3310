using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws a snake as a smooth, tapered tube (LineRenderer) with a head sprite.
///
/// When attached next to a <see cref="SnakeController"/> it renders the grid
/// snake *between* steps: the head glides from the previous cell to the
/// current one and the tail glides out of the cell it is leaving, using
/// <see cref="SnakeController.Progress"/>. Corners are drawn as smooth
/// curves and the body slithers gently, so the grid game never looks stiff,
/// while the snake still sits exactly on its cells.
///
/// Other scripts (the menu decoration) can also feed it any path through
/// BeginPath / AddPoint / EndPath.
/// </summary>
public class SnakeView : MonoBehaviour
{
    [Header("Parts (children in the Hierarchy)")]
    public SpriteRenderer headRenderer;
    public SpriteRenderer eyesRenderer;
    [Tooltip("Body tubes. Usually only the first is used; extra ones draw the body when it wraps through a wall.")]
    public LineRenderer[] bodyLines = new LineRenderer[0];

    [Header("Eyes")]
    public Sprite eyesAlive;
    public Sprite eyesDead;

    [Header("Shape (world units)")]
    public float bodyWidth = 0.72f;
    [Range(0.1f, 1f)] public float tailWidthRatio = 0.7f;
    public float headSize = 1.15f;

    [Header("Motion")]
    [Tooltip("How quickly the head turns to face a new direction.")]
    public float turnSharpness = 28f;

    [Tooltip("How round the corners are, in cells: 0 = sharp right angles, 0.5 = a full curve.")]
    [Range(0f, 0.5f)] public float cornerRadius = 0.5f;

    [Tooltip("Side-to-side slither of the body, in cells (0 = none). The head stays on the grid line.")]
    [Range(0f, 0.3f)] public float wiggle = 0.14f;
    [Tooltip("Length of one slither wave, in cells.")]
    public float wiggleWavelength = 5f;

    public SkinData Skin { get; private set; }

    private SnakeController controller;
    private Transform head;

    private readonly List<LineRenderer> lines = new List<LineRenderer>();
    private readonly List<List<Vector3>> pieces = new List<List<Vector3>>();
    private readonly List<Vector2> pieceRange = new List<Vector2>();
    private int pieceCount;
    private Vector3[] buffer = new Vector3[64];

    private float headAngle;
    private bool angleInitialised;
    private float pulse;
    private float flash;
    private Color flashColor = Color.white;
    private float blinkTimer = 3f;
    private float blinkLeft;
    private bool dead;
    // Death animation: the hit (head bumps forward and squashes), then grey
    // runs from head (0) to tail (1).
    private float crashClock = -1f;
    private float deadWave = 1f;
    private float deadWaveSpeed;
    private const float CrashBumpTime = 0.32f;
    private float alpha = 1f;
    private float wiggleAmount;
    // Cells moved this round: the slither wave is fixed to the board, so the
    // body slides through it smoothly and it only moves when the snake does.
    private float travelled;
    private float lastProgress;
    private const int SamplesPerCell = 4;

    public Transform Head => head;

    // ---------------- SETUP ----------------

    private void Awake()
    {
        controller = GetComponent<SnakeController>();
        head = headRenderer.transform;

        foreach (LineRenderer lr in bodyLines)
        {
            if (lr == null) continue;
            // Round joins and ends, so the curved body stays smooth.
            lr.numCornerVertices = Mathf.Max(lr.numCornerVertices, 4);
            lr.numCapVertices = Mathf.Max(lr.numCapVertices, 6);
            lines.Add(lr);
        }

        if (Skin == null)
        {
            GameConfig config = GameConfig.Instance;
            ApplySkin(config != null ? config.SelectedSkin : new SkinData());
        }
    }

    public void ApplySkin(SkinData skin)
    {
        Skin = skin ?? new SkinData();

        GameConfig config = GameConfig.Instance;
        Material mat = config != null ? config.BodyMaterial(Skin.pattern) : null;

        if (mat != null)
            foreach (LineRenderer lr in lines) lr.sharedMaterial = mat;

        RefreshHeadColor();
    }

    private LineRenderer GetLine(int index)
    {
        // Rare: the body wraps through walls more often than there are lines.
        while (lines.Count <= index)
        {
            LineRenderer copy = Instantiate(lines[0], lines[0].transform.parent);
            copy.name = "Body " + lines.Count;
            lines.Add(copy);
        }

        return lines[index];
    }

    // ---------------- EFFECTS ----------------

    /// <summary>A quick "gulp" when eating.</summary>
    public void Pulse(float amount = 1f) => pulse = Mathf.Max(pulse, amount);

    /// <summary>Briefly tints the whole snake (power-up pickup, etc.).</summary>
    public void Flash(Color color, float amount = 1f)
    {
        flashColor = color;
        flash = amount;
    }

    /// <summary>The hit: the head bumps into what it crashed into.</summary>
    public void Crash() => crashClock = 0f;

    /// <summary>
    /// Dead eyes and grey colours. With <paramref name="waveTime"/> the grey
    /// runs from the head to the tail over that many seconds, starting
    /// <paramref name="waveDelay"/> seconds from now.
    /// </summary>
    public void SetDead(bool isDead, float waveTime = 0f, float waveDelay = 0f)
    {
        dead = isDead;
        deadWaveSpeed = waveTime > 0f ? 1.25f / waveTime : 0f;
        deadWave = isDead && waveTime > 0f ? -waveDelay * deadWaveSpeed : 1f;
        if (isDead) Flash(Theme.Coral, 1f);

        Sprite eyes = isDead ? eyesDead : eyesAlive;
        if (eyes != null) eyesRenderer.sprite = eyes;

        RefreshHeadColor();
    }

    // ---------------- RENDER ----------------

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        pulse = Mathf.MoveTowards(pulse, 0f, dt * 6f);
        flash = Mathf.MoveTowards(flash, 0f, dt * 3f);

        bool ghost = controller != null && controller.Ghost;
        float targetAlpha = ghost ? 0.45f + 0.12f * Mathf.Sin(Time.time * 10f) : 1f;
        alpha = Mathf.MoveTowards(alpha, targetAlpha, dt * 4f);

        UpdateBlink(dt);

        if (crashClock >= 0f) crashClock += dt;
        if (dead) deadWave = Mathf.MoveTowards(deadWave, 1.25f, dt * deadWaveSpeed);

        // The slither settles when the snake dies.
        wiggleAmount = Mathf.MoveTowards(wiggleAmount, dead ? 0f : 1f, dt * 3f);

        if (controller != null && Board.Instance != null && controller.Length >= 2)
            BuildPathFromController();

        RefreshHeadColor();
    }

    private void UpdateBlink(float dt)
    {
        if (dead)
        {
            eyesRenderer.transform.localScale = Vector3.one;
            return;
        }

        if (blinkLeft > 0f)
        {
            blinkLeft -= dt;
        }
        else
        {
            blinkTimer -= dt;
            if (blinkTimer <= 0f)
            {
                blinkLeft = 0.12f;
                blinkTimer = Random.Range(2f, 5f);
            }
        }

        eyesRenderer.transform.localScale = new Vector3(1f, blinkLeft > 0f ? 0.15f : 1f, 1f);
    }

    private void RefreshHeadColor()
    {
        if (headRenderer == null || Skin == null) return;

        Color c = Tint(Skin.headColor, 0f);
        headRenderer.color = c;
        eyesRenderer.color = new Color(1f, 1f, 1f, c.a);
    }

    /// <param name="u">Place along the body: 0 at the head, 1 at the tail tip.</param>
    private Color Tint(Color c, float u)
    {
        if (dead)
        {
            // A soft edge 0.25 long sweeps from head to tail.
            float grey = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((deadWave - u) / 0.25f));
            c = Color.Lerp(c, new Color(0.45f, 0.45f, 0.5f), 0.6f * grey);
        }
        if (flash > 0f) c = Color.Lerp(c, flashColor, flash * 0.7f);
        c.a *= alpha;
        return c;
    }

    private float WidthAt(float u)
    {
        // Full, round body for most of its length; only the tip of the tail
        // narrows a little, so the snake reads plump rather than pointy.
        float taper = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, u));
        return bodyWidth * Mathf.Lerp(1f, tailWidthRatio, taper);
    }

    /// <summary>0..1: how far into the hit's bump the head is (0 when not crashing).</summary>
    private float CrashBump()
    {
        if (crashClock < 0f || crashClock >= CrashBumpTime) return 0f;

        // Fast in (0.06 s), slower ease back out.
        const float In = 0.06f;
        if (crashClock < In) return Mathf.SmoothStep(0f, 1f, crashClock / In);
        return 1f - Mathf.SmoothStep(0f, 1f, (crashClock - In) / (CrashBumpTime - In));
    }

    // ---------------- PATH API ----------------

    public void BeginPath()
    {
        pieceCount = 0;
        NewPiece();
    }

    /// <summary>Adds a point. <paramref name="u"/> is 0 at the head and 1 at the tail tip.</summary>
    public void AddPoint(Vector3 point, float u)
    {
        List<Vector3> piece = pieces[pieceCount - 1];

        if (piece.Count > 0 && (piece[piece.Count - 1] - point).sqrMagnitude < 1e-6f)
            return;

        if (piece.Count == 0)
            pieceRange[pieceCount - 1] = new Vector2(u, u);

        piece.Add(point);
        pieceRange[pieceCount - 1] = new Vector2(pieceRange[pieceCount - 1].x, u);
    }

    /// <summary>Starts a new, disconnected stretch of body (wrapping through a wall).</summary>
    public void BreakPiece() => NewPiece();

    private void NewPiece()
    {
        if (pieces.Count <= pieceCount)
        {
            pieces.Add(new List<Vector3>());
            pieceRange.Add(Vector2.zero);
        }

        pieces[pieceCount].Clear();
        pieceRange[pieceCount] = Vector2.zero;
        pieceCount++;
    }

    public void EndPath(Vector3 headPosition, Vector2 headDirection)
    {
        int used = 0;

        for (int i = 0; i < pieceCount; i++)
        {
            List<Vector3> pts = pieces[i];
            if (pts.Count < 2) continue;

            LineRenderer lr = GetLine(used++);
            lr.enabled = true;

            if (buffer.Length < pts.Count) buffer = new Vector3[pts.Count * 2];
            pts.CopyTo(buffer);
            lr.positionCount = pts.Count;
            lr.SetPositions(buffer);

            Vector2 range = pieceRange[i];
            var curve = new AnimationCurve();
            // Eight keys (the most a Gradient takes) keep the dying grey wave smooth.
            const int Keys = 8;
            var colors = new GradientColorKey[Keys];
            var alphas = new GradientAlphaKey[2];

            for (int k = 0; k < Keys; k++)
            {
                float t = k / (Keys - 1f);
                float u = Mathf.Lerp(range.x, range.y, t);
                curve.AddKey(t, WidthAt(u));
                colors[k] = new GradientColorKey(Tint(Skin.Sample(u), u), t);
            }

            alphas[0] = new GradientAlphaKey(alpha, 0f);
            alphas[1] = new GradientAlphaKey(alpha, 1f);

            var gradient = new Gradient();
            gradient.SetKeys(colors, alphas);

            lr.widthMultiplier = 1f;
            lr.widthCurve = curve;
            lr.colorGradient = gradient;
        }

        for (int i = used; i < lines.Count; i++)
            lines[i].enabled = false;

        // Head
        head.position = headPosition;

        if (headDirection.sqrMagnitude > 0.0001f)
        {
            float target = Mathf.Atan2(headDirection.y, headDirection.x) * Mathf.Rad2Deg;
            if (!angleInitialised)
            {
                headAngle = target;
                angleInitialised = true;
            }
            else
            {
                headAngle = Mathf.LerpAngle(headAngle, target, 1f - Mathf.Exp(-turnSharpness * Time.deltaTime));
            }
        }

        head.rotation = Quaternion.Euler(0f, 0f, headAngle);

        // On the hit the head squashes against what it hit, then springs back.
        float bump = CrashBump();
        float size = headSize * (1f + 0.22f * pulse);
        head.localScale = new Vector3(size * (1f - 0.22f * bump), size * (1f + 0.16f * bump), 1f);
    }

    /// <summary>Snaps the head rotation (after a reset).</summary>
    public void ResetVisuals()
    {
        angleInitialised = false;
        travelled = 0f;
        lastProgress = controller != null ? controller.Progress : 0f;
        pulse = flash = 0f;
        alpha = 1f;
        crashClock = -1f;
        SetDead(false);
    }

    // ---------------- GRID SNAKE ----------------

    private readonly List<Vector2Int> nodes = new List<Vector2Int>();

    private void BuildPathFromController()
    {
        Board board = Board.Instance;
        IReadOnlyList<Vector2Int> cells = controller.Cells;
        int n = cells.Count;

        // Nodes: head ... tail, then the cell the tail is leaving.
        nodes.Clear();
        for (int i = 0; i < n; i++) nodes.Add(cells[i]);
        nodes.Add(controller.TailFrom);

        // Path parameter s: 0 = head cell, k = node k. The visible snake spans
        // [1 - t, n - t]: the head is t of the way from cell 1 to cell 0.
        float t = controller.Progress;
        float dp = t - lastProgress;
        if (dp < -0.5f) dp += 1f; // stepped into the next cell
        if (dp > 0f) travelled += dp;
        lastProgress = t;

        float sStart = 1f - t;
        float sEnd = n - t;
        float span = Mathf.Max(0.0001f, sEnd - sStart);

        BeginPath();
        AddSample(board, sStart, sStart, span);

        // Even samples along the body (several per cell, so curves are smooth).
        float s = sStart;
        float next = Mathf.Floor(sStart * SamplesPerCell + 1f) / SamplesPerCell;
        for (int guard = 0; guard < n * SamplesPerCell + 8; guard++)
        {
            float s2 = Mathf.Min(next, sEnd);

            // Wrapped edge: the body leaves through one wall and enters through the other.
            float half = Mathf.Floor(s - 0.5f) + 1.5f;
            int k = Mathf.FloorToInt(half);
            if (half > s && half <= s2 && k >= 0 && k < n && IsWrapped(k))
            {
                Vector2 d = EdgeDir(k);
                float u = (half - sStart) / span;
                Vector2 slither = SlitherAt(half, sStart, d);
                AddPoint(board.GridToWorld((Vector2)nodes[k] + d * 0.5f + slither), u);
                BreakPiece();
                AddPoint(board.GridToWorld((Vector2)nodes[k + 1] - d * 0.5f + slither), u);
            }

            if (s2 > s) AddSample(board, s2, sStart, span);
            if (s2 >= sEnd) break;
            s = s2;
            next += 1f / SamplesPerCell;
        }

        Vector2 headPos = PointAt(sStart, out Vector2 tangent);

        // On the hit the head lunges a little way into what it hit, then recoils.
        headPos += (Vector2)controller.Direction * (0.3f * CrashBump());

        EndPath(board.GridToWorld(headPos), -tangent);
    }

    private void AddSample(Board board, float s, float sStart, float span)
    {
        float u = (s - sStart) / span;
        Vector2 p = PointAt(s, out Vector2 tangent);

        AddPoint(board.GridToWorld(p + SlitherAt(s, sStart, tangent)), u);
    }

    /// <summary>
    /// Slither: a small sideways wave that runs down the body. None at the
    /// head, so the head stays exactly on its path.
    /// </summary>
    private Vector2 SlitherAt(float s, float sStart, Vector2 tangent)
    {
        if (wiggle <= 0f || wiggleAmount <= 0f) return Vector2.zero;

        float envelope = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1.6f, s - sStart));
        // Phase by place on the board (distance travelled minus distance
        // from the head), not by time or cell index: no jumps on each step.
        float place = travelled - (s - sStart);
        float wave = Mathf.Sin(place / Mathf.Max(0.5f, wiggleWavelength) * Mathf.PI * 2f);
        Vector2 side = new Vector2(-tangent.y, tangent.x);
        return side * (wave * wiggle * envelope * wiggleAmount);
    }

    /// <summary>Unit step from node k toward node k+1 (handles wrapping).</summary>
    private Vector2 EdgeDir(int k)
    {
        Vector2Int delta = nodes[k + 1] - nodes[k];
        int manhattan = Mathf.Abs(delta.x) + Mathf.Abs(delta.y);

        if (manhattan == 0) return Vector2.zero;
        if (manhattan == 1) return delta;

        // Wrapped across the board: the real step is the opposite way.
        return new Vector2(-Mathf.Sign(delta.x) * (delta.x != 0 ? 1 : 0),
                           -Mathf.Sign(delta.y) * (delta.y != 0 ? 1 : 0));
    }

    private bool IsWrapped(int k)
    {
        Vector2Int delta = nodes[k + 1] - nodes[k];
        return Mathf.Abs(delta.x) + Mathf.Abs(delta.y) > 1;
    }

    /// <summary>
    /// A node where the body turns. The curve stays inside the node's own cell,
    /// so it also works right next to a wrapped edge.
    /// </summary>
    private bool IsCorner(int m)
    {
        if (m < 1 || m > nodes.Count - 2) return false;

        Vector2 a = EdgeDir(m - 1), b = EdgeDir(m);
        return a != Vector2.zero && b != Vector2.zero && a != b;
    }

    /// <summary>
    /// Grid-space point at path parameter s, and the direction of the path
    /// there (toward the tail). Within <see cref="cornerRadius"/> of a corner
    /// the path follows a curve instead of the right angle.
    /// </summary>
    private Vector2 PointAt(float s, out Vector2 tangent)
    {
        int last = nodes.Count - 2;

        int m = Mathf.RoundToInt(s);
        float r = cornerRadius;
        if (r > 0.001f && Mathf.Abs(s - m) < r && IsCorner(m))
        {
            Vector2 node = nodes[m];
            Vector2 a = node - EdgeDir(m - 1) * r;
            Vector2 c = node + EdgeDir(m) * r;
            float q = (s - (m - r)) / (2f * r);

            tangent = (2f * (1f - q) * (node - a) + 2f * q * (c - node)).normalized;
            return (1f - q) * (1f - q) * a + 2f * (1f - q) * q * node + q * q * c;
        }

        int k = Mathf.Clamp(Mathf.FloorToInt(s), 0, last);
        float f = Mathf.Clamp01(s - k);
        Vector2 d = EdgeDir(k);
        tangent = d;

        // Exactly halfway (f = 0.5) must count as the far cell: on a wrapped edge
        // the near cell is on the other side of the board, and using it there
        // would draw a streak right across the screen.
        return f < 0.5f
            ? (Vector2)nodes[k] + d * f
            : (Vector2)nodes[k + 1] - d * (1f - f);
    }
}
