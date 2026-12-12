using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The "how to play" card at the start of every round: how to turn, what to
/// eat, what to avoid (and, in a level, the goal and 3-star time). The round
/// waits on it until the player taps (GameManager.WaitingForTap); it fades
/// out as the 3-2-1 starts. Built in code by GameUI.
/// </summary>
public class RoundIntro : MonoBehaviour
{
    private const float RowHeight = 104f;
    private const float Width = 860f;

    private CanvasGroup group;
    private Coroutine fade;
    private TMP_Text tapText;

    public void Build(RectTransform parent, Vector3 localCenter, GameManager gm)
    {
        ExtrasArt art = ExtrasArt.Instance;
        if (art == null) return;

        bool dpad = SaveData.Controls == ControlScheme.DPad;

        // Lines: icon, tint, text.
        var icons = new Sprite[3];
        var tints = new Color[3];
        var texts = new string[3];

        icons[0] = dpad ? art.dpad : art.swipe;
        tints[0] = Theme.Text;
        texts[0] = dpad ? "TAP THE ARROWS TO TURN" : "SWIPE ANYWHERE TO TURN";

        icons[1] = art.food;
        tints[1] = Color.white;
        texts[1] = gm.IsLevels ? "EAT " + gm.CurrentLevel.goal + " FOOD TO CLEAR" : "EAT FOOD TO GROW";

        if (gm.IsLevels)
        {
            icons[2] = art.wall; tints[2] = Theme.Purple;
            texts[2] = "DON'T HIT BLOCKS OR YOURSELF";
        }
        else if (gm.Mode == GameMode.Classic)
        {
            icons[2] = art.wall; tints[2] = Theme.Pink;
            texts[2] = "DON'T HIT WALLS OR YOURSELF";
        }
        else
        {
            icons[2] = art.board; tints[2] = Theme.Cyan;
            texts[2] = "EDGES WRAP. DON'T BITE YOURSELF";
        }

        string footer = gm.IsLevels
            ? "3 STARS: UNDER " + Levels.FormatTime(Levels.ThreeStarTime(gm.CurrentLevel))
            : null;

        float tapHeight = 120f;
        float height = 40f + RowHeight * 3 + (footer != null ? 64f : 0f) + tapHeight;

        RectTransform card = UiKit.Card(parent, "RoundIntro", UiKit.Center, Vector2.zero,
            new Vector2(Width, height), Theme.Surface.WithAlpha(0.95f));
        card.localPosition = localCenter;
        // The card only informs: taps and swipes go straight through it.
        foreach (Image img in card.GetComponentsInChildren<Image>()) img.raycastTarget = false;

        group = card.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        for (int i = 0; i < 3; i++)
        {
            float y = -20f - RowHeight * i - RowHeight / 2f;
            UiKit.Icon(card, "Icon" + i, icons[i], tints[i], UiKit.TopLeft, new Vector2(48, y + 39), 78);

            TMP_Text t = UiKit.Txt(card, "Line" + i, texts[i], 44, Theme.Text, true,
                UiKit.TopLeft, new Vector2(150, y + 40), new Vector2(Width - 180, 80));
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.enableAutoSizing = true;
            t.fontSizeMin = 30;
            t.fontSizeMax = 44;
        }

        if (footer != null)
        {
            UiKit.Txt(card, "Footer", footer, 38, Theme.Yellow, true,
                UiKit.Bottom, new Vector2(0, tapHeight + 8f), new Vector2(Width - 60, 56));
        }

        Image divider = UiKit.Img(card, "Divider", art.rounded, Theme.Text.WithAlpha(0.12f));
        UiKit.Place(divider.rectTransform, UiKit.Bottom, new Vector2(0, tapHeight), new Vector2(Width - 80, 4));

        tapText = UiKit.Txt(card, "TapToStart", dpad ? "TAP TO START" : "TAP OR SWIPE TO START", 52, Theme.Mint, true,
            UiKit.Bottom, new Vector2(0, 22), new Vector2(Width - 60, 76));
        tapText.enableAutoSizing = true;
        tapText.fontSizeMin = 36;
        tapText.fontSizeMax = 52;

        card.gameObject.SetActive(false);
    }

    public void Show()
    {
        if (group == null) return;
        if (fade != null) { StopCoroutine(fade); fade = null; }
        group.alpha = 1f;
        group.gameObject.SetActive(true);
    }

    private void Update()
    {
        // Gentle pulse on the prompt while waiting.
        if (tapText != null && fade == null && group != null && group.gameObject.activeSelf)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
            tapText.alpha = Mathf.Lerp(0.55f, 1f, k);
            tapText.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.97f, 1.03f, k);
        }
    }

    public void Hide()
    {
        if (group == null) return;
        if (fade != null) { StopCoroutine(fade); fade = null; }
        group.gameObject.SetActive(false);
    }

    public void FadeOut()
    {
        if (group == null || !group.gameObject.activeSelf || fade != null) return;
        fade = StartCoroutine(FadeRoutine());
    }

    private IEnumerator FadeRoutine()
    {
        float start = group.alpha;
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(start, 0f, t / 0.35f);
            yield return null;
        }
        group.gameObject.SetActive(false);
        fade = null;
    }
}
