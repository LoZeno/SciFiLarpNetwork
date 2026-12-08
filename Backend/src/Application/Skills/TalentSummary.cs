namespace SciFiLarpNetwork.Backend.Application.Skills;

public sealed record TalentSummary(
    Guid TalentId,
    string Name,
    string? Description,
    IReadOnlyList<Guid> SpeciesIds,
    IReadOnlyList<Guid> CharacterTypeIds,
    IReadOnlyList<IReadOnlyList<Guid>> PrerequisiteGroups,
    bool IsArchived,
    long Version);
