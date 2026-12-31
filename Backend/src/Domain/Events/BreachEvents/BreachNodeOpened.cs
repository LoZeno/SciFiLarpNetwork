using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>An inbox or a Storage opened to the hacker for the rest of the breach.</summary>
/// <param name="Label">The address as the hacker saw it.</param>
/// <param name="TargetName">The address with the character's name, for the hacking log.</param>
/// <param name="Level">The node's protection level at that moment.</param>
/// <param name="LevelRaisedVersion">Which raise of the level the opening got past. A later raise closes the node.</param>
/// <param name="Version">The version of the node at that moment; 0 in events stored before WEBFORM-11.</param>
/// <param name="ChallengeId">The won challenge; <see langword="null"/> for a node without protection.</param>
public sealed record BreachNodeOpened(
    Guid BreachId,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    BreachNodeKind Kind,
    Guid NodeId,
    string Label,
    string TargetName,
    int Level,
    long LevelRaisedVersion,
    Guid? ChallengeId,
    DateTimeOffset OccurredAtUtc,
    long Version = 0);
