namespace SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;

public sealed record ConditionDetailsChanged(
    Guid ConditionId,
    string Name,
    string NormalizedName,
    string Description,
    DateTimeOffset OccurredAtUtc);
