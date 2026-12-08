namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterTypeEvents;

public sealed record CharacterTypeUnarchived(Guid CharacterTypeId, DateTimeOffset OccurredAtUtc);
