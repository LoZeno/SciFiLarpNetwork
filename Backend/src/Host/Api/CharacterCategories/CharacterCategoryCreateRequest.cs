using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Api.CharacterCategories;

/// <param name="TalentLimit">From 0 to 99; omitted or null is no limit.</param>
/// <param name="BaselineTalentId">The talent a character receives, outside the limit, when this entry is picked.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CharacterCategoryCreateRequest(
    [Required] string Name,
    int? TalentLimit,
    Guid? BaselineTalentId)
{
    public CharacterCategoryDefinition ToDefinition() => new(Name, TalentLimit, BaselineTalentId);
}
