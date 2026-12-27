namespace SciFiLarpNetwork.Backend.Domain.HackingChallenges;

/// <param name="NextKey">The number of the next key; the first one is 1.</param>
/// <param name="KeysCountedUpTo">
/// The moment up to which the time was already spent on keys. The time from here on lets new keys in.
/// </param>
public sealed record ChallengeProgress(
    int NextKey,
    long Hits,
    ChallengeCharacters Characters,
    DateTimeOffset KeysCountedUpTo)
{
    public static ChallengeProgress Start(ChallengeCharacters characters, DateTimeOffset startedAtUtc) =>
        new(1, 0, characters, startedAtUtc);
}
