using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;

/// <summary>The one end of a challenge.</summary>
/// <param name="Facts">What the hacking log shows about the challenge, so its entry needs no other event.</param>
/// <param name="Failure">Set only when <paramref name="Outcome"/> is <see cref="ChallengeOutcome.Failed"/>.</param>
/// <param name="CooldownUntilUtc">When the character may try the target again, after a failure with a cooldown.</param>
/// <param name="OccurredAtUtc">
/// When the challenge ended. For one that ran out of time it is the end of the time, also when the server noticed later.
/// </param>
public sealed record HackingChallengeEnded(
    Guid ChallengeId,
    Guid CharacterId,
    HackingTarget Target,
    Guid TargetId,
    ChallengeFacts Facts,
    ChallengeOutcome Outcome,
    ChallengeFailure? Failure,
    DateTimeOffset? CooldownUntilUtc,
    DateTimeOffset OccurredAtUtc);
