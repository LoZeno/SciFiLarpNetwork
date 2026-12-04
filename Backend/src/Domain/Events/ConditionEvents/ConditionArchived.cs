namespace SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;

public sealed record ConditionArchived(Guid ConditionId, DateTimeOffset OccurredAtUtc);
