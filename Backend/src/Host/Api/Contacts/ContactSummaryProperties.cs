namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <param name="NotesText">The notes as plain text, for the search and the list's first line.</param>
public sealed record ContactSummaryProperties(Guid ContactId, string Name, string Address, string NotesText, long Version);
