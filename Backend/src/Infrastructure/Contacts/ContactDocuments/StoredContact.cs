namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;

/// <param name="Version">1 when the contact is added, and one more with each edit.</param>
/// <param name="NotesText"><see langword="null"/> for a contact last saved before this text was kept.</param>
public sealed record StoredContact(
    Guid ContactId, string Name, string Address, string? Notes, long Version, StoredNotesText? NotesText = null);
