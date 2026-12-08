using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Skills;

namespace SciFiLarpNetwork.Backend.Api.Skills;

/// <param name="PrerequisiteGroups">Requirement groups of talents; omitted, the talent has none.</param>
/// <param name="Version">The talent version the edit is based on; a stale version is rejected.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TalentUpdateRequest(
    [Range(1, long.MaxValue)] long Version,
    [Required] string Name,
    string? Description,
    Guid[]? SpeciesIds,
    Guid[]? CharacterTypeIds,
    Guid[][]? PrerequisiteGroups)
{
    public TalentDefinition ToDefinition() =>
        new(Name, Description, SpeciesIds ?? [], CharacterTypeIds ?? [], PrerequisiteGroups ?? []);
}
