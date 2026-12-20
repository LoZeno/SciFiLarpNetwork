namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <param name="NotesText">The notes as plain text, for the search.</param>
/// <param name="NotesFirstLine">The first line of the notes as plain text, for the list.</param>
public sealed record ContactSummaryProperties(
    Guid ContactId, string Name, string Address, string NotesText, string NotesFirstLine, long Version);
