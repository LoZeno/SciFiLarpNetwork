namespace SciFiLarpNetwork.Management.Api.Conditions;

internal sealed record ConditionProperties(
    Guid ConditionId,
    string Name,
    string Description,
    IReadOnlyList<string> SampleCodes,
    bool IsArchived,
    long Version);
