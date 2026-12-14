using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum GameMode
{
    Classic,  // walls are deadly
    NoWalls,  // the snake wraps around the edges
    Levels    // maze levels with a food goal (see Levels)
}

public enum ControlScheme
{
    Swipe,
    DPad
}

/// <summary>
/// Everything the game remembers between sessions, stored in PlayerPrefs.
/// Every write goes through here, so it can be copied to and from the
/// Google Play Games cloud save as one block (Export / Import).
/// </summary>
public static class SaveData
{
    public static event Action CoinsChanged;
    public static event Action SettingsChanged;
    /// <summary>Anything saved changed (used to upload the cloud save).</summary>
    public static event Action Changed;
    public static event Action AvatarChanged;

    /// <summary>Avatar id meaning "use the Google Play profile picture".</summary>
    public const string GoogleAvatar = "google";

    private const string CoinsKey = "coins";
    private const string SkinKey = "skin_selected";
    private const string UnlockedKey = "skins_unlocked";
    private const string SoundKey = "sound";
    private const string MusicKey = "music";
    private const string VibrationKey = "vibration";
    private const string ControlsKey = "controls";
    private const string SensitivityKey = "sensitivity";
    private const string GameSpeedKey = "game_speed";
    private const string GamesPlayedKey = "games_played";
    private const string ModeKey = "mode";
    private const string AvatarKey = "profile_avatar";
    private const string NameKey = "profile_name";
    private const string ModifiedKey = "save_modified";
    private const string DailyStreakKey = "daily_streak";
    private const string DailyLastKey = "daily_last_day";

    // ---------------- PROGRESS ----------------

    public static int GetBest(GameMode mode) => PlayerPrefs.GetInt("best_" + mode, 0);

    public static void SetBest(GameMode mode, int score)
    {
        PlayerPrefs.SetInt("best_" + mode, score);
        Touch();
        PlayerPrefs.Save();
    }

    public static int Coins
    {
        get => PlayerPrefs.GetInt(CoinsKey, 0);
        private set
        {
            PlayerPrefs.SetInt(CoinsKey, Mathf.Max(0, value));
            Touch();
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
        set { PlayerPrefs.SetInt(GamesPlayedKey, value); Touch(); }
    }

    public static GameMode LastMode
    {
        get => (GameMode)PlayerPrefs.GetInt(ModeKey, 0);
        set { PlayerPrefs.SetInt(ModeKey, (int)value); Touch(); }
    }

    // ---------------- DAILY REWARD ----------------

    /// <summary>Days claimed in the current 7-day run (0-7). See <see cref="DailyReward"/>.</summary>
    public static int DailyStreak
    {
        get => PlayerPrefs.GetInt(DailyStreakKey, 0);
        set { PlayerPrefs.SetInt(DailyStreakKey, value); Touch(); PlayerPrefs.Save(); }
    }

    /// <summary>Local day number of the last claim; 0 = never claimed.</summary>
    public static int DailyLastDay
    {
        get => PlayerPrefs.GetInt(DailyLastKey, 0);
        set { PlayerPrefs.SetInt(DailyLastKey, value); Touch(); PlayerPrefs.Save(); }
    }

    // ---------------- SKINS ----------------

    public static string SelectedSkin
    {
        get => PlayerPrefs.GetString(SkinKey, "");
        set
        {
            PlayerPrefs.SetString(SkinKey, value);
            Touch();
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
            Touch();
            PlayerPrefs.Save();
        }
    }

    private static HashSet<string> ReadUnlocked()
    {
        string raw = PlayerPrefs.GetString(UnlockedKey, "");
        return new HashSet<string>(raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
    }

    // ---------------- OTHER SYNCED VALUES ----------------

    /// <summary>Saves an int that is copied to the cloud (levels, achievements).</summary>
    public static void SetSyncedInt(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        Touch();
        PlayerPrefs.Save();
    }

    /// <summary>Saves a string that is copied to the cloud (board themes).</summary>
    public static void SetSyncedString(string key, string value)
    {
        PlayerPrefs.SetString(key, value ?? "");
        Touch();
        PlayerPrefs.Save();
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

    /// <summary>Snake speed: 0 = relaxed (the default), 1 = normal, 2 = fast. See <see cref="SnakeSpeed"/>.</summary>
    public static int GameSpeed
    {
        get => PlayerPrefs.GetInt(GameSpeedKey, 0);
        set => SetSetting(GameSpeedKey, Mathf.Clamp(value, 0, 2));
    }

    private static void SetSetting(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        Touch();
        PlayerPrefs.Save();
        SettingsChanged?.Invoke();
    }

    // ---------------- PROFILE ----------------

    /// <summary>
    /// The chosen avatar: a skin id (that skin's snake head) or GoogleAvatar.
    /// Empty = follow the equipped skin.
    /// </summary>
    public static string Avatar
    {
        get => PlayerPrefs.GetString(AvatarKey, "");
        set
        {
            if (value == Avatar) return;
            PlayerPrefs.SetString(AvatarKey, value ?? "");
            Touch();
            PlayerPrefs.Save();
            AvatarChanged?.Invoke();
        }
    }

    public const int MaxNameLength = 16;

    /// <summary>
    /// The name the player typed in their profile; empty = use the Google Play
    /// name. Kept on this phone only: it is not in the cloud save's keys below
    /// and never sent anywhere, which the privacy policy promises.
    /// </summary>
    public static string ProfileName
    {
        get => PlayerPrefs.GetString(NameKey, "");
        set
        {
            string name = (value ?? "").Trim();
            if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength).TrimEnd();
            PlayerPrefs.SetString(NameKey, name);
            PlayerPrefs.Save();
        }
    }

    // ---------------- CLOUD SAVE ----------------

    // Saved keys copied to the cloud. Never includes anything only about
    // this phone (e.g. whether it has synced before).
    private static readonly string[] BaseIntKeys =
    {
        CoinsKey, SoundKey, MusicKey, VibrationKey, ControlsKey, SensitivityKey, GameSpeedKey,
        GamesPlayedKey, ModeKey, DailyStreakKey, DailyLastKey, "best_" + GameMode.Classic, "best_" + GameMode.NoWalls
    };

    private static readonly string[] BaseStringKeys = { SkinKey, UnlockedKey, AvatarKey };

    private static string[] intKeys, stringKeys;

    // Plus the level stars, achievements and board themes.
    private static string[] IntKeys => intKeys ?? (intKeys =
        new List<string>(BaseIntKeys).Concat(Levels.SaveKeys).Concat(Achievements.SaveKeys).ToArray());

    private static string[] StringKeys => stringKeys ?? (stringKeys =
        new List<string>(BaseStringKeys).Concat(BoardThemes.SaveKeys).ToArray());

    [Serializable]
    private class CloudData
    {
        public long modified;
        public string[] intKeys;
        public int[] intValues;
        public string[] stringKeys;
        public string[] stringValues;
    }

    /// <summary>When anything was last saved on this phone (UTC ticks).</summary>
    public static long LastModified =>
        long.TryParse(PlayerPrefs.GetString(ModifiedKey, "0"), out long v) ? v : 0;

    private static void Touch()
    {
        PlayerPrefs.SetString(ModifiedKey, DateTime.UtcNow.Ticks.ToString());
        Changed?.Invoke();
    }

    /// <summary>All saved progress and settings as JSON.</summary>
    public static string Export()
    {
        var data = new CloudData
        {
            modified = LastModified,
            intKeys = IntKeys,
            intValues = new int[IntKeys.Length],
            stringKeys = StringKeys,
            stringValues = new string[StringKeys.Length]
        };

        for (int i = 0; i < IntKeys.Length; i++)
            data.intValues[i] = PlayerPrefs.GetInt(IntKeys[i], DefaultInt(IntKeys[i]));
        for (int i = 0; i < StringKeys.Length; i++)
            data.stringValues[i] = PlayerPrefs.GetString(StringKeys[i], "");

        return JsonUtility.ToJson(data);
    }

    /// <summary>When an exported save was made (UTC ticks); 0 if unreadable.</summary>
    public static long GetExportModified(string json)
    {
        CloudData data = Parse(json);
        return data != null ? data.modified : 0;
    }

    /// <summary>Replaces everything saved here with an exported save.</summary>
    public static bool Import(string json)
    {
        CloudData data = Parse(json);
        if (data == null || data.intKeys == null || data.intValues == null) return false;

        for (int i = 0; i < data.intKeys.Length && i < data.intValues.Length; i++)
            if (Array.IndexOf(IntKeys, data.intKeys[i]) >= 0)
                PlayerPrefs.SetInt(data.intKeys[i], data.intValues[i]);

        if (data.stringKeys != null && data.stringValues != null)
            for (int i = 0; i < data.stringKeys.Length && i < data.stringValues.Length; i++)
                if (Array.IndexOf(StringKeys, data.stringKeys[i]) >= 0)
                    PlayerPrefs.SetString(data.stringKeys[i], data.stringValues[i] ?? "");

        PlayerPrefs.SetString(ModifiedKey, data.modified.ToString());
        PlayerPrefs.Save();

        CoinsChanged?.Invoke();
        SettingsChanged?.Invoke();
        AvatarChanged?.Invoke();
        return true;
    }

    private static CloudData Parse(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonUtility.FromJson<CloudData>(json); }
        catch (Exception) { return null; }
    }

    // Matches the defaults used by the getters above.
    private static int DefaultInt(string key) =>
        key == SoundKey || key == MusicKey || key == VibrationKey ? 1 :
        key == SensitivityKey ? 1 : 0;
}

/// <summary>Carries the chosen mode (and level) from the menu into the game scene.</summary>
public static class GameSession
{
    /// <summary>Level index played in Levels mode.</summary>
    public static int Level { get; set; }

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
