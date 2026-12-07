using UnityEngine;

/// <summary>
/// Owns the play grid and draws it. On mobile it sizes itself to the device
/// screen: a fixed number of columns spans the safe-area width, and as many
/// rows as fit between the HUD at the top and the controls at the bottom.
/// </summary>
[DefaultExecutionOrder(-100)]
public class Board : MonoBehaviour
{
    public static Board Instance { get; private set; }

    public float cellSize = 1f;

    [Header("Mobile Layout")]
    [Tooltip("Number of columns across the screen (portrait).")]
    public int columns = 15;
    public int minRows = 12;
    public int maxRows = 28;

    [Tooltip("Gap between the board edge and the screen edge, in cells.")]
    public float sidePadding = 0.7f;

    [Tooltip("Fraction of the safe area kept free at the top for the HUD.")]
    [Range(0f, 0.4f)] public float topReserved = 0.12f;

    [Tooltip("Fraction of the safe area kept free at the bottom (swipe controls).")]
    [Range(0f, 0.4f)] public float bottomReserved = 0.04f;

    [Tooltip("Bottom space used instead when the on-screen D-pad is enabled.")]
    [Range(0f, 0.5f)] public float bottomReservedDPad = 0.27f;

    [Header("Parts (children in the Hierarchy)")]
    [Tooltip("Checkerboard. Its texture is generated at runtime to match the grid size.")]
    public SpriteRenderer tiles;
    public SpriteRenderer frame;
    public SpriteRenderer glow;

    [Header("Look")]
    public Color tileA = Theme.BoardA;
    public Color tileB = Theme.BoardB;
    public float frameThickness = 0.22f;
    public Color classicFrame = Theme.Hex(0xFF6B9A);
    public Color wrapFrame = Theme.Hex(0x4CC9F0);

    public int width { get; private set; }
    public int height { get; private set; }
    public int CellCount => width * height;
    public Vector2 Center { get; private set; }
    public Vector2 WorldSize => new Vector2(width, height) * cellSize;

    private Vector2 origin; // bottom-left corner of cell (0,0)

    private void Awake()
    {
        Instance = this;

        if (SaveData.Controls == ControlScheme.DPad)
            bottomReserved = bottomReservedDPad;

        Camera cam = Camera.main;
        Center = cam != null ? FitToScreen(cam) : FixedSize();
        origin = Center - WorldSize * 0.5f;

        BuildVisuals();
    }

    private Vector2 FixedSize()
    {
        width = Mathf.Max(5, columns);
        height = Mathf.Max(5, minRows);
        return transform.position;
    }

    private Vector2 FitToScreen(Camera cam)
    {
        DisablePixelPerfect(cam);

        float screenW = Mathf.Max(1, Screen.width);
        float screenH = Mathf.Max(1, Screen.height);
        float aspect = screenW / screenH;

        Rect safe = Screen.safeArea;
        float safeX0 = safe.xMin / screenW, safeX1 = safe.xMax / screenW;
        float safeY0 = safe.yMin / screenH, safeY1 = safe.yMax / screenH;

        float padding = sidePadding * cellSize;
        float usableFraction = 1f - topReserved - bottomReserved;

        // 1) Fit the columns to the safe-area width.
        width = Mathf.Max(5, columns);
        float viewW = (width * cellSize + 2f * padding) / (safeX1 - safeX0);
        float viewH = viewW / aspect;

        float usableH = viewH * (safeY1 - safeY0) * usableFraction;
        height = Mathf.FloorToInt((usableH - 2f * padding) / cellSize);

        // 2) Wide screens (tablets / landscape): fit by height instead.
        if (height < minRows)
        {
            height = minRows;
            usableH = height * cellSize + 2f * padding;
            viewH = usableH / usableFraction / (safeY1 - safeY0);
            viewW = viewH * aspect;

            int fitCols = Mathf.FloorToInt((viewW * (safeX1 - safeX0) - 2f * padding) / cellSize);
            width = Mathf.Max(width, fitCols);
        }

        height = Mathf.Min(height, maxRows);

        cam.orthographic = true;
        cam.orthographicSize = viewH * 0.5f;

        // Centre the board inside the usable part of the safe area.
        Vector2 camPos = cam.transform.position;
        Vector2 bottomLeft = camPos - new Vector2(viewW, viewH) * 0.5f;

        float safeBottom = bottomLeft.y + safeY0 * viewH;
        float safeTop = bottomLeft.y + safeY1 * viewH;
        float safeHeight = safeTop - safeBottom;

        float areaBottom = safeBottom + safeHeight * bottomReserved;
        float areaTop = safeTop - safeHeight * topReserved;

        return new Vector2(
            bottomLeft.x + (safeX0 + safeX1) * 0.5f * viewW,
            (areaBottom + areaTop) * 0.5f);
    }

    /// <summary>
    /// A Pixel Perfect Camera forces its own orthographic size, which would
    /// undo the screen fit, so turn it off.
    /// </summary>
    public static bool DisablePixelPerfect(Camera cam)
    {
        bool changed = false;

        foreach (Behaviour b in cam.GetComponents<Behaviour>())
        {
            if (b != null && b.enabled && b.GetType().Name == "PixelPerfectCamera")
            {
                b.enabled = false;
                changed = true;
            }
        }

        return changed;
    }

    // ---------------- VISUALS ----------------

    private void BuildVisuals()
    {
        // Checkerboard: one texel per cell, point filtered, so it stays crisp at any size.
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "BoardTiles"
        };

        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = ((x + y) & 1) == 0 ? (Color32)tileA : (Color32)tileB;
        tex.SetPixels32(pixels);
        tex.Apply();

        Vector3 center = new Vector3(Center.x, Center.y, 0f);

        if (tiles != null)
        {
            tiles.sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 1f / cellSize);
            tiles.drawMode = SpriteDrawMode.Simple;
            tiles.color = Color.white;
            tiles.transform.position = center;
            tiles.transform.localScale = Vector3.one;
        }

        if (frame != null)
        {
            frame.transform.position = center;
            frame.drawMode = SpriteDrawMode.Sliced;
            frame.size = WorldSize + Vector2.one * frameThickness * 2f;
        }

        if (glow != null && glow.sprite != null)
        {
            glow.transform.position = center;
            glow.transform.localScale = new Vector3(WorldSize.x * 1.6f, WorldSize.y * 1.25f, 1f)
                                        / glow.sprite.bounds.size.x;
        }

        SetWrapLook(false);
    }

    /// <summary>Colours the frame to show whether the walls are deadly.</summary>
    public void SetWrapLook(bool wrap)
    {
        Color c = wrap ? wrapFrame : classicFrame;

        if (frame != null) frame.color = c;
        if (glow != null) glow.color = c.WithAlpha(0.16f);
    }

    public void FlashFrame(Color color, float amount = 0.6f)
    {
        if (frame != null)
            frame.color = Color.Lerp(frame.color, color, amount);
    }

    // ---------------- GRID ----------------

    /// <summary>World position of the centre of a grid cell.</summary>
    public Vector3 GridToWorld(Vector2Int cell) => GridToWorld((Vector2)cell);

    /// <summary>World position of a (possibly fractional) cell coordinate.</summary>
    public Vector3 GridToWorld(Vector2 cell)
    {
        return origin + (cell + new Vector2(0.5f, 0.5f)) * cellSize;
    }

    public bool IsInside(Vector2Int position)
    {
        return position.x >= 0 && position.x < width &&
               position.y >= 0 && position.y < height;
    }

    /// <summary>Wraps a cell that left the board back to the opposite edge.</summary>
    public Vector2Int Wrap(Vector2Int position)
    {
        return new Vector2Int(
            (position.x % width + width) % width,
            (position.y % height + height) % height);
    }
}
