using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The daily reward popup: seven day tiles (collected, today, still to come)
/// and a claim button that turns into a countdown once today's coins are taken.
/// </summary>
public class DailyRewardUI : MonoBehaviour
{
    [Serializable]
    public class DayTile
    {
        public RectTransform root;
        public Image background;
        public TMP_Text dayText;
        public TMP_Text amountText;
        [Tooltip("Shown once the day is collected.")]
        public GameObject check;
    }

    public DayTile[] tiles = new DayTile[0];
    public Button claimButton;
    public TMP_Text claimText;
    public TMP_Text subtitleText;

    [Header("Colours")]
    public Color futureColor = Theme.SurfaceLight;
    public Color todayColor = Theme.Yellow;
    public Color collectedColor = Theme.Surface;

    private Coroutine pop;

    private void Awake()
    {
        claimButton.onClick.AddListener(Claim);
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void Update()
    {
        if (!claimButton.interactable)
        {
            // Already claimed: count down, and unlock if midnight passes while open.
            if (DailyReward.CanClaim) Refresh();
            else claimText.text = "NEXT IN " + Format(DailyReward.TimeUntilNext);
            return;
        }

        // Gently pulse today's tile so it is obvious what the button pays.
        int i = DailyReward.NextIndex;
        if (pop == null && i < tiles.Length && tiles[i].root != null)
        {
            float s = 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 5f);
            tiles[i].root.localScale = new Vector3(s, s, 1f);
        }
    }

    public void Refresh()
    {
        bool canClaim = DailyReward.CanClaim;
        int next = DailyReward.NextIndex;
        int collected = DailyReward.CollectedCount;

        for (int i = 0; i < tiles.Length; i++)
        {
            DayTile t = tiles[i];
            bool isCollected = i < collected;
            bool isToday = canClaim && i == next;

            Color bg = isCollected ? collectedColor : isToday ? todayColor : futureColor;
            Color text = isToday ? Theme.Ink : isCollected ? Theme.TextDim : Theme.Text;

            if (t.background != null) t.background.color = bg;
            if (t.dayText != null)
            {
                t.dayText.text = "DAY " + (i + 1);
                t.dayText.color = text;
            }
            if (t.amountText != null)
            {
                t.amountText.text = DailyReward.Coins[Mathf.Min(i, DailyReward.Coins.Length - 1)].ToString();
                t.amountText.color = isToday ? Theme.Ink : isCollected ? Theme.TextDim : Theme.Yellow;
            }
            if (t.check != null) t.check.SetActive(isCollected);
            if (t.root != null) t.root.localScale = Vector3.one;
        }

        claimButton.interactable = canClaim;
        claimButton.image.color = canClaim ? Theme.Mint : Theme.SurfaceLight;
        claimText.color = canClaim ? Theme.Ink : Theme.TextDim;
        claimText.text = canClaim
            ? "CLAIM " + DailyReward.Coins[next]
            : "NEXT IN " + Format(DailyReward.TimeUntilNext);

        if (subtitleText != null)
            subtitleText.text = canClaim
                ? "Come back every day for bigger rewards!"
                : collected >= DailyReward.Days
                    ? "Week complete! A new week starts tomorrow."
                    : "Come back tomorrow for day " + (collected + 1) + ".";
    }

    private void Claim()
    {
        int index = DailyReward.NextIndex;
        int amount = DailyReward.Claim();
        if (amount <= 0) return;

        AudioManager.Play(Sfx.Coin);
        Haptics.Vibrate(40, androidOnly: true);
        Refresh();

        if (index < tiles.Length && tiles[index].root != null)
        {
            if (pop != null) StopCoroutine(pop);
            pop = StartCoroutine(Pop(tiles[index].root));
        }
    }

    private IEnumerator Pop(RectTransform rt)
    {
        const float duration = 0.35f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            float s = 1f + 0.25f * Mathf.Sin(k * Mathf.PI) * (1f - k);
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
        pop = null;
    }

    private static string Format(TimeSpan span)
    {
        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours}h {span.Minutes:00}m"
            : $"{span.Minutes}m {span.Seconds:00}s";
    }
}
