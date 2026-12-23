namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;

/// <param name="Address">
/// The address as typed or as it was when the contact was linked; a linked contact shows its inbox's current address
/// instead.
/// </param>
/// <param name="Version">1 when the contact is added, and one more with each edit.</param>
/// <param name="LinkedInboxId">The inbox the contact follows; <see langword="null"/> for one added by hand.</param>
/// <param name="LinkVersion">
/// One more each time the contact is linked to an inbox or loses its link, never on an inbox rename, so a draft can tell
/// that the contact it shows still names the same inbox.
/// </param>
public sealed record StoredContact(
    Guid ContactId,
    string Name,
    string Address,
    string? Notes,
    long Version,
    StoredNotesText NotesText,
    Guid? LinkedInboxId = null,
    long LinkVersion = 0);
