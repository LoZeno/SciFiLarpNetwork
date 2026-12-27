namespace SciFiLarpNetwork.Backend.Domain.HackingChallenges;

/// <summary>What a challenge is played by, fixed when it starts.</summary>
public sealed record ChallengeTerms(
    long RequiredHits,
    int MaxKeystrokesPerSecond,
    int PenaltyCharacterCount,
    DateTimeOffset DeadlineUtc);
