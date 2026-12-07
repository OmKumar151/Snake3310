using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>An on/off pill switch with a sliding knob.</summary>
public class SwitchToggle : MonoBehaviour
{
    public Image track;
    public RectTransform knob;
    public Color onColor = Theme.Mint;
    public Color offColor = Theme.SurfaceLight;

    public event Action<bool> Changed;

    public bool IsOn { get; private set; }

    private float knobPos; // 0 = off, 1 = on

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(() => Set(!IsOn, notify: true));
    }

    public void Set(bool on, bool notify = false, bool instant = false)
    {
        IsOn = on;
        if (instant) knobPos = on ? 1f : 0f;
        if (notify) Changed?.Invoke(on);
        Apply();
    }

    private void Update()
    {
        float target = IsOn ? 1f : 0f;
        if (Mathf.Approximately(knobPos, target)) return;

        knobPos = Mathf.MoveTowards(knobPos, target, Time.unscaledDeltaTime * 8f);
        Apply();
    }

    private void Apply()
    {
        if (track != null) track.color = Color.Lerp(offColor, onColor, knobPos);

        if (knob != null)
        {
            var parent = (RectTransform)knob.parent;
            float travel = (parent.rect.width - knob.rect.width) * 0.5f - 8f;
            knob.anchoredPosition = new Vector2(Mathf.Lerp(-travel, travel, knobPos), 0f);
        }
    }
}
