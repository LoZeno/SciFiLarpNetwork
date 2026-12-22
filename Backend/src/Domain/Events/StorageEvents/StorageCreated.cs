namespace SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

/// <summary>A character's Storage on a network was first needed.</summary>
/// <param name="StorageStreamId">The stream, made from the character and the network.</param>
/// <param name="StorageId">The Storage's own random identifier, never derived from the character's identifiers.</param>
public sealed record StorageCreated(
    Guid StorageStreamId,
    Guid StorageId,
    Guid CharacterId,
    Guid NetworkId,
    DateTimeOffset OccurredAtUtc);
