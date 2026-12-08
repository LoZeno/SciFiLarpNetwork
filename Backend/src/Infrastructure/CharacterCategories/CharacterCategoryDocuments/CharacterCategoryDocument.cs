using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;

/// <summary>A species or character type; each entry is its own stream.</summary>
public sealed record CharacterCategoryDocument(
    Guid Id,
    CharacterCategoryList List,
    string Name,
    string NormalizedName,
    int? TalentLimit,
    Guid? BaselineTalentId,
    bool IsArchived)
{
    /// <summary>The entry stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
