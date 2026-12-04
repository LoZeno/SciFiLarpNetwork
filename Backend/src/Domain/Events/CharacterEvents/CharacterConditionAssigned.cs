namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

public sealed record CharacterConditionAssigned(Guid CharacterId, Guid ConditionId, DateTimeOffset OccurredAtUtc);
