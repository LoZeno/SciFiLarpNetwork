namespace SciFiLarpNetwork.Backend.Application.Conditions;

/// <param name="Conditions">The character's conditions, in name order.</param>
/// <param name="Version">The character version; assigning or removing a condition changes it.</param>
public sealed record CharacterConditionsSummary(
    Guid CharacterId,
    int CharacterNumber,
    string CharacterName,
    IReadOnlyList<CharacterConditionSummary> Conditions,
    long Version);
