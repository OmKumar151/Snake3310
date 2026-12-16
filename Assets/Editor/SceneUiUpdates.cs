using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Snake3310 > Apply UI Updates To Scenes: writes UI changes into the MainMenu
/// and Game scenes themselves (sizes on the objects, new objects in the
/// hierarchy), then saves both scenes. Safe to run again: anything already
/// done is left as it is. Edit > Undo or git can take a change back.
///
/// Holds:
///   - bigger, consistent button icons (tester feedback), see IconSizing
///   - pause panel: RESTART / MENU with a margin, shorter card
///   - "MenuBanner" object for the main menu's banner ad
///   - D-pad raised above a strip kept for the banner ad (Board.dpadBannerRoomUnits)
/// </summary>
internal static class SceneUiUpdates
{
    private const string GameScenePath = "Assets/Scenes/Game.unity";
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";

    [MenuItem("Snake3310/Apply UI Updates To Scenes", priority = 30)]
    private static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("UI updates", "Stop Play mode first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string reopen = SceneManager.GetActiveScene().path;
        IconSizing.Changed.Clear();

        bool game = Run(GameScenePath, UpdateGame);
        bool menu = Run(MenuScenePath, UpdateMenu);

        if (!string.IsNullOrEmpty(reopen)) EditorSceneManager.OpenScene(reopen);

        string list = IconSizing.Changed.Count == 0
            ? "Nothing to change: the scenes are already up to date."
            : string.Join("\n", IconSizing.Changed.Take(40)) +
              (IconSizing.Changed.Count > 40 ? $"\n... and {IconSizing.Changed.Count - 40} more" : "");
        EditorUtility.DisplayDialog("UI updates",
            (game && menu ? "" : "A scene could not be updated - see the Console.\n\n") + list, "OK");
    }

    private static bool Run(string path, System.Func<Scene, bool> update)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        int before = IconSizing.Changed.Count;
        if (!update(scene)) return false;
        if (IconSizing.Changed.Count > before)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        return true;
    }

    private static T Find<T>() where T : Object =>
        Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);

    // ---------------- GAME ----------------

    private static bool UpdateGame(Scene scene)
    {
        GameUI ui = Find<GameUI>();
        if (ui == null) { Debug.LogError("UI updates: no GameUI in the Game scene."); return false; }

        // Pause panel: RESTART / MENU a little wider, with a margin inside the 820-wide card.
        foreach (Button b in new[] { ui.pauseRestartButton, ui.pauseHomeButton })
        {
            var rt = (RectTransform)b.transform;
            var pos = new Vector2(Mathf.Sign(rt.anchoredPosition.x) * 175f, rt.anchoredPosition.y);
            var size = new Vector2(330f, 150f);
            if (rt.anchoredPosition == pos && rt.sizeDelta == size) continue;

            Undo.RecordObject(rt, "Pause buttons");
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            if (rt.Find("Row") is RectTransform row)
            {
                Undo.RecordObject(row, "Pause buttons");
                row.sizeDelta = size;
            }
            IconSizing.Note($"{b.name}: 330 x 150");
        }

        IconSizing.Pill(ui.resumeButton);
        IconSizing.Pill(ui.pauseRestartButton);
        IconSizing.Pill(ui.pauseHomeButton);
        foreach (string toggle in new[] { "SoundToggle", "MusicToggle", "VibrationToggle" })
            IconSizing.ForEachNamed(ui.pausePanel.transform, toggle, t => IconSizing.Round(t));

        // The top group hangs from the card's top and the sound row sits on its
        // bottom, so a shorter card closes the empty gap between them.
        IconSizing.ForEachNamed(ui.pausePanel.transform, "Card", t =>
        {
            var card = (RectTransform)t;
            if (card.sizeDelta.y <= 900f) return;
            Undo.RecordObject(card, "Pause card");
            card.sizeDelta = new Vector2(card.sizeDelta.x, 860f);
            IconSizing.Note("Pause card: height 980 -> 860");
        });

        // Result screen and HUD.
        IconSizing.Pill(ui.againButton);
        IconSizing.Pill(ui.overHomeButton);
        IconSizing.Round(ui.pauseButton);

        RaiseDPadForBanner(ui);
        return true;
    }

    // D-pad mode keeps the banner ad: the D-pad moves up so a strip at the
    // bottom stays free for the banner (phone banners are ~130-165 canvas
    // units) plus a gap, and the board's D-pad space grows by the same amount.
    private const float DPadBannerRoom = 220f;

    private static void RaiseDPadForBanner(GameUI ui)
    {
        Board board = Find<Board>();
        if (board == null || ui.dpad == null) return;
        if (board.dpadBannerRoomUnits > 0f) return; // already done

        var dpad = (RectTransform)ui.dpad.transform;
        float lift = DPadBannerRoom - dpad.anchoredPosition.y;
        if (lift <= 0f) return;

        Undo.RecordObject(dpad, "Raise D-pad for banner");
        Undo.RecordObject(board, "Raise D-pad for banner");
        dpad.anchoredPosition += new Vector2(0f, lift);
        board.dpadUnits += lift;
        board.dpadBannerRoomUnits = DPadBannerRoom;
        EditorUtility.SetDirty(board);
        IconSizing.Note($"DPad: raised {Mathf.RoundToInt(lift)} for the banner; Board D-pad space {Mathf.RoundToInt(board.dpadUnits - lift)} -> {Mathf.RoundToInt(board.dpadUnits)}");
    }

    // ---------------- MAIN MENU ----------------

    private static bool UpdateMenu(Scene scene)
    {
        MenuUI menu = Find<MenuUI>();
        if (menu == null) { Debug.LogError("UI updates: no MenuUI in the MainMenu scene."); return false; }

        IconSizing.Pill(menu.playButton);
        IconSizing.Pill(menu.skinsButton);
        IconSizing.Pill(menu.signInButton);

        foreach (Button b in new[] { menu.helpButton, menu.dailyButton, menu.settingsButton,
                                     menu.quitButton, menu.prevModeButton, menu.nextModeButton })
            IconSizing.Round(b);

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            IconSizing.ForEachNamed(root.transform, "ClaimButton", t => IconSizing.Pill(t));
            IconSizing.ForEachNamed(root.transform, "GotItButton", t => IconSizing.Pill(t));
            IconSizing.ForEachNamed(root.transform, "BackButton", t => IconSizing.Round(t));
            IconSizing.ForEachNamed(root.transform, "CloseButton", t => IconSizing.Close(t));
        }

        AddMenuBanner(menu);
        return true;
    }

    // The banner ad's helper as a scene object next to the menu, wired in the Inspector.
    private static void AddMenuBanner(MenuUI menu)
    {
        MenuBanner banner = Find<MenuBanner>();
        if (banner == null)
        {
            var go = new GameObject("MenuBanner");
            Undo.RegisterCreatedObjectUndo(go, "Add MenuBanner");
            go.transform.SetParent(menu.transform, false);
            banner = Undo.AddComponent<MenuBanner>(go);
            IconSizing.Note("MenuBanner: object added under " + menu.name);
        }
        else if (banner.menu != null && banner.panel != null && banner.lifted.Length > 0)
        {
            return; // already wired; keep any Inspector tweaks
        }

        Undo.RecordObject(banner, "Wire MenuBanner");
        var panel = (RectTransform)menu.mainPanel.transform;
        banner.menu = menu;
        banner.panel = panel;
        banner.decor = menu.decor;
        banner.lifted = new[]
        {
            panel.Find("ModeCard") as RectTransform,
            (RectTransform)menu.playButton.transform,
            (RectTransform)menu.skinsButton.transform,
            (RectTransform)menu.quitButton.transform,
        }.Where(r => r != null).ToArray();
        EditorUtility.SetDirty(banner);
        IconSizing.Note("MenuBanner: references set");
    }
}
