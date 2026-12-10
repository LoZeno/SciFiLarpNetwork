using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Skills;

namespace SciFiLarpNetwork.Backend.Api.Skills;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
/// <param name="PrerequisiteGroups">Requirement groups of talents: every group must be met, by any one of its talents.</param>
public sealed record TalentCreateRequest( // NOSONAR S2368: Guid[][] is the stored-event and JSON shape of prerequisite groups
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
