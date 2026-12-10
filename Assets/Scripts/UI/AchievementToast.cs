using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The banner that slides down from the top when an achievement unlocks,
/// over any scene. Created on the first unlock; shows them one at a time.
/// </summary>
public class AchievementToast : MonoBehaviour
{
    private static AchievementToast instance;

    private readonly Queue<Achievements.Info> queue = new Queue<Achievements.Info>();
    private RectTransform safe;
    private Coroutine routine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        Achievements.Unlocked -= OnUnlocked;
        Achievements.Unlocked += OnUnlocked;
    }

    private static void OnUnlocked(Achievements.Info info)
    {
        if (ExtrasArt.Instance == null) return;

        if (instance == null)
        {
            RectTransform safe = UiKit.MakeCanvas("Achievement Toasts", 900, out RectTransform root, persistent: true);
            instance = root.gameObject.AddComponent<AchievementToast>();
            instance.safe = safe;
            // Never blocks taps on the screen below.
            Object.Destroy(root.GetComponent<GraphicRaycaster>());
        }

        instance.queue.Enqueue(info);
        if (instance.routine == null)
            instance.routine = instance.StartCoroutine(instance.Play());
    }

    private IEnumerator Play()
    {
        while (queue.Count > 0)
        {
            Achievements.Info a = queue.Dequeue();
            ExtrasArt art = ExtrasArt.Instance;

            RectTransform card = UiKit.Card(safe, "Toast", UiKit.Top, Vector2.zero, new Vector2(900, 190));
            card.pivot = new Vector2(0.5f, 0f); // hidden above the screen at y = 0

            Image medal = UiKit.Img(card, "Medal", art.circle, Theme.Gold);
            UiKit.Place(medal.rectTransform, UiKit.Left, new Vector2(30, 0), new Vector2(130, 130));
            UiKit.Icon(medal.transform, "Trophy", art.trophy, Theme.Ink, UiKit.Center, Vector2.zero, 80);

            TMP_Text head = UiKit.Txt(card, "Header", "ACHIEVEMENT UNLOCKED", 34, Theme.Yellow, true,
                UiKit.TopLeft, new Vector2(190, -30), new Vector2(450, 48));
            head.alignment = TextAlignmentOptions.MidlineLeft;
            TMP_Text title = UiKit.Txt(card, "Title", a.title, 52, Theme.Text, true,
                UiKit.TopLeft, new Vector2(190, -84), new Vector2(450, 70));
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.enableAutoSizing = true;
            title.fontSizeMin = 32;
            title.fontSizeMax = 52;

            UiKit.CoinAmount(card, "Reward", a.reward, 44, UiKit.Right, new Vector2(-30, 0));

            AudioManager.Play(Sfx.NewBest);
            Haptics.Vibrate(30, androidOnly: true);

            yield return Slide(card, 0f, -(190f + 30f), 0.35f);
            yield return new WaitForSecondsRealtime(2.4f);
            yield return Slide(card, card.anchoredPosition.y, 0f, 0.25f);
            Destroy(card.gameObject);
        }

        routine = null;
    }

    private static IEnumerator Slide(RectTransform rt, float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / seconds, 3f);
            rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(from, to, k));
            yield return null;
        }

        rt.anchoredPosition = new Vector2(0f, to);
    }
}
