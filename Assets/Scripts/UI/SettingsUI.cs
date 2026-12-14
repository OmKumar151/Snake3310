using TMPro;
using UnityEngine;

/// <summary>The settings popup: audio, vibration and controls.</summary>
public class SettingsUI : MonoBehaviour
{
    public SwitchToggle soundSwitch;
    public SwitchToggle musicSwitch;
    public SwitchToggle vibrationSwitch;
    public SegmentedControl controls;
    public SegmentedControl sensitivity;
    [Tooltip("Relaxed / Normal / Fast. Empty: added at runtime as a copy of the Swipe Feel row.")]
    public SegmentedControl speed;

    private void Awake()
    {
        if (speed == null && sensitivity != null) speed = AddSpeedRow();
    }

    /// <summary>
    /// Adds a GAME SPEED row below the last one, copied from the Swipe Feel
    /// row so it looks the same, and makes the card taller to fit it.
    /// </summary>
    private SegmentedControl AddSpeedRow()
    {
        var sensRow = (RectTransform)sensitivity.transform.parent;
        var controlsRow = controls != null ? (RectTransform)controls.transform.parent : null;
        float step = controlsRow != null ? controlsRow.anchoredPosition.y - sensRow.anchoredPosition.y : 150f;
        if (step <= 0f) step = 150f;

        RectTransform row = Instantiate(sensRow, sensRow.parent);
        row.name = "SpeedRow";
        row.anchoredPosition = sensRow.anchoredPosition - new Vector2(0f, step);

        Transform label = row.Find("Label");
        if (label != null) label.GetComponent<TMP_Text>().text = "Speed";

        var seg = row.GetComponentInChildren<SegmentedControl>();
        seg.name = "Speed";

        // "Speed" is short, so the buttons take the freed space: RELAXED and
        // NORMAL are longer than LOW / MED / HIGH.
        var segRt = (RectTransform)seg.transform;
        int n = seg.options.Length;
        float gap = 10f;
        float oldW = n > 0 ? ((RectTransform)seg.options[0].transform).sizeDelta.x : 0f;
        float newSegW = Mathf.Max(segRt.sizeDelta.x, row.rect.width - 230f);
        float w = (newSegW - gap * (n - 1)) / Mathf.Max(1, n);
        segRt.sizeDelta = new Vector2(newSegW, segRt.sizeDelta.y);

        // First button's position for its new width (keeps its left edge).
        float x0 = 0f;
        if (n > 0)
        {
            var first = (RectTransform)seg.options[0].transform;
            x0 = first.anchoredPosition.x + (w - oldW) * first.pivot.x;
        }

        float fontSize = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var b = (RectTransform)seg.options[i].transform;
            b.sizeDelta = new Vector2(w, b.sizeDelta.y);
            b.anchoredPosition = new Vector2(x0 + i * (w + gap), b.anchoredPosition.y);

            TMP_Text t = seg.options[i].GetComponentInChildren<TMP_Text>();
            if (i < SnakeSpeed.All.Length) t.text = SnakeSpeed.All[i].name;
            t.enableAutoSizing = false;
            float pw = t.GetPreferredValues(t.text, float.PositiveInfinity, float.PositiveInfinity).x;
            float fitSize = pw > 0f ? t.fontSize * (w - 28f) / pw : t.fontSize;
            fontSize = Mathf.Min(fontSize, t.fontSize, fitSize);
        }
        // One size for all three, so the row reads evenly.
        for (int i = 0; i < n; i++)
            seg.options[i].GetComponentInChildren<TMP_Text>().fontSize = fontSize;

        // Taller card (and its fit holder) for the new row.
        var card = (RectTransform)transform;
        card.sizeDelta += new Vector2(0f, step);
        if (card.parent is RectTransform fit && fit.GetComponent<FitInParent>() != null)
            fit.sizeDelta += new Vector2(0f, step);

        return seg;
    }

    private void Start()
    {
        soundSwitch.Changed += v => SaveData.Sound = v;
        musicSwitch.Changed += v => SaveData.Music = v;
        vibrationSwitch.Changed += v =>
        {
            SaveData.Vibration = v;
            if (v) Haptics.Vibrate(40);
        };
        controls.Changed += i => SaveData.Controls = (ControlScheme)i;
        sensitivity.Changed += i => SaveData.Sensitivity = i;
        if (speed != null) speed.Changed += i => SaveData.GameSpeed = i;

        Refresh(true);
    }

    private void OnEnable()
    {
        Refresh(true);
        if (!hasAdPrivacy && Ads.PrivacyOptionsRequired) AddAdPrivacyButton();
    }

    private bool hasAdPrivacy;

    // Where the law requires it (UK, EU...), players can change their ad consent here.
    private void AddAdPrivacyButton()
    {
        hasAdPrivacy = true;
        const float height = 120f;

        var card = (RectTransform)transform;
        card.sizeDelta += new Vector2(0f, height);
        if (card.parent is RectTransform fit && fit.GetComponent<FitInParent>() != null)
            fit.sizeDelta += new Vector2(0f, height);

        UiKit.PillButton(card, "AdPrivacyButton", "AD PRIVACY", null, Theme.SurfaceLight, Theme.Text,
            UiKit.Bottom, new Vector2(0f, 40f), new Vector2(460f, 90f), 38).onClick.AddListener(Ads.ShowPrivacyOptions);
    }

    private void Refresh(bool instant)
    {
        if (soundSwitch == null) return;

        soundSwitch.Set(SaveData.Sound, instant: instant);
        musicSwitch.Set(SaveData.Music, instant: instant);
        vibrationSwitch.Set(SaveData.Vibration, instant: instant);
        controls.Select((int)SaveData.Controls);
        sensitivity.Select(SaveData.Sensitivity);
        if (speed != null) speed.Select(SaveData.GameSpeed);
    }
}
