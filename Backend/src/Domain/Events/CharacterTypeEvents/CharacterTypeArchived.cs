namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterTypeEvents;

public sealed record CharacterTypeArchived(Guid CharacterTypeId, DateTimeOffset OccurredAtUtc);
