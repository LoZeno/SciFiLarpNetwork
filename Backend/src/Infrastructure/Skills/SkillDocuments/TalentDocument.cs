namespace SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

/// <param name="SpeciesIds">A character's species must be one of these to pick the talent; empty is no requirement.</param>
/// <param name="CharacterTypeIds">A character's character type must be one of these; empty is no requirement.</param>
/// <param name="PrerequisiteGroups">Requirement groups of talents.</param>
public sealed record TalentDocument(
    Guid Id,
    string Name,
    string NormalizedName,
    string? Description,
    Guid[] SpeciesIds,
    Guid[] CharacterTypeIds,
    Guid[][] PrerequisiteGroups,
    bool IsArchived)
{
    /// <summary>The talent stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
