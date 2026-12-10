using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;

/// <summary>A species or character type; each entry is its own stream.</summary>
/// <param name="TalentLimit">A character type's talent limit; always <see langword="null"/> for a species.</param>
/// <param name="BaselineTalentId">A character type's baseline talent; always <see langword="null"/> for a species.</param>
/// <param name="BaselineSkills">A species' baseline skills; always empty for a character type.</param>
public sealed record CharacterCategoryDocument(
    Guid Id,
    CharacterCategoryList List,
    string Name,
    string NormalizedName,
    int? TalentLimit,
    Guid? BaselineTalentId,
    BaselineSkill[] BaselineSkills,
    bool IsArchived)
{
    /// <summary>The entry stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
