using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Achievements: goals that pay coins once when reached. Progress comes from
/// lifetime stats saved here (foods eaten, longest snake...) and from other
/// saved progress (levels, skins, daily reward). Everything travels with the
/// cloud save.
///
/// The game reports a finished round with <see cref="RecordRound"/>; any
/// other change (a purchase, a daily claim) just calls <see cref="Check"/>.
/// </summary>
public static class Achievements
{
    public class Info
    {
        public string id, title, description;
        public int target, reward;
        public Func<int> value;
    }

    // Lifetime stats
    private const string Foods = "foods";
    private const string Golden = "golden";
    private const string PowerUps = "powerups";
    private const string BestLength = "best_length";
    private const string BestScore = "best_score";
    private const string ThemesBought = "themes_bought";

    private const string AchPrefix = "ach_";
    private const string StatPrefix = "stat_";

    public static readonly Info[] All =
    {
        A("first_bite", "First Bite", "Eat your first food", 1, 20, () => Stat(Foods)),
        A("hungry", "Hungry Noodle", "Eat 250 foods", 250, 100, () => Stat(Foods)),
        A("long_25", "Long Noodle", "Grow to 25 long in one round", 25, 50, () => Stat(BestLength)),
        A("long_60", "Endless Noodle", "Grow to 60 long in one round", 60, 200, () => Stat(BestLength)),
        A("score_50", "High Scorer", "Score 50 in one round", 50, 60, () => Stat(BestScore)),
        A("score_150", "Score Legend", "Score 150 in one round", 150, 250, () => Stat(BestScore)),
        A("golden_10", "Gold Rush", "Eat 10 golden apples", 10, 75, () => Stat(Golden)),
        A("power_25", "Power Hungry", "Collect 25 power-ups", 25, 75, () => Stat(PowerUps)),
        A("games_50", "Night Owl", "Play 50 rounds", 50, 100, () => SaveData.GamesPlayed),
        A("maze_1", "Maze Runner", "Clear your first level", 1, 25, () => Levels.ClearedCount),
        A("maze_all", "Maze Master", "Clear all " + Levels.Count + " levels", Levels.Count, 300, () => Levels.ClearedCount),
        A("stars_all", "Superstar", "Earn all " + Levels.MaxStars + " level stars", Levels.MaxStars, 500, () => Levels.TotalStars),
        A("daily_7", "Devoted", "Claim the daily reward 7 days in a row", 7, 100, () => SaveData.DailyStreak),
        A("decorator", "Interior Designer", "Buy a board theme", 1, 50, () => Stat(ThemesBought)),
        A("collector", "Collector", "Own 5 snake skins", 5, 100, OwnedSkins),
    };

    /// <summary>Raised once when an achievement unlocks (its coins are already paid).</summary>
    public static event Action<Info> Unlocked;

    /// <summary>Cloud-saved keys used by achievements.</summary>
    public static IEnumerable<string> SaveKeys
    {
        get
        {
            foreach (Info a in All) yield return AchPrefix + a.id;
            foreach (string s in new[] { Foods, Golden, PowerUps, BestLength, BestScore, ThemesBought })
                yield return StatPrefix + s;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        DailyReward.Claimed -= Check;
        DailyReward.Claimed += Check;
    }

    public static bool Has(Info a) => PlayerPrefs.GetInt(AchPrefix + a.id, 0) == 1;

    public static int UnlockedCount
    {
        get
        {
            int n = 0;
            foreach (Info a in All) if (Has(a)) n++;
            return n;
        }
    }

    /// <summary>Progress toward the target, capped at it.</summary>
    public static int Progress(Info a) => Mathf.Clamp(a.value(), 0, a.target);

    // ---------------- REPORTS ----------------

    /// <summary>A round ended: add its numbers to the lifetime stats.</summary>
    public static void RecordRound(int foods, int golden, int powerUps, int length, int score)
    {
        AddStat(Foods, foods);
        AddStat(Golden, golden);
        AddStat(PowerUps, powerUps);
        MaxStat(BestLength, length);
        MaxStat(BestScore, score);
        Check();
    }

    public static void RecordThemeBought()
    {
        AddStat(ThemesBought, 1);
        Check();
    }

    private static bool checking;

    /// <summary>Unlocks (and pays) every achievement whose target is reached.</summary>
    public static void Check()
    {
        if (checking) return;
        checking = true;
        try
        {
            foreach (Info a in All)
            {
                if (Has(a) || a.value() < a.target) continue;

                SaveData.SetSyncedInt(AchPrefix + a.id, 1);
                SaveData.AddCoins(a.reward);
                Unlocked?.Invoke(a);
            }
        }
        finally
        {
            checking = false;
        }
    }

    // ---------------- HELPERS ----------------

    private static Info A(string id, string title, string description, int target, int reward, Func<int> value) =>
        new Info { id = id, title = title, description = description, target = target, reward = reward, value = value };

    private static int Stat(string name) => PlayerPrefs.GetInt(StatPrefix + name, 0);

    private static void AddStat(string name, int amount)
    {
        if (amount <= 0) return;
        long total = (long)Stat(name) + amount;
        SaveData.SetSyncedInt(StatPrefix + name, (int)Math.Min(total, int.MaxValue));
    }

    private static void MaxStat(string name, int value)
    {
        if (value > Stat(name)) SaveData.SetSyncedInt(StatPrefix + name, value);
    }

    private static int OwnedSkins()
    {
        GameConfig config = GameConfig.Instance;
        if (config == null) return 0;

        int n = 0;
        foreach (SkinData s in config.skins) if (SaveData.IsUnlocked(s)) n++;
        return n;
    }
}
