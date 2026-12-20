using SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts;

/// <summary>An inbox's contacts as a command sees them.</summary>
internal sealed record ContactList(Guid ListId, Guid InboxId, IReadOnlyList<StoredContact> Contacts)
{
    /// <returns><see langword="null"/> when the contact was removed or is no longer at that version.</returns>
    public StoredContact? Find(Guid contactId, long version) =>
        Contacts.FirstOrDefault(contact => contact.ContactId == contactId && contact.Version == version);
}
