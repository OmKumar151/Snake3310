using UnityEngine;

/// <summary>
/// Sprites for the screens built in code at runtime (levels, achievements,
/// board themes, victory). Lives at Resources/ExtrasArt; made by
/// Snake3310 > Build Extras Art (and by Build Game).
/// </summary>
public class ExtrasArt : ScriptableObject
{
    [Header("UI shapes")]
    public Sprite rounded;
    public Sprite panel;
    public Sprite shadow;
    public Sprite circle;

    [Header("Icons")]
    public Sprite star;
    public Sprite trophy;
    public Sprite lockIcon;
    public Sprite check;
    public Sprite coin;
    public Sprite close;
    public Sprite home;
    public Sprite restart;
    public Sprite play;
    public Sprite maze;
    public Sprite board;
    public Sprite clock;
    public Sprite swipe;
    public Sprite dpad;
    public Sprite food;

    [Header("Board")]
    [Tooltip("Block drawn on every maze wall cell, tinted by the board theme.")]
    public Sprite wall;

    private static ExtrasArt instance;

    public static ExtrasArt Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<ExtrasArt>("ExtrasArt");

            if (instance == null)
                Debug.LogError("Snake3310: Resources/ExtrasArt is missing. Run Snake3310 > Build Extras Art.");

            return instance;
        }
    }
}
