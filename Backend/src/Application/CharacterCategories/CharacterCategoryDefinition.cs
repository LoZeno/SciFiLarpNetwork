using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Application.CharacterCategories;

/// <param name="TalentLimit">A character type's limit, from 0 to 99, or <see langword="null"/> for no limit. A
/// species has none.</param>
/// <param name="BaselineTalentId">A character type's baseline talent: a talent that is not archived, unless it is the
/// entry's current baseline talent. A species has none.</param>
/// <param name="BaselineSkills">A species' baseline skills: skills that are not archived, unless the species already
/// gives them; each at most once, with a count of 1, or up to 99 for a multi-purchase skill. A character type has none.</param>
public sealed record CharacterCategoryDefinition(
    string Name,
    int? TalentLimit,
    Guid? BaselineTalentId,
    IReadOnlyList<BaselineSkill> BaselineSkills)
{
    public static CharacterCategoryDefinition Named(string name) => new(name, null, null, []);
}
