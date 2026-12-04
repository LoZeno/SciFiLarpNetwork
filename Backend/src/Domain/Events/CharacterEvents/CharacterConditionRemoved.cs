namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

public sealed record CharacterConditionRemoved(Guid CharacterId, Guid ConditionId, DateTimeOffset OccurredAtUtc);
