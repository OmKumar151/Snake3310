using UnityEngine;

/// <summary>
/// The "Neon Night" palette shared by code-built UI, the board and effects.
/// Matches the colours in Tools/generate_assets.py.
/// </summary>
public static class Theme
{
    public static readonly Color Background = Hex(0x101426);
    public static readonly Color Surface = Hex(0x1B2340);
    public static readonly Color SurfaceLight = Hex(0x283461);
    public static readonly Color BoardA = Hex(0x18203B);
    public static readonly Color BoardB = Hex(0x1D2645);

    public static readonly Color Text = Hex(0xF4F6FF);
    public static readonly Color TextDim = Hex(0x9AA6C8);
    public static readonly Color Ink = Hex(0x101426);

    public static readonly Color Mint = Hex(0x4BE3AC);
    public static readonly Color Yellow = Hex(0xFFD166);
    public static readonly Color Gold = Hex(0xFFBE3C);
    public static readonly Color Coral = Hex(0xFF6363);
    public static readonly Color Pink = Hex(0xFF6B9A);
    public static readonly Color Cyan = Hex(0x4CC9F0);
    public static readonly Color Purple = Hex(0x9B5DE5);
    public static readonly Color Orange = Hex(0xFF9F43);

    public static readonly Color Overlay = new Color(0.02f, 0.03f, 0.07f, 0.78f);

    public static Color Hex(int rgb, float alpha = 1f)
    {
        return new Color(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f,
            alpha);
    }

    public static Color WithAlpha(this Color c, float a) => new Color(c.r, c.g, c.b, a);
}

/// <summary>Sorting orders for world-space renderers, back to front.</summary>
public static class SortOrder
{
    public const int BoardShadow = -30;
    public const int BoardFrame = -20;
    public const int BoardTiles = -10;
    public const int Walls = -5;
    public const int PickupGlow = 0;
    public const int Pickup = 1;
    public const int SnakeBody = 10;
    public const int SnakeHead = 12;
    public const int SnakeEyes = 13;
    public const int Effects = 20;
    public const int FloatingText = 30;
}
