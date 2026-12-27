using SciFiLarpNetwork.Backend.Domain.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Application.HackingChallenges;

/// <summary>All that a player may know about a challenge.</summary>
/// <param name="SecondsLeft">The rest of the time by the server's clock, rounded up; 0 once the challenge ended.</param>
/// <param name="NextKey">The number of the next key the server takes; every key before it was handled.</param>
public sealed record HackingChallenge(
    Guid ChallengeId,
    int SecondsLeft,
    long RequiredHits,
    long Hits,
    int NextKey,
    int MaxKeystrokesPerSecond,
    ChallengeOutcome Outcome);
