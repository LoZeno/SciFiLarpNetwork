using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Application.CharacterCategories;

/// <param name="TalentLimit">A character type's talent limit; <see langword="null"/> is no limit, and always for a
/// species.</param>
/// <param name="BaselineTalentName">The name of <paramref name="BaselineTalentId"/>, when set.</param>
/// <param name="BaselineSkills">A species' baseline skills, in name order; empty for a character type.</param>
public sealed record CharacterCategorySummary(
    Guid EntryId,
    CharacterCategoryList List,
    string Name,
    int? TalentLimit,
    Guid? BaselineTalentId,
    string? BaselineTalentName,
    bool IsBaselineTalentArchived,
    IReadOnlyList<BaselineSkillSummary> BaselineSkills,
    bool IsArchived,
    long Version);
