using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes Assets/Resources/ExtrasArt.asset: the sprites used by the screens
/// built in code (levels, achievements, board themes, victory). Runs by
/// itself when the asset is missing, and as part of Build Game.
/// </summary>
[InitializeOnLoad]
public static class ExtrasArtBuilder
{
    private const string AssetPath = "Assets/Resources/ExtrasArt.asset";
    private const string Art = "Assets/Art/";

    static ExtrasArtBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var existing = AssetDatabase.LoadAssetAtPath<ExtrasArt>(AssetPath);
            if (existing == null || existing.swipe == null) Build(); // missing, or from before the round intro
        };
    }

    [MenuItem("Snake3310/Build Extras Art", priority = 25)]
    public static void Build()
    {
        foreach (string rel in new[] { "Icons/icon_maze.png", "Icons/icon_board.png", "Board/board_wall.png" })
            AssetDatabase.ImportAsset(Art + rel); // picks up ArtImportSettings

        var art = AssetDatabase.LoadAssetAtPath<ExtrasArt>(AssetPath);
        bool isNew = art == null;
        if (isNew) art = ScriptableObject.CreateInstance<ExtrasArt>();

        art.rounded = S("UI/ui_rounded.png");
        art.panel = S("UI/ui_panel.png");
        art.shadow = S("UI/ui_shadow.png");
        art.circle = S("UI/ui_circle.png");
        art.star = S("Icons/icon_star.png");
        art.trophy = S("Icons/icon_trophy.png");
        art.lockIcon = S("Icons/icon_lock.png");
        art.check = S("Icons/icon_check.png");
        art.coin = S("Icons/icon_coin.png");
        art.close = S("Icons/icon_close.png");
        art.home = S("Icons/icon_home.png");
        art.restart = S("Icons/icon_restart.png");
        art.play = S("Icons/icon_play.png");
        art.maze = S("Icons/icon_maze.png");
        art.board = S("Icons/icon_board.png");
        art.clock = S("Icons/icon_clock.png");
        art.swipe = S("Icons/icon_swipe.png");
        art.dpad = S("Icons/icon_dpad.png");
        art.food = S("Food/food_apple.png");
        art.wall = S("Board/board_wall.png");

        if (isNew)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            AssetDatabase.CreateAsset(art, AssetPath);
        }
        else
        {
            EditorUtility.SetDirty(art);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Snake3310: built " + AssetPath);
    }

    private static Sprite S(string rel)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(Art + rel);
        if (s == null) Debug.LogWarning("Snake3310: missing sprite " + Art + rel);
        return s;
    }
}
