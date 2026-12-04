namespace SciFiLarpNetwork.Management.Api.Conditions;

internal sealed record CharacterConditionsProperties(
    Guid CharacterId,
    int CharacterNumber,
    string CharacterName,
    IReadOnlyList<CharacterConditionProperties> Conditions,
    long Version);
