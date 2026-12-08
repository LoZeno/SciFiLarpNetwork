namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <param name="DisplayName">The name, with a localized archived tag when the entry is archived.</param>
/// <param name="Details">The talent limit and the baseline talent, localized.</param>
public sealed record CharacterCategoryListItem(
    Guid EntryId,
    string Name,
    bool IsArchived,
    string Href,
    string DisplayName,
    string Details);
