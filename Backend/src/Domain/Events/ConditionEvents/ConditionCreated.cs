namespace SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;

public sealed record ConditionCreated(
    Guid ConditionId,
    string Name,
    string NormalizedName,
    string Description,
    DateTimeOffset OccurredAtUtc);
