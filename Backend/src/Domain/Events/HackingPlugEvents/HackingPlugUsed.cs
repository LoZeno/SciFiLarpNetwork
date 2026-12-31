using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;

/// <summary>A challenge started with the plug, which spent one use unless the plug is permanent.</summary>
/// <param name="Power">What the plug did then; a later edit of the plug doesn't change it. Tracking the hacker reads it.</param>
/// <param name="HackingLevel">The character's level without the plug.</param>
/// <param name="BreachId">The network breach the challenge was played in, when there was one.</param>
public sealed record HackingPlugUsed(
    Guid PlugId,
    Guid ChallengeId,
    Guid CharacterId,
    HackingTarget Target,
    PlugPower Power,
    DateTimeOffset OccurredAtUtc,
    int HackingLevel = 1,
    Guid? BreachId = null);
