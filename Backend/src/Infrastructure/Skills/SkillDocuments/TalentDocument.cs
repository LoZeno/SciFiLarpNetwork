namespace SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

/// <param name="SpeciesIds">A character's species must be one of these to pick the talent; empty is no requirement.</param>
/// <param name="CharacterTypeIds">A character's character type must be one of these; empty is no requirement.</param>
/// <param name="PrerequisiteGroups">Requirement groups of talents.</param>
public sealed record TalentDocument( // NOSONAR S2368: Guid[][] is the stored-event and JSON shape of prerequisite groups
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
