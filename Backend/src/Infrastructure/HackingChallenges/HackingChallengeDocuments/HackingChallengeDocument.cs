using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges.HackingChallengeDocuments;

/// <summary>A character's latest challenge, with the character's cooldowns; starting another challenge replaces it.</summary>
/// <param name="Cooldowns">The cooldowns that were not over when the latest one began.</param>
/// <param name="RecentStarts">When the character's latest challenges started, oldest first, for the limit of starts.</param>
/// <param name="CooldownId">What a failure makes the character wait for, when that is not the target alone.</param>
public sealed record HackingChallengeDocument(
    Guid Id,
    Guid ChallengeId,
    Guid CharacterId,
    Guid CharacterSessionId,
    HackingTarget Target,
    Guid TargetId,
    ChallengeFacts Facts,
    int Bonus,
    int Difficulty,
    HackingSettings Settings,
    ChallengeTerms Terms,
    ChallengeProgress Progress,
    ChallengeOutcome Outcome,
    IReadOnlyList<TargetCooldown> Cooldowns,
    IReadOnlyList<DateTimeOffset> RecentStarts,
    Guid? CooldownId = null)
{
    /// <summary>The part of <see cref="Bonus"/> that a bridge added (SPEC-50).</summary>
    public int RemoteBonus { get; init; }
}
