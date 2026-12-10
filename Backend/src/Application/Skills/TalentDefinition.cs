namespace SciFiLarpNetwork.Backend.Application.Skills;

/// <param name="SpeciesIds">The character's species must be one of these; empty sets no requirement.</param>
/// <param name="CharacterTypeIds">The character's character type must be one of these; empty sets no requirement.</param>
/// <param name="PrerequisiteGroups">Requirement groups of talents: every group must be met, by any one of its talents.</param>
public sealed record TalentDefinition(
    string Name,
    string? Description,
    IReadOnlyList<Guid> SpeciesIds,
    IReadOnlyList<Guid> CharacterTypeIds,
    IReadOnlyList<IReadOnlyList<Guid>> PrerequisiteGroups);
