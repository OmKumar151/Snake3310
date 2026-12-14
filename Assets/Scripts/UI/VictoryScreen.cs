using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The win screen: shown instead of the game-over popup when a maze level is
/// cleared or the snake fills the whole board. Stars pop in one by one over
/// falling confetti. Built in code by GameUI.
/// </summary>
public class VictoryScreen : MonoBehaviour
{
    private UIPanel panel;
    private RectTransform card;
    private RectTransform confetti;
    private TMP_Text title, subtitle, timeText, hintText, coinsText, bonusText;
    private RectTransform starRow, timeRow;
    private Image[] stars;
    private Button nextButton, replayButton, menuButton, doubleButton;
    private Coroutine routine;
    private ExtrasArt art;
    private GameManager gm;

    public bool IsShown => panel != null && panel.IsShown;

    public void Build(RectTransform canvasRoot, GameManager manager)
    {
        gm = manager;
        art = ExtrasArt.Instance;
        if (art == null) return;

        panel = UiKit.Popup(canvasRoot, "VictoryPopup", new Vector2(900, 1300), out card);

        title = UiKit.Txt(card, "Title", "LEVEL CLEAR!", 76, Theme.Mint, true,
            UiKit.Top, new Vector2(0, -50), new Vector2(820, 100));
        title.enableAutoSizing = true;
        title.fontSizeMin = 50;
        title.fontSizeMax = 76;
        subtitle = UiKit.Txt(card, "Subtitle", "", 40, Theme.TextDim, true,
            UiKit.Top, new Vector2(0, -150), new Vector2(800, 60));

        starRow = UiKit.Rect("Stars", card);
        UiKit.Place(starRow, UiKit.Top, new Vector2(0, -230), new Vector2(720, 230));
        stars = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 220f;
            float y = i == 1 ? 20f : -20f;
            float size = i == 1 ? 210f : 180f;
            UiKit.Icon(starRow, "Slot" + i, art.star, Theme.Text.WithAlpha(0.1f), UiKit.Center, new Vector2(x, y), size);
            stars[i] = UiKit.Icon(starRow, "Star" + i, art.star, Theme.Yellow, UiKit.Center, new Vector2(x, y), size);
        }

        timeRow = UiKit.Row(card, "TimeRow", UiKit.Top, new Vector2(0, -500), new Vector2(700, 80), 14);
        UiKit.Layout(UiKit.Img(timeRow, "Clock", art.clock, Theme.Text).gameObject, 56, 56);
        timeText = UiKit.Txt(timeRow, "Time", "0:00", 56, Theme.Text, true);

        hintText = UiKit.Txt(card, "Hint", "", 34, Theme.TextDim, false,
            UiKit.Top, new Vector2(0, -585), new Vector2(800, 50));

        coinsText = UiKit.CoinAmount(card, "Coins", 0, 66, UiKit.Top, new Vector2(0, -660));
        bonusText = UiKit.Txt(card, "Bonus", "", 32, Theme.Yellow, false,
            UiKit.Top, new Vector2(0, -750), new Vector2(800, 46));

        nextButton = UiKit.PillButton(card, "NextButton", "NEXT LEVEL", art.play, Theme.Mint, Theme.Ink,
            UiKit.Bottom, new Vector2(0, 200), new Vector2(640, 170), 64);
        replayButton = UiKit.PillButton(card, "ReplayButton", "REPLAY", art.restart, Theme.SurfaceLight, Theme.Text,
            UiKit.Bottom, new Vector2(-165, 50), new Vector2(310, 120), 44);
        menuButton = UiKit.PillButton(card, "MenuButton", "MENU", art.home, Theme.SurfaceLight, Theme.Text,
            UiKit.Bottom, new Vector2(165, 50), new Vector2(310, 120), 44);

        nextButton.onClick.AddListener(() => Ads.BetweenRounds(NextLevel));
        replayButton.onClick.AddListener(() => Ads.BetweenRounds(gm.RestartGame));
        menuButton.onClick.AddListener(() => Ads.BetweenRounds(gm.GoToMenu));

        doubleButton = UiKit.PillButton(card, "DoubleAdButton", "2X COINS (AD)", art.coin, Theme.Yellow, Theme.Ink,
            UiKit.Bottom, new Vector2(0, 388), new Vector2(640, 100), 42);
        doubleButton.onClick.AddListener(DoubleCoins);

        // Confetti falls over everything, without catching taps.
        confetti = UiKit.Rect("Confetti", panel.transform);
        UiKit.Stretch(confetti);
    }

    public void Show()
    {
        if (panel == null) return;

        bool level = gm.IsLevels;
        bool hasNext = level && gm.LevelIndex + 1 < Levels.Count;

        title.text = level ? "LEVEL " + (gm.LevelIndex + 1) + " CLEAR!" : "BOARD CLEARED!";
        subtitle.text = level ? gm.CurrentLevel.name.ToUpperInvariant() : "SCORE  " + gm.Score;

        starRow.gameObject.SetActive(level);
        timeRow.gameObject.SetActive(level);
        timeText.text = Levels.FormatTime(gm.RoundTime);
        hintText.text = !level ? (gm.IsNewBest ? "NEW BEST!" : "BEST  " + gm.Best)
            : gm.Stars >= 3 ? "Perfect run!"
            : gm.Stars == 2 ? "3 stars: clear it in " + Levels.FormatTime(Levels.ThreeStarTime(gm.CurrentLevel))
            : "2 stars: clear it in " + Levels.FormatTime(Levels.TwoStarTime(gm.CurrentLevel));
        hintText.color = !level && gm.IsNewBest ? Theme.Yellow : Theme.TextDim;

        coinsText.text = "+" + gm.CoinsEarned;
        doubleButton.interactable = true;
        doubleButton.gameObject.SetActive(Ads.RewardedReady && gm.CanDoubleCoins);
        bonusText.text = gm.FirstClear ? "includes +" + gm.LevelReward + " for the first clear" : "";

        // The main button: next level when there is one, otherwise replay.
        nextButton.gameObject.SetActive(hasNext);
        Place(replayButton, hasNext ? new Vector2(-165, 50) : new Vector2(0, 200), hasNext ? new Vector2(310, 120) : new Vector2(640, 170));
        Place(menuButton, hasNext ? new Vector2(165, 50) : new Vector2(0, 50), hasNext ? new Vector2(310, 120) : new Vector2(640, 120));
        replayButton.image.color = hasNext ? Theme.SurfaceLight : Theme.Mint;
        SetLabelColor(replayButton, hasNext ? Theme.Text : Theme.Ink);

        for (int i = 0; i < 3; i++) stars[i].transform.localScale = Vector3.zero;

        panel.Show();
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Celebrate(level ? gm.Stars : 0));
    }

    public void Hide()
    {
        if (panel == null || !panel.IsShown) return;
        if (routine != null) StopCoroutine(routine);
        routine = null;
        for (int i = confetti.childCount - 1; i >= 0; i--) Destroy(confetti.GetChild(i).gameObject);
        panel.Hide();
    }

    private void DoubleCoins()
    {
        doubleButton.interactable = false;
        Ads.ShowRewarded(earned =>
        {
            doubleButton.gameObject.SetActive(false);
            if (!earned) return;

            gm.DoubleCoins();
            coinsText.text = "+" + gm.CoinsEarned;
            bonusText.text = "";
            AudioManager.Play(Sfx.Coin);
        });
    }

    private void NextLevel()
    {
        GameSession.Mode = GameMode.Levels;
        GameSession.Level = gm.LevelIndex + 1;
        Services.LoadScene(Services.GameScene);
    }

    private IEnumerator Celebrate(int starCount)
    {
        AudioManager.Play(Sfx.NewBest);
        Haptics.Vibrate(40);
        StartCoroutine(Confetti());

        yield return new WaitForSecondsRealtime(0.35f);

        for (int i = 0; i < starCount; i++)
        {
            AudioManager.Play(Sfx.Coin, 1f + 0.15f * i);
            Haptics.Vibrate(20, androidOnly: true);
            yield return Pop(stars[i].rectTransform);
        }

        routine = null;
    }

    private static IEnumerator Pop(RectTransform rt)
    {
        const float time = 0.3f;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float x = t / time;
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float s = 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); // ease out back
            rt.localScale = Vector3.one * s;
            rt.localRotation = Quaternion.Euler(0f, 0f, (1f - x) * -40f);
            yield return null;
        }

        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    private IEnumerator Confetti()
    {
        Color[] colors = { Theme.Mint, Theme.Yellow, Theme.Pink, Theme.Cyan, Theme.Purple, Theme.Orange, Theme.Coral };
        Rect area = confetti.rect;
        const int count = 90;

        var pieces = new RectTransform[count];
        var velocity = new Vector2[count];
        var spin = new float[count];

        for (int i = 0; i < count; i++)
        {
            Image img = UiKit.Img(confetti, "Piece", art.rounded, colors[i % colors.Length]);
            RectTransform rt = img.rectTransform;
            rt.sizeDelta = new Vector2(Random.Range(16f, 26f), Random.Range(26f, 40f));
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(Random.Range(-area.width * 0.5f, area.width * 0.5f),
                                              Random.Range(20f, 700f));
            rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            pieces[i] = rt;
            velocity[i] = new Vector2(Random.Range(-90f, 90f), -Random.Range(450f, 850f));
            spin[i] = Random.Range(-360f, 360f);
        }

        float bottom = -area.height - 100f;
        for (float t = 0f; t < 4.5f; t += Time.unscaledDeltaTime)
        {
            float dt = Time.unscaledDeltaTime;
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                RectTransform rt = pieces[i];
                if (rt == null) continue;

                Vector2 p = rt.anchoredPosition;
                if (p.y < bottom) continue;
                any = true;

                p += new Vector2(velocity[i].x + Mathf.Sin((t + i) * 3f) * 60f, velocity[i].y) * dt;
                rt.anchoredPosition = p;
                rt.Rotate(0f, 0f, spin[i] * dt);
                // Flutter: the piece turns edge-on and back.
                rt.localScale = new Vector3(Mathf.Abs(Mathf.Cos((t + i * 0.37f) * 6f)), 1f, 1f);
            }

            if (!any) break;
            yield return null;
        }

        foreach (RectTransform rt in pieces)
            if (rt != null) Destroy(rt.gameObject);
    }

    private static void Place(Button b, Vector2 pos, Vector2 size)
    {
        var rt = (RectTransform)b.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var row = (RectTransform)rt.Find("Row");
        if (row != null) row.sizeDelta = size;
    }

    private static void SetLabelColor(Button b, Color c)
    {
        foreach (Graphic g in b.transform.Find("Row").GetComponentsInChildren<Graphic>())
            g.color = c;
    }
}
