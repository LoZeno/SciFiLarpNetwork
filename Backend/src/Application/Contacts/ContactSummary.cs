namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <param name="NotesText">The notes as plain text, without their formatting; empty when there are none.</param>
/// <param name="NotesFirstLine">The first line of the notes that has text, as plain text; empty when there is none.</param>
public sealed record ContactSummary(
    Guid ContactId, string Name, string Address, string NotesText, string NotesFirstLine, long Version);
