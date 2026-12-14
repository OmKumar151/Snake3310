using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The main menu screens built in code on top of the built scene:
/// level select (Levels mode), achievements and board themes, plus the
/// trophy and theme buttons beside SKINS. MenuUI creates it and opens
/// and closes its popups like its own.
/// </summary>
public class ExtrasMenu : MonoBehaviour
{
    public UIPanel LevelsPanel { get; private set; }
    public UIPanel AchievementsPanel { get; private set; }
    public UIPanel ThemesPanel { get; private set; }

    private MenuUI menu;
    private ExtrasArt art;

    private RectTransform levelGrid;
    private TMP_Text levelStarsText;
    private RectTransform achievementList;
    private TMP_Text achievementCountText;
    private RectTransform themeList;
    private TMP_Text themeCoinsText;

    public void Build(MenuUI owner)
    {
        menu = owner;
        art = ExtrasArt.Instance;
        if (art == null) return;

        var canvasRoot = (RectTransform)menu.transform;

        AddMenuButtons();
        LevelsPanel = BuildLevelsPopup(canvasRoot);
        AchievementsPanel = BuildAchievementsPopup(canvasRoot);
        ThemesPanel = BuildThemesPopup(canvasRoot);

        SaveData.CoinsChanged += RefreshThemes;
    }

    private void OnDestroy()
    {
        SaveData.CoinsChanged -= RefreshThemes;
        foreach (Texture2D t in previews.Values) Destroy(t);
    }

    public IEnumerable<UIPanel> Panels
    {
        get
        {
            if (LevelsPanel != null) yield return LevelsPanel;
            if (AchievementsPanel != null) yield return AchievementsPanel;
            if (ThemesPanel != null) yield return ThemesPanel;
        }
    }

    /// <summary>Called by MenuUI just before one of the popups opens.</summary>
    public void Refresh(UIPanel panel)
    {
        if (panel == LevelsPanel) RefreshLevels();
        else if (panel == AchievementsPanel) RefreshAchievements();
        else if (panel == ThemesPanel) RefreshThemes();
    }

    // ---------------- MENU BUTTONS ----------------

    // Round buttons either side of the SKINS / QUIT row, lined up with
    // wherever those sit in the scene.
    private void AddMenuButtons()
    {
        var skins = (RectTransform)menu.skinsButton.transform;
        var quit = (RectTransform)menu.quitButton.transform;
        const float size = 160f, gap = 20f;

        Button trophy = UiKit.RoundButton(skins.parent, "AchievementsButton", art.trophy,
            Theme.Surface, Theme.Yellow, UiKit.Bottom, Vector2.zero, size);
        CopyRowPlacement(skins, (RectTransform)trophy.transform,
            skins.anchoredPosition.x - skins.sizeDelta.x * 0.5f - gap - size * 0.5f);
        trophy.onClick.AddListener(() => menu.OpenPanel(AchievementsPanel));

        // With the quit button hidden (iOS), the themes button takes its place.
        bool quitShown = menu.quitButton.gameObject.activeSelf;
        Button themes = UiKit.RoundButton(skins.parent, "ThemesButton", art.board,
            Theme.Surface, Theme.Cyan, UiKit.Bottom, Vector2.zero, size);
        CopyRowPlacement(quit, (RectTransform)themes.transform,
            quitShown ? quit.anchoredPosition.x + quit.sizeDelta.x * 0.5f + gap + size * 0.5f
                      : quit.anchoredPosition.x);
        themes.onClick.AddListener(() => menu.OpenPanel(ThemesPanel));
    }

    private static void CopyRowPlacement(RectTransform from, RectTransform to, float x)
    {
        to.anchorMin = from.anchorMin;
        to.anchorMax = from.anchorMax;
        to.pivot = new Vector2(0.5f, from.pivot.y);
        // Centre it vertically on the button it sits beside.
        float centreY = from.anchoredPosition.y + (0.5f - from.pivot.y) * from.sizeDelta.y;
        to.anchoredPosition = new Vector2(x, centreY - (0.5f - to.pivot.y) * to.sizeDelta.y);
    }

    // ---------------- LEVELS ----------------

    private const int LevelColumns = 3;
    private static readonly Vector2 LevelTile = new Vector2(250, 250);
    private const float LevelGap = 28f;

    private UIPanel BuildLevelsPopup(RectTransform canvasRoot)
    {
        int rows = Mathf.CeilToInt(Levels.Count / (float)LevelColumns);
        float gridH = rows * LevelTile.y + (rows - 1) * LevelGap;
        var cardSize = new Vector2(940, 260 + gridH + 60);

        UIPanel panel = UiKit.Popup(canvasRoot, "LevelsPopup", cardSize, out RectTransform card);
        UiKit.Title(card, "LEVELS");
        UiKit.CloseButton(card).onClick.AddListener(menu.CloseAllPanels);

        RectTransform starRow = UiKit.Row(card, "Stars", UiKit.Top, new Vector2(0, -160), new Vector2(600, 70), 14);
        UiKit.Layout(UiKit.Img(starRow, "Star", art.star, Theme.Yellow).gameObject, 56, 56);
        levelStarsText = UiKit.Txt(starRow, "Count", "0 / 0", 48, Theme.Yellow, true);

        levelGrid = UiKit.Rect("Grid", card);
        float gridW = LevelColumns * LevelTile.x + (LevelColumns - 1) * LevelGap;
        UiKit.Place(levelGrid, UiKit.Top, new Vector2(0, -230), new Vector2(gridW, gridH));
        var grid = levelGrid.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = LevelTile;
        grid.spacing = new Vector2(LevelGap, LevelGap);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = LevelColumns;
        grid.childAlignment = TextAnchor.UpperCenter;

        for (int i = 0; i < Levels.Count; i++)
        {
            int index = i;
            Button tile = UiKit.Btn(levelGrid, "Level" + (i + 1), Theme.SurfaceLight, UiKit.Center, Vector2.zero, LevelTile);
            tile.image.pixelsPerUnitMultiplier = 0.5f;
            tile.onClick.AddListener(() => menu.PlayLevel(index));

            UiKit.Txt(tile.transform, "Number", (i + 1).ToString(), 92, Theme.Text, true,
                UiKit.Top, new Vector2(0, -22), new Vector2(230, 100));
            TMP_Text name = UiKit.Txt(tile.transform, "Name", Levels.All[i].name.ToUpperInvariant(), 26, Theme.TextDim, true,
                UiKit.Top, new Vector2(0, -122), new Vector2(230, 36));
            name.enableAutoSizing = true;
            name.fontSizeMin = 18;
            name.fontSizeMax = 26;
            UiKit.Icon(tile.transform, "Lock", art.lockIcon, Theme.TextDim, UiKit.Top, new Vector2(0, -34), 84);

            RectTransform stars = UiKit.Row(tile.transform, "Stars", UiKit.Bottom, new Vector2(0, 22), new Vector2(230, 60), 6);
            for (int s = 0; s < 3; s++)
                UiKit.Layout(UiKit.Img(stars, "Star" + s, art.star, Theme.Yellow).gameObject, 54, 54);
        }

        return panel;
    }

    private void RefreshLevels()
    {
        levelStarsText.text = Levels.TotalStars + " / " + Levels.MaxStars;
        int next = Levels.NextToPlay;

        for (int i = 0; i < levelGrid.childCount && i < Levels.Count; i++)
        {
            Transform tile = levelGrid.GetChild(i);
            bool unlocked = Levels.IsUnlocked(i);
            int stars = Levels.Stars(i);
            bool isNext = unlocked && i == next && stars == 0;

            var button = tile.GetComponent<Button>();
            button.interactable = unlocked;
            button.image.color = !unlocked ? Theme.Background : isNext ? Theme.Mint : Theme.SurfaceLight;

            Color text = isNext ? Theme.Ink : Theme.Text;
            tile.Find("Number").gameObject.SetActive(unlocked);
            tile.Find("Number").GetComponent<TMP_Text>().color = text;
            tile.Find("Name").GetComponent<TMP_Text>().color = isNext ? Theme.Ink.WithAlpha(0.75f) : Theme.TextDim;
            tile.Find("Lock").gameObject.SetActive(!unlocked);

            Transform starRow = tile.Find("Stars");
            for (int s = 0; s < 3; s++)
            {
                var star = starRow.GetChild(s).GetComponent<Image>();
                star.color = s < stars ? Theme.Yellow
                    : isNext ? Theme.Ink.WithAlpha(0.25f)
                    : Theme.Text.WithAlpha(unlocked ? 0.15f : 0.07f);
            }
        }
    }

    // ---------------- ACHIEVEMENTS ----------------

    private UIPanel BuildAchievementsPopup(RectTransform canvasRoot)
    {
        UIPanel panel = UiKit.Popup(canvasRoot, "AchievementsPopup", new Vector2(940, 1560), out RectTransform card);
        UiKit.Title(card, "ACHIEVEMENTS");
        UiKit.CloseButton(card).onClick.AddListener(menu.CloseAllPanels);

        achievementCountText = UiKit.Txt(card, "Count", "", 40, Theme.TextDim, true,
            UiKit.Top, new Vector2(0, -160), new Vector2(700, 56));

        achievementList = UiKit.ScrollList(card, 230, 40, 18);
        return panel;
    }

    private void RefreshAchievements()
    {
        achievementCountText.text = Achievements.UnlockedCount + " / " + Achievements.All.Length + " UNLOCKED";

        for (int i = achievementList.childCount - 1; i >= 0; i--)
            Destroy(achievementList.GetChild(i).gameObject);

        // Closest to done first; finished ones at the end.
        var order = new List<Achievements.Info>(Achievements.All);
        order.Sort((a, b) => Rank(b).CompareTo(Rank(a)));

        foreach (Achievements.Info a in order)
            AchievementRow(a);
    }

    private static float Rank(Achievements.Info a) =>
        Achievements.Has(a) ? -1f : Achievements.Progress(a) / (float)Mathf.Max(1, a.target);

    private void AchievementRow(Achievements.Info a)
    {
        bool done = Achievements.Has(a);

        Image row = UiKit.Tile(achievementList, a.id, done ? Theme.SurfaceLight.WithAlpha(0.6f) : Theme.SurfaceLight, new Vector2(0, 170));
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 170;

        Image medal = UiKit.Img(row.transform, "Medal", art.circle, done ? Theme.Gold : Theme.Surface);
        UiKit.Place(medal.rectTransform, UiKit.Left, new Vector2(24, 0), new Vector2(120, 120));
        UiKit.Icon(medal.transform, "Icon", done ? art.trophy : art.lockIcon, done ? Theme.Ink : Theme.TextDim,
            UiKit.Center, Vector2.zero, done ? 76 : 60);

        TMP_Text title = UiKit.Txt(row.transform, "Title", a.title, 44, done ? Theme.Yellow : Theme.Text, true,
            UiKit.TopLeft, new Vector2(168, -26), new Vector2(470, 56));
        title.alignment = TextAlignmentOptions.MidlineLeft;
        title.enableAutoSizing = true;
        title.fontSizeMin = 30;
        title.fontSizeMax = 44;

        TMP_Text desc = UiKit.Txt(row.transform, "Description", a.description, 30, Theme.TextDim, false,
            UiKit.TopLeft, new Vector2(168, -88), new Vector2(470, 56));
        desc.alignment = TextAlignmentOptions.MidlineLeft;
        desc.enableAutoSizing = true;
        desc.fontSizeMin = 22;
        desc.fontSizeMax = 30;

        if (done)
        {
            UiKit.Icon(row.transform, "Done", art.check, Theme.Mint, UiKit.Right, new Vector2(-40, 0), 70);
            return;
        }

        UiKit.CoinAmount(row.transform, "Reward", a.reward, 38, UiKit.TopRight, new Vector2(-20, -24));
        if (a.target > 1)
        {
            UiKit.Txt(row.transform, "Progress", Achievements.Progress(a) + " / " + a.target, 34, Theme.Text, true,
                UiKit.BottomRight, new Vector2(-30, 26), new Vector2(200, 46)).alignment = TextAlignmentOptions.MidlineRight;
        }
    }

    // ---------------- BOARD THEMES ----------------

    private UIPanel BuildThemesPopup(RectTransform canvasRoot)
    {
        UIPanel panel = UiKit.Popup(canvasRoot, "ThemesPopup", new Vector2(940, 1560), out RectTransform card);
        UiKit.Title(card, "BOARD THEMES");
        UiKit.CloseButton(card).onClick.AddListener(menu.CloseAllPanels);

        themeCoinsText = UiKit.CoinAmount(card, "Coins", SaveData.Coins, 46, UiKit.Top, new Vector2(0, -150));
        themeList = UiKit.ScrollList(card, 230, 40, 30);
        return panel;
    }

    private void RefreshThemes()
    {
        if (themeList == null) return;
        themeCoinsText.text = SaveData.Coins.ToString();

        for (int i = themeList.childCount - 1; i >= 0; i--)
            Destroy(themeList.GetChild(i).gameObject);

        RectTransform row = null;
        for (int i = 0; i < BoardThemes.All.Length; i++)
        {
            if (i % 2 == 0)
            {
                row = UiKit.Rect("Row", themeList);
                row.sizeDelta = new Vector2(0, 430);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 430;
                var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.spacing = 30;
                h.childAlignment = TextAnchor.MiddleCenter;
                h.childControlWidth = h.childControlHeight = false;
                h.childForceExpandWidth = h.childForceExpandHeight = false;
            }

            ThemeCard(row, BoardThemes.All[i]);
        }
    }

    private void ThemeCard(RectTransform row, BoardThemes.BoardTheme theme)
    {
        bool owned = BoardThemes.IsOwned(theme);
        bool equipped = BoardThemes.Selected == theme;

        Image card = UiKit.Tile(row, theme.id, equipped ? Theme.Mint.WithAlpha(0.25f) : Theme.SurfaceLight, new Vector2(400, 430));

        // Preview: the board's colours, a frame and a few maze blocks.
        Image frame = UiKit.Img(card.transform, "Frame", art.rounded, theme.frame, sliced: true);
        UiKit.Place(frame.rectTransform, UiKit.Top, new Vector2(0, -22), new Vector2(200, 200));
        frame.pixelsPerUnitMultiplier = 2f;
        RectTransform board = UiKit.Rect("Board", frame.transform);
        UiKit.Place(board, UiKit.Center, Vector2.zero, new Vector2(178, 178));
        var preview = board.gameObject.AddComponent<RawImage>();
        preview.texture = PreviewTexture(theme);
        preview.raycastTarget = false;

        TMP_Text name = UiKit.Txt(card.transform, "Name", theme.name.ToUpperInvariant(), 40, Theme.Text, true,
            UiKit.Top, new Vector2(0, -232), new Vector2(380, 54));
        name.enableAutoSizing = true;
        name.fontSizeMin = 28;
        name.fontSizeMax = 40;

        Button button;
        if (equipped)
        {
            button = UiKit.PillButton(card.transform, "Button", "EQUIPPED", art.check, Theme.Mint, Theme.Ink,
                UiKit.Bottom, new Vector2(0, 26), new Vector2(340, 96), 38);
            button.interactable = false;
        }
        else if (owned)
        {
            button = UiKit.PillButton(card.transform, "Button", "EQUIP", null, Theme.Cyan, Theme.Ink,
                UiKit.Bottom, new Vector2(0, 26), new Vector2(340, 96), 40);
        }
        else
        {
            bool affordable = SaveData.Coins >= theme.price;
            button = UiKit.PillButton(card.transform, "Button", theme.price.ToString(), art.coin,
                affordable ? Theme.Yellow : Theme.Surface, affordable ? Theme.Ink : Theme.TextDim,
                UiKit.Bottom, new Vector2(0, 26), new Vector2(340, 96), 44);
            // The coin keeps its own colours.
            button.transform.Find("Row/Icon").GetComponent<Image>().color = Color.white;
        }

        button.onClick.AddListener(() => OnThemePressed(theme, card.rectTransform));
    }

    private void OnThemePressed(BoardThemes.BoardTheme theme, RectTransform card)
    {
        bool owned = BoardThemes.IsOwned(theme);

        if (BoardThemes.TryBuy(theme))
        {
            if (!owned)
            {
                AudioManager.Play(Sfx.Coin);
                Haptics.Vibrate(30);
            }
            RefreshThemes();
        }
        else
        {
            AudioManager.Play(Sfx.Error);
            // One shake at a time, or the card would drift from its place.
            if (!shaking) StartCoroutine(Shake(card));
        }
    }

    private bool shaking;

    private System.Collections.IEnumerator Shake(RectTransform rt)
    {
        shaking = true;
        Vector2 start = rt.anchoredPosition;
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            if (rt == null) break;
            rt.anchoredPosition = start + new Vector2(Mathf.Sin(t * 60f) * 12f * (1f - t / 0.3f), 0f);
            yield return null;
        }
        if (rt != null) rt.anchoredPosition = start;
        shaking = false;
    }

    private readonly Dictionary<string, Texture2D> previews = new Dictionary<string, Texture2D>();

    private Texture2D PreviewTexture(BoardThemes.BoardTheme theme)
    {
        if (previews.TryGetValue(theme.id, out Texture2D cached)) return cached;

        const int n = 8;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "ThemePreview"
        };

        var walls = new HashSet<Vector2Int>
        {
            new Vector2Int(1, 5), new Vector2Int(2, 5), new Vector2Int(3, 5),
            new Vector2Int(5, 1), new Vector2Int(5, 2),
        };

        var pixels = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                pixels[y * n + x] = walls.Contains(new Vector2Int(x, y)) ? (Color32)theme.wall
                    : ((x + y) & 1) == 0 ? (Color32)theme.tileA : (Color32)theme.tileB;

        tex.SetPixels32(pixels);
        tex.Apply();
        previews[theme.id] = tex;
        return tex;
    }
}
