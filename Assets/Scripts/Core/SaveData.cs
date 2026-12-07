using System;
using System.Collections.Generic;
using UnityEngine;

public enum GameMode
{
    Classic,  // walls are deadly
    NoWalls   // the snake wraps around the edges
}

public enum ControlScheme
{
    Swipe,
    DPad
}

/// <summary>
/// Everything the game remembers between sessions, stored in PlayerPrefs.
/// </summary>
public static class SaveData
{
    public static event Action CoinsChanged;
    public static event Action SettingsChanged;

    private const string CoinsKey = "coins";
    private const string SkinKey = "skin_selected";
    private const string UnlockedKey = "skins_unlocked";
    private const string SoundKey = "sound";
    private const string MusicKey = "music";
    private const string VibrationKey = "vibration";
    private const string ControlsKey = "controls";
    private const string SensitivityKey = "sensitivity";
    private const string GamesPlayedKey = "games_played";
    private const string ModeKey = "mode";

    // ---------------- PROGRESS ----------------

    public static int GetBest(GameMode mode) => PlayerPrefs.GetInt("best_" + mode, 0);

    public static void SetBest(GameMode mode, int score)
    {
        PlayerPrefs.SetInt("best_" + mode, score);
        PlayerPrefs.Save();
    }

    public static int Coins
    {
        get => PlayerPrefs.GetInt(CoinsKey, 0);
        private set
        {
            PlayerPrefs.SetInt(CoinsKey, Mathf.Max(0, value));
            PlayerPrefs.Save();
            CoinsChanged?.Invoke();
        }
    }

    public static void AddCoins(int amount) => Coins += amount;

    public static bool TrySpend(int amount)
    {
        if (Coins < amount) return false;
        Coins -= amount;
        return true;
    }

    public static int GamesPlayed
    {
        get => PlayerPrefs.GetInt(GamesPlayedKey, 0);
        set => PlayerPrefs.SetInt(GamesPlayedKey, value);
    }

    public static GameMode LastMode
    {
        get => (GameMode)PlayerPrefs.GetInt(ModeKey, 0);
        set => PlayerPrefs.SetInt(ModeKey, (int)value);
    }

    // ---------------- SKINS ----------------

    public static string SelectedSkin
    {
        get => PlayerPrefs.GetString(SkinKey, "");
        set
        {
            PlayerPrefs.SetString(SkinKey, value);
            PlayerPrefs.Save();
        }
    }

    public static bool IsUnlocked(SkinData skin)
    {
        if (skin.price <= 0) return true;
        return ReadUnlocked().Contains(skin.id);
    }

    public static void Unlock(SkinData skin)
    {
        HashSet<string> set = ReadUnlocked();
        if (set.Add(skin.id))
        {
            PlayerPrefs.SetString(UnlockedKey, string.Join(",", set));
            PlayerPrefs.Save();
        }
    }

    private static HashSet<string> ReadUnlocked()
    {
        string raw = PlayerPrefs.GetString(UnlockedKey, "");
        return new HashSet<string>(raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
    }

    // ---------------- SETTINGS ----------------

    public static bool Sound
    {
        get => PlayerPrefs.GetInt(SoundKey, 1) == 1;
        set => SetSetting(SoundKey, value ? 1 : 0);
    }

    public static bool Music
    {
        get => PlayerPrefs.GetInt(MusicKey, 1) == 1;
        set => SetSetting(MusicKey, value ? 1 : 0);
    }

    public static bool Vibration
    {
        get => PlayerPrefs.GetInt(VibrationKey, 1) == 1;
        set => SetSetting(VibrationKey, value ? 1 : 0);
    }

    public static ControlScheme Controls
    {
        get => (ControlScheme)PlayerPrefs.GetInt(ControlsKey, 0);
        set => SetSetting(ControlsKey, (int)value);
    }

    /// <summary>0 = low, 1 = medium, 2 = high.</summary>
    public static int Sensitivity
    {
        get => PlayerPrefs.GetInt(SensitivityKey, 1);
        set => SetSetting(SensitivityKey, Mathf.Clamp(value, 0, 2));
    }

    private static void SetSetting(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
        SettingsChanged?.Invoke();
    }
}

/// <summary>Carries the chosen mode from the menu into the game scene.</summary>
public static class GameSession
{
    private static bool modeSet;
    private static GameMode mode;

    public static GameMode Mode
    {
        get => modeSet ? mode : SaveData.LastMode;
        set
        {
            mode = value;
            modeSet = true;
            SaveData.LastMode = value;
        }
    }
}
