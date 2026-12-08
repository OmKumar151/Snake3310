using System;

/// <summary>
/// 7-day login reward. One claim per calendar day (the phone's local date);
/// each day in a row pays more, day 7 pays the most, then the run starts again.
/// Missing a day starts the run again from day 1.
/// </summary>
public static class DailyReward
{
    public const int Days = 7;

    /// <summary>Coins paid on day 1..7 of a run.</summary>
    public static readonly int[] Coins = { 25, 40, 60, 80, 100, 150, 300 };

    public static event Action Claimed;

    private static readonly DateTime Epoch = new DateTime(2000, 1, 1);

    private static int Today => (int)(DateTime.Now.Date - Epoch).TotalDays;

    /// <summary>True once per day until the reward is claimed.</summary>
    // "Greater than" (not "not equal"), so turning the phone's clock back
    // cannot be used to claim again.
    public static bool CanClaim => Today > SaveData.DailyLastDay;

    /// <summary>Index (0-6) of the day the next claim pays out.</summary>
    public static int NextIndex
    {
        get
        {
            int last = SaveData.DailyLastDay;
            if (last == 0 || Today - last > 1) return 0;  // first claim or missed a day
            return SaveData.DailyStreak % Days;
        }
    }

    /// <summary>
    /// How many tiles of the current run show as collected. When a claim is
    /// waiting this is the days before it; otherwise the days claimed so far.
    /// </summary>
    public static int CollectedCount
    {
        get
        {
            if (CanClaim) return NextIndex;
            return Math.Min(SaveData.DailyStreak, Days);
        }
    }

    /// <summary>Pays today's reward. Returns the coins given, or 0 if already claimed.</summary>
    public static int Claim()
    {
        if (!CanClaim) return 0;

        int index = NextIndex;
        int amount = Coins[index];
        SaveData.DailyStreak = index + 1;
        SaveData.DailyLastDay = Today;
        SaveData.AddCoins(amount);
        Claimed?.Invoke();
        return amount;
    }

    /// <summary>Time left until tomorrow's reward unlocks (local midnight).</summary>
    public static TimeSpan TimeUntilNext => DateTime.Now.Date.AddDays(1) - DateTime.Now;
}
