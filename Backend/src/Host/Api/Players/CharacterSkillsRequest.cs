using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.Players;

namespace SciFiLarpNetwork.Backend.Api.Players;

/// <param name="Version">The character version the edit is based on; a stale version is rejected.</param>
/// <param name="TalentIds">Every talent of the character, replacing the current ones.</param>
/// <param name="Skills">Every skill the character bought, replacing the current ones.</param>
/// <param name="UpdateBaselines">Whether to store the current baseline skills of the species and baseline talent of
/// the character type.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CharacterSkillsRequest(
    [Range(1, long.MaxValue)][property: JsonRequired] long Version,
    [property: JsonRequired] IReadOnlyList<Guid> TalentIds,
    [property: JsonRequired] IReadOnlyList<SkillPurchaseRequest> Skills,
    bool? UpdateBaselines) : IValidatableObject
{
    public CharacterSkillsDefinition ToDefinition() =>
        new(TalentIds, Skills.Select(skill => skill.ToPurchase()).ToArray(), UpdateBaselines ?? false);

    /// <summary>JSON can hold <c>null</c> list entries, which model validation does not reject on its own.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Skills.Any(skill => skill is null))
        {
            yield return new ValidationResult("A skill entry is missing.", [nameof(Skills)]);
        }
    }
}
