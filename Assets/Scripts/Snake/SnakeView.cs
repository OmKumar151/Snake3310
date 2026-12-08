using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws a snake as a smooth, tapered tube (LineRenderer) with a head sprite.
///
/// When attached next to a <see cref="SnakeController"/> it renders the grid
/// snake *between* steps: the head glides from the previous cell to the
/// current one and the tail glides out of the cell it is leaving, using
/// <see cref="SnakeController.Progress"/>. The body in between stays on the
/// cell centres, so corners stay crisp and nothing ever teleports.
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
    private float alpha = 1f;

    public Transform Head => head;

    // ---------------- SETUP ----------------

    private void Awake()
    {
        controller = GetComponent<SnakeController>();
        head = headRenderer.transform;

        foreach (LineRenderer lr in bodyLines)
            if (lr != null) lines.Add(lr);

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

    public void SetDead(bool isDead)
    {
        dead = isDead;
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

        Color c = Tint(Skin.headColor);
        headRenderer.color = c;
        eyesRenderer.color = new Color(1f, 1f, 1f, c.a);
    }

    private Color Tint(Color c)
    {
        if (dead) c = Color.Lerp(c, new Color(0.45f, 0.45f, 0.5f), 0.6f);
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
            var colors = new GradientColorKey[4];
            var alphas = new GradientAlphaKey[2];

            for (int k = 0; k < 4; k++)
            {
                float t = k / 3f;
                float u = Mathf.Lerp(range.x, range.y, t);
                curve.AddKey(t, WidthAt(u));
                colors[k] = new GradientColorKey(Tint(Skin.Sample(u)), t);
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
        head.localScale = Vector3.one * headSize * (1f + 0.22f * pulse);
    }

    /// <summary>Snaps the head rotation (after a reset).</summary>
    public void ResetVisuals()
    {
        angleInitialised = false;
        pulse = flash = 0f;
        alpha = 1f;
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
        float sStart = 1f - t;
        float sEnd = n - t;
        float span = Mathf.Max(0.0001f, sEnd - sStart);

        BeginPath();
        AddPoint(board.GridToWorld(PointAt(sStart)), 0f);

        for (int k = 0; k < n; k++)
        {
            // Wrapped edge: the body leaves through one wall and enters through the other.
            if (IsWrapped(k))
            {
                float half = k + 0.5f;
                if (half > sStart && half < sEnd)
                {
                    Vector2 d = EdgeDir(k);
                    float u = (half - sStart) / span;
                    AddPoint(board.GridToWorld((Vector2)nodes[k] + d * 0.5f), u);
                    BreakPiece();
                    AddPoint(board.GridToWorld((Vector2)nodes[k + 1] - d * 0.5f), u);
                }
            }

            float s = k + 1;
            if (s > sStart && s < sEnd)
                AddPoint(board.GridToWorld((Vector2)nodes[k + 1]), (s - sStart) / span);
        }

        AddPoint(board.GridToWorld(PointAt(sEnd)), 1f);

        Vector2 headDir = -EdgeDir(0);
        Vector3 headPos = board.GridToWorld(PointAt(sStart));

        EndPath(headPos, headDir);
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

    /// <summary>Grid-space point at path parameter s.</summary>
    private Vector2 PointAt(float s)
    {
        int last = nodes.Count - 2;
        int k = Mathf.Clamp(Mathf.FloorToInt(s), 0, last);
        float f = Mathf.Clamp01(s - k);
        Vector2 d = EdgeDir(k);

        return f <= 0.5f
            ? (Vector2)nodes[k] + d * f
            : (Vector2)nodes[k + 1] - d * (1f - f);
    }
}
