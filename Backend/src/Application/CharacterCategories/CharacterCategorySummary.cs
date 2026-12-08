using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Application.CharacterCategories;

/// <param name="TalentLimit"><see langword="null"/> is no limit.</param>
/// <param name="BaselineTalentName">The name of <paramref name="BaselineTalentId"/>, when set.</param>
public sealed record CharacterCategorySummary(
    Guid EntryId,
    CharacterCategoryList List,
    string Name,
    int? TalentLimit,
    Guid? BaselineTalentId,
    string? BaselineTalentName,
    bool IsBaselineTalentArchived,
    bool IsArchived,
    long Version);
