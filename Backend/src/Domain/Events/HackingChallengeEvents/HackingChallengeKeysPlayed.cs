using SciFiLarpNetwork.Backend.Domain.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;

/// <summary>One group of keys that counted. Throttled keys are not in it.</summary>
/// <param name="Progress">Where the challenge stands after the last key, with the characters for the next one.</param>
public sealed record HackingChallengeKeysPlayed(
    Guid ChallengeId,
    Guid CharacterId,
    int FirstKey,
    int LastKey,
    ChallengeProgress Progress,
    DateTimeOffset OccurredAtUtc);
