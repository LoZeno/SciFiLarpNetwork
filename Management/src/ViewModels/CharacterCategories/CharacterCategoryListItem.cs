namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <param name="DisplayName">The name, with a localized archived tag when the entry is archived.</param>
/// <param name="Details">For a species, its baseline skills; for a character type, its talent limit and baseline
/// talent; localized.</param>
public sealed record CharacterCategoryListItem(
    Guid EntryId,
    string Name,
    bool IsArchived,
    string Href,
    string DisplayName,
    string Details);
