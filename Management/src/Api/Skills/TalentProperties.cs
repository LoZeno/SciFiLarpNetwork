namespace SciFiLarpNetwork.Management.Api.Skills;

internal sealed record TalentProperties(
    Guid TalentId,
    string Name,
    string? Description,
    IReadOnlyList<Guid> SpeciesIds,
    IReadOnlyList<Guid> CharacterTypeIds,
    IReadOnlyList<IReadOnlyList<Guid>> PrerequisiteGroups,
    bool IsArchived,
    long Version);
