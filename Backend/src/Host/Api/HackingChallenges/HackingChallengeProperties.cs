using SciFiLarpNetwork.Backend.Domain.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

/// <param name="SecondsLeft">The rest of the time by the server's clock; 0 once the challenge ended.</param>
/// <param name="NextKey">The number of the next key; keys from this number on must be sent again.</param>
public sealed record HackingChallengeProperties(
    Guid ChallengeId,
    int SecondsLeft,
    long RequiredHits,
    long Hits,
    int NextKey,
    int MaxKeystrokesPerSecond,
    ChallengeOutcome Outcome);
