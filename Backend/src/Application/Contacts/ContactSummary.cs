namespace SciFiLarpNetwork.Backend.Application.Contacts;

/// <param name="NotesText">The notes as plain text, without their formatting; empty when there are none.</param>
/// <param name="Address">The address as typed, or for a linked contact its inbox's current address.</param>
/// <param name="NotesFirstLine">The first line of the notes that has text, as plain text; empty when there is none.</param>
/// <param name="LinkVersion">
/// For a contact that follows an inbox, an opaque value a draft sends with it, which changes only when the contact is
/// linked or loses its link; <see langword="null"/> for a contact added by hand.
/// </param>
public sealed record ContactSummary(
    Guid ContactId, string Name, string Address, string NotesText, string NotesFirstLine, long Version,
    long? LinkVersion = null);
