using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Api.CharacterCategories;

/// <param name="Version">The entry version the edit is based on; a stale version is rejected.</param>
/// <param name="TalentLimit">A character type's limit, from 0 to 99; omitted or null is no limit.</param>
/// <param name="BaselineTalentId">The talent a character receives, outside the limit, when this character type is
/// picked.</param>
/// <param name="BaselineSkills">The skills, each with a count, a character receives free when this species is
/// picked.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CharacterCategoryUpdateRequest(
    [Range(1, long.MaxValue)] long Version, // NOSONAR S6964: Range(1, ...) rejects an omitted version with a 400
    [Required] string Name,
    int? TalentLimit,
    Guid? BaselineTalentId,
    IReadOnlyList<BaselineSkill>? BaselineSkills) : IValidatableObject
{
    public CharacterCategoryDefinition ToDefinition() => new(Name, TalentLimit, BaselineTalentId, BaselineSkills ?? []);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        BaselineSkillEntries.Validate(BaselineSkills);
}
