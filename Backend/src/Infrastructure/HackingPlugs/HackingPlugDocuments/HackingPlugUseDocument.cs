using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;

/// <summary>One use of a plug, for its history and for tracking the hacker who used it (SPEC-70).</summary>
/// <param name="Id">The identifier of the use's event.</param>
/// <param name="TrackingDifficulty">How hard the use makes it to track the hacker.</param>
/// <param name="BreachId">The network breach the challenge was played in, when there was one.</param>
public sealed record HackingPlugUseDocument(
    Guid Id,
    Guid PlugId,
    Guid ChallengeId,
    Guid CharacterId,
    HackingTarget Target,
    PlugKind Kind,
    DateTimeOffset UsedAtUtc,
    int TrackingDifficulty = 0,
    Guid? BreachId = null);
