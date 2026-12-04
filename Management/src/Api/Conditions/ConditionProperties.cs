namespace SciFiLarpNetwork.Management.Api.Conditions;

internal sealed record ConditionProperties(
    Guid ConditionId,
    string Name,
    string Description,
    bool IsArchived,
    long Version);
