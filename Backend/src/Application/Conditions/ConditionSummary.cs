namespace SciFiLarpNetwork.Backend.Application.Conditions;

/// <param name="SampleCodes">The codes that point to the condition in a medical analysis, in alphabetical order.</param>
public sealed record ConditionSummary(
    Guid ConditionId,
    string Name,
    string Description,
    IReadOnlyList<string> SampleCodes,
    bool IsArchived,
    long Version);
