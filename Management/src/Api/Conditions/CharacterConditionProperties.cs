namespace SciFiLarpNetwork.Management.Api.Conditions;

internal sealed record CharacterConditionProperties(
    Guid ConditionId,
    string Name,
    string Description,
    bool IsArchived,
    DateTimeOffset AssignedAtUtc);
