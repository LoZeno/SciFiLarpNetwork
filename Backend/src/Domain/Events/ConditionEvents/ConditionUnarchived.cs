namespace SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;

public sealed record ConditionUnarchived(Guid ConditionId, DateTimeOffset OccurredAtUtc);
