namespace SciFiLarpNetwork.Management.Api.CharacterCategories;

/// <summary>A species or character type.</summary>
/// <param name="TalentLimit">A character type's limit; <see langword="null"/> is no limit, and always for a species.</param>
/// <param name="BaselineSkills">A species' baseline skills, in name order; empty for a character type.</param>
internal sealed record CharacterCategoryProperties(
    Guid EntryId,
    string Name,
    int? TalentLimit,
    Guid? BaselineTalentId,
    string? BaselineTalentName,
    bool IsBaselineTalentArchived,
    IReadOnlyList<BaselineSkillProperties>? BaselineSkills,
    bool IsArchived,
    long Version);
