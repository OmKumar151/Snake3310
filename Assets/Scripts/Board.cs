using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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

    [Header("Exact HUD Space (preferred)")]
    [Tooltip("Scaler of the game canvas. When set, the space kept free for the HUD and " +
             "controls is measured in its canvas units, so the board never runs under " +
             "them on any screen shape. Empty = use the fractions above.")]
    public CanvasScaler hudScaler;
    [Tooltip("Canvas units kept free below the top of the safe area (score, power-ups, pause).")]
    public float hudUnits = 225f;
    [Tooltip("Canvas units kept free above the bottom of the safe area in swipe mode.")]
    public float controlsUnits = 70f;
    [Tooltip("Canvas units kept free above the bottom of the safe area for the D-pad.")]
    public float dpadUnits = 560f;
    [Tooltip("Swipe mode with a banner ad loaded: canvas units of empty space between " +
             "the top of the banner and the board, so swipes don't tap the ad.")]
    public float bannerGapUnits = 50f;
    [Tooltip("D-pad mode: canvas units under the D-pad kept free for the banner ad (the D-pad " +
             "object sits this high). A banner shows only if it fits here with the gap above. " +
             "0 = no banner in D-pad mode.")]
    public float dpadBannerRoomUnits = 0f;

    /// <summary>The board left room at the bottom for the banner ad this round.</summary>
    public bool HasBannerSpace { get; private set; }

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
    [Tooltip("Colour of maze walls (Levels mode).")]
    public Color wallColor = Theme.Purple;

    public int width { get; private set; }
    public int height { get; private set; }
    public int CellCount => width * height;
    public Vector2 Center { get; private set; }
    public Vector2 WorldSize => new Vector2(width, height) * cellSize;

    private Vector2 origin; // bottom-left corner of cell (0,0)

    private readonly HashSet<Vector2Int> walls = new HashSet<Vector2Int>();
    private readonly List<SpriteRenderer> wallBlocks = new List<SpriteRenderer>();
    private Transform wallRoot;

    /// <summary>Maze wall cells (Levels mode); empty in the other modes.</summary>
    public IReadOnlyCollection<Vector2Int> Walls => walls;

    private void Awake()
    {
        Instance = this;

        // The equipped board theme (bought in the menu's Themes window).
        BoardThemes.Apply(this, Camera.main);

        if (SaveData.Controls == ControlScheme.DPad)
            bottomReserved = bottomReservedDPad;

        Camera cam = Camera.main;
        if (cam != null) Layout(cam, Screen.width, Screen.height, Screen.safeArea);
        else
        {
            Center = FixedSize();
            origin = Center - WorldSize * 0.5f;
            BuildVisuals();
        }
    }

    /// <summary>Sizes the grid and camera for a screen and redraws the board.</summary>
    public void Layout(Camera cam, float screenW, float screenH, Rect safe)
    {
        Center = FitToScreen(cam, screenW, screenH, safe);
        origin = Center - WorldSize * 0.5f;
        BuildVisuals();
    }

    private Vector2 FixedSize()
    {
        width = Mathf.Max(5, columns);
        height = Mathf.Max(5, minRows);
        return transform.position;
    }

    private Vector2 FitToScreen(Camera cam, float screenW, float screenH, Rect safe)
    {
        DisablePixelPerfect(cam);

        screenW = Mathf.Max(1, screenW);
        screenH = Mathf.Max(1, screenH);
        float aspect = screenW / screenH;

        float safeX0 = safe.xMin / screenW, safeX1 = safe.xMax / screenW;
        float safeY0 = safe.yMin / screenH, safeY1 = safe.yMax / screenH;

        // Exact space for the HUD and controls, from the canvas layout.
        bool dpad = SaveData.Controls == ControlScheme.DPad;
        float safeH = Mathf.Max(1f, safe.height);
        if (hudScaler != null)
        {
            float scale = CanvasScale(hudScaler, screenW, screenH);
            topReserved = Mathf.Clamp(hudUnits * scale / safeH, 0f, 0.45f);
            bottomReserved = Mathf.Clamp((dpad ? dpadUnits : controlsUnits) * scale / safeH, 0f, 0.5f);
        }

        // Room for the banner ad plus a gap, when one has loaded. (Measured from
        // the safe-area bottom, which is the most it can need.)
        float bannerPx = Ads.BannerHeight;
        float unitPx = hudScaler != null ? CanvasScale(hudScaler, screenW, screenH) : 0f;
        if (dpad)
        {
            // The D-pad already sits above a strip kept for the banner (dpadUnits
            // includes it); show the banner only if it fits under the D-pad.
            HasBannerSpace = bannerPx > 0f && unitPx > 0f &&
                             bannerPx + bannerGapUnits * unitPx <= dpadBannerRoomUnits * unitPx;
        }
        else HasBannerSpace = bannerPx > 0f;

        if (Debug.isDebugBuild)
            Debug.Log("Board: " + (dpad ? "D-pad" : "swipe") + " mode, banner " +
                      (HasBannerSpace ? "fits" : bannerPx > 0f ? "does not fit" : "not loaded yet"));
        if (HasBannerSpace && !dpad)
        {
            float gapPx = hudScaler != null ? bannerGapUnits * CanvasScale(hudScaler, screenW, screenH) : 0.025f * safeH;
            bottomReserved = Mathf.Clamp(Mathf.Max(bottomReserved, (bannerPx + gapPx) / safeH), 0f, 0.5f);
        }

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

    /// <summary>Screen pixels per canvas unit, as the CanvasScaler computes it.</summary>
    public static float CanvasScale(CanvasScaler scaler, float screenW, float screenH)
    {
        if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
            return scaler.scaleFactor;

        Vector2 r = scaler.referenceResolution;
        switch (scaler.screenMatchMode)
        {
            case CanvasScaler.ScreenMatchMode.Expand:
                return Mathf.Min(screenW / r.x, screenH / r.y);
            case CanvasScaler.ScreenMatchMode.Shrink:
                return Mathf.Max(screenW / r.x, screenH / r.y);
            default:
                float w = Mathf.Log(screenW / r.x, 2f), h = Mathf.Log(screenH / r.y, 2f);
                return Mathf.Pow(2f, Mathf.Lerp(w, h, scaler.matchWidthOrHeight));
        }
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

    /// <summary>Replaces the maze walls and draws a block on each.</summary>
    public void SetWalls(IEnumerable<Vector2Int> cells)
    {
        walls.Clear();
        if (cells != null) walls.UnionWith(cells);

        if (wallRoot == null)
        {
            wallRoot = new GameObject("Walls").transform;
            wallRoot.SetParent(transform, false);
        }

        Sprite sprite = ExtrasArt.Instance != null ? ExtrasArt.Instance.wall : null;
        int i = 0;
        foreach (Vector2Int c in walls)
        {
            if (i == wallBlocks.Count)
            {
                var go = new GameObject("Wall");
                go.transform.SetParent(wallRoot, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = SortOrder.Walls;
                wallBlocks.Add(sr);
            }

            SpriteRenderer block = wallBlocks[i++];
            block.gameObject.SetActive(true);
            block.sprite = sprite;
            block.color = wallColor;
            block.transform.position = GridToWorld(c);
            float size = sprite != null ? sprite.bounds.size.x : 1f;
            block.transform.localScale = Vector3.one * (cellSize * 0.96f / size);
        }

        for (; i < wallBlocks.Count; i++)
            wallBlocks[i].gameObject.SetActive(false);
    }

    public bool IsWall(Vector2Int cell) => walls.Contains(cell);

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
