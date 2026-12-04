namespace SciFiLarpNetwork.Management.ViewModels.EventPrints;

/// <param name="Kind">The API's subject kind, for example <c>item</c>.</param>
/// <param name="DisplayName">The name, type and copies, with a tag when the subject is archived.</param>
public sealed record EventPrintEntryListItem(
    string Kind,
    Guid SubjectId,
    string Name,
    string Detail,
    int Copies,
    bool IsArchived,
    string DisplayName);
