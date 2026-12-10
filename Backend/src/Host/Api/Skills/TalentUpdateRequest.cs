using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Skills;

namespace SciFiLarpNetwork.Backend.Api.Skills;

/// <param name="PrerequisiteGroups">Requirement groups of talents; omitted, the talent has none.</param>
/// <param name="Version">The talent version the edit is based on; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TalentUpdateRequest( // NOSONAR S2368: Guid[][] is the stored-event and JSON shape of prerequisite groups
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [Required] string Name,
    string? Description,
    Guid[]? SpeciesIds,
    Guid[]? CharacterTypeIds,
    Guid[][]? PrerequisiteGroups) : IValidatableObject
{
    public TalentDefinition ToDefinition() =>
        new(Name, Description, SpeciesIds ?? [], CharacterTypeIds ?? [], PrerequisiteGroups ?? []);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        PrerequisiteGroupEntries.Validate(PrerequisiteGroups);
}
