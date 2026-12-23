namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <param name="NotesText">The notes as plain text, for the search.</param>
/// <param name="NotesFirstLine">The first line of the notes as plain text, for the list.</param>
/// <param name="LinkVersion">
/// For a contact that follows an inbox, the value a message draft sends with it; <see langword="null"/> for one added by
/// hand, which a draft sends as its address.
/// </param>
public sealed record ContactSummaryProperties(
    Guid ContactId, string Name, string Address, string NotesText, string NotesFirstLine, long Version, long? LinkVersion);
