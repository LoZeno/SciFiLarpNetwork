namespace SciFiLarpNetwork.Backend.Application.Conditions;

/// <param name="IsArchived">The condition was archived after it was assigned; the assignment stays.</param>
public sealed record CharacterConditionSummary(
    Guid ConditionId,
    string Name,
    string Description,
    bool IsArchived,
    DateTimeOffset AssignedAtUtc);
