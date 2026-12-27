using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

/// <param name="Kind">Whether the plug was a guarantee or a boost when it was used.</param>
public sealed record PlugUseSummary(
    DateTimeOffset UsedAtUtc,
    Guid CharacterId,
    string CharacterName,
    HackingTarget Target,
    Guid ChallengeId,
    PlugKind Kind);
