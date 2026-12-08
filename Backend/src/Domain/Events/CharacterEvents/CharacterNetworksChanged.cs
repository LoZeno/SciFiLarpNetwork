namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

/// <param name="NetworkIds">The character's non-default networks. The current default network is never stored here,
/// but a stored network can later become the default.</param>
/// <param name="DefaultNetworkRemoved">Whether an administrator removed the default network from this NPC.</param>
public sealed record CharacterNetworksChanged(
    Guid CharacterId,
    IReadOnlyList<Guid> NetworkIds,
    bool DefaultNetworkRemoved,
    DateTimeOffset OccurredAtUtc);
