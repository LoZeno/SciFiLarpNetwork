namespace SciFiLarpNetwork.Backend.Domain.BreachAlerts;

/// <summary>When defenders get a roll to notice a simulated breach, and how likely one succeeds (SPEC-70).</summary>
public static class AlertChance
{
    /// <returns>The chance of one roll in percent, from 0 to 100.</returns>
    public static int Percent(int chancePerLevel, int cybersecurityLevel) =>
        (int)Math.Min(100, (long)chancePerLevel * cybersecurityLevel);

    /// <returns>How many full intervals a total passes when it grows from <paramref name="before"/> to
    /// <paramref name="after"/>.</returns>
    public static int IntervalsPassed(TimeSpan before, TimeSpan after, int intervalMinutes)
    {
        var interval = TimeSpan.FromMinutes(intervalMinutes).Ticks;
        return (int)((after.Ticks / interval) - (before.Ticks / interval));
    }
}
