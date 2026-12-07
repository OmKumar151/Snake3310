using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A round icon button bound to one on/off setting (sound, music, vibration).</summary>
public class SettingIconToggle : MonoBehaviour
{
    public enum Setting { Sound, Music, Vibration }

    public Setting setting;
    public Image icon;
    public Sprite onSprite;
    public Sprite offSprite;
    public Image background;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Toggle);
    }

    private void OnEnable()
    {
        SaveData.SettingsChanged += Refresh;
        Refresh();
    }

    private void OnDisable() => SaveData.SettingsChanged -= Refresh;

    private bool Value
    {
        get
        {
            switch (setting)
            {
                case Setting.Sound: return SaveData.Sound;
                case Setting.Music: return SaveData.Music;
                default: return SaveData.Vibration;
            }
        }
        set
        {
            switch (setting)
            {
                case Setting.Sound: SaveData.Sound = value; break;
                case Setting.Music: SaveData.Music = value; break;
                default: SaveData.Vibration = value; break;
            }
        }
    }

    private void Toggle()
    {
        Value = !Value;
        if (setting == Setting.Vibration && Value) Haptics.Vibrate(40);
    }

    private void Refresh()
    {
        bool on = Value;
        if (icon != null)
        {
            if (offSprite != null) icon.sprite = on ? onSprite : offSprite;
            icon.color = on ? Theme.Text : Theme.TextDim.WithAlpha(0.6f);
        }

        if (background != null)
            background.color = on ? Theme.SurfaceLight : Theme.Surface;
    }
}
