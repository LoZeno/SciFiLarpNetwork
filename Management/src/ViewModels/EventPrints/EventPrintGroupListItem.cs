namespace SciFiLarpNetwork.Management.ViewModels.EventPrints;

/// <summary>One of the four groups of a print list.</summary>
/// <param name="Group">The API's group name, for example <c>items</c>.</param>
/// <param name="Title">The localized group name.</param>
/// <param name="PartCount">The files a print makes; 0 when there is nothing to print.</param>
/// <param name="Fingerprint">The group's cards as the server listed them; a part of a changed group is refused.</param>
/// <param name="DisplayName">The title with the entry, card and file counts.</param>
public sealed record EventPrintGroupListItem(
    string Group,
    string Title,
    IReadOnlyList<EventPrintEntryListItem> Entries,
    int PartCount,
    string Fingerprint,
    string DisplayName);
