using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;

/// <summary>One use of a plug, for its history.</summary>
/// <param name="Id">The identifier of the use's event.</param>
public sealed record HackingPlugUseDocument(
    Guid Id,
    Guid PlugId,
    Guid ChallengeId,
    Guid CharacterId,
    HackingTarget Target,
    PlugKind Kind,
    DateTimeOffset UsedAtUtc);
