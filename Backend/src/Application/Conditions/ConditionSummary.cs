namespace SciFiLarpNetwork.Backend.Application.Conditions;

public sealed record ConditionSummary(
    Guid ConditionId,
    string Name,
    string Description,
    bool IsArchived,
    long Version);
