using UnityEngine;

/// <summary>The settings popup: audio, vibration and controls.</summary>
public class SettingsUI : MonoBehaviour
{
    public SwitchToggle soundSwitch;
    public SwitchToggle musicSwitch;
    public SwitchToggle vibrationSwitch;
    public SegmentedControl controls;
    public SegmentedControl sensitivity;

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

        Refresh(true);
    }

    private void OnEnable() => Refresh(true);

    private void Refresh(bool instant)
    {
        if (soundSwitch == null) return;

        soundSwitch.Set(SaveData.Sound, instant: instant);
        musicSwitch.Set(SaveData.Music, instant: instant);
        vibrationSwitch.Set(SaveData.Vibration, instant: instant);
        controls.Select((int)SaveData.Controls);
        sensitivity.Select(SaveData.Sensitivity);
    }
}
