namespace SciFiLarpNetwork.Backend.Domain.HackingChallenges;

/// <summary>
/// Lets keys in at the cap, counted from the start of a challenge, and saves up at most <see cref="SavedUp"/> of them.
/// </summary>
public static class KeystrokeAllowance
{
    public static readonly TimeSpan SavedUp = TimeSpan.FromSeconds(10);

    /// <summary>How many keys may count now. After the end of the time no new ones are saved up.</summary>
    public static int Available(ChallengeProgress progress, ChallengeTerms terms, DateTimeOffset now)
    {
        var unspent = Counted(terms, now) - CountedFrom(progress, terms, now);
        return (int)Math.Max(0, unspent.Ticks * terms.MaxKeystrokesPerSecond / TimeSpan.TicksPerSecond);
    }

    /// <returns>The new <see cref="ChallengeProgress.KeysCountedUpTo"/> after <paramref name="keys"/> were let in.</returns>
    public static DateTimeOffset Spend(ChallengeProgress progress, ChallengeTerms terms, DateTimeOffset now, int keys) =>
        CountedFrom(progress, terms, now).AddTicks(keys * TimeSpan.TicksPerSecond / terms.MaxKeystrokesPerSecond);

    private static DateTimeOffset CountedFrom(ChallengeProgress progress, ChallengeTerms terms, DateTimeOffset now)
    {
        var oldest = Counted(terms, now) - SavedUp;
        return progress.KeysCountedUpTo > oldest ? progress.KeysCountedUpTo : oldest;
    }

    private static DateTimeOffset Counted(ChallengeTerms terms, DateTimeOffset now) =>
        now < terms.DeadlineUtc ? now : terms.DeadlineUtc;
}
