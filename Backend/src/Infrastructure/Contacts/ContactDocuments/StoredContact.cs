namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;

/// <param name="Version">1 when the contact is added, and one more with each edit.</param>
public sealed record StoredContact(
    Guid ContactId, string Name, string Address, string? Notes, long Version, StoredNotesText NotesText);
