using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Api.CharacterCategories;

/// <param name="Version">The entry version the edit is based on; a stale version is rejected.</param>
/// <param name="TalentLimit">From 0 to 99; omitted or null is no limit.</param>
/// <param name="BaselineTalentId">The talent a character receives, outside the limit, when this entry is picked.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CharacterCategoryUpdateRequest(
    [Range(1, long.MaxValue)] long Version,
    [Required] string Name,
    int? TalentLimit,
    Guid? BaselineTalentId)
{
    public CharacterCategoryDefinition ToDefinition() => new(Name, TalentLimit, BaselineTalentId);
}
