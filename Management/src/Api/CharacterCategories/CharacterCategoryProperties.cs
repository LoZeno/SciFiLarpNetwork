namespace SciFiLarpNetwork.Management.Api.CharacterCategories;

/// <summary>A species or character type.</summary>
/// <param name="TalentLimit"><see langword="null"/> is no limit.</param>
internal sealed record CharacterCategoryProperties(
    Guid EntryId,
    string Name,
    int? TalentLimit,
    Guid? BaselineTalentId,
    string? BaselineTalentName,
    bool IsBaselineTalentArchived,
    bool IsArchived,
    long Version);
