using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts;

public partial class ContactListProjection : SingleStreamProjection<ContactListDocument, Guid>
{
    public ContactListProjection()
    {
        IncludeType<ContactAdded>();
        IncludeType<ContactEdited>();
        IncludeType<ContactRemoved>();
    }

    public override ContactListDocument? Evolve(ContactListDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            ContactAdded added => (snapshot ?? new ContactListDocument(added.ContactListId, added.InboxId, [])) with
            {
                Contacts =
                [
                    .. snapshot?.Contacts ?? [],
                    new StoredContact(added.ContactId, added.Name, added.Address, added.Notes, Version: 1,
                        StoredNotesText.From(added.Notes))
                ]
            },
            ContactEdited edited when snapshot is not null => snapshot with
            {
                Contacts = [.. snapshot.Contacts.Select(contact => Edited(contact, edited))]
            },
            ContactRemoved removed when snapshot is not null => snapshot with
            {
                Contacts = [.. snapshot.Contacts.Where(contact => contact.ContactId != removed.ContactId)]
            },
            _ => snapshot
        };

    private static StoredContact Edited(StoredContact contact, ContactEdited edited) =>
        contact.ContactId == edited.ContactId
            ? new StoredContact(contact.ContactId, edited.Name, edited.Address, edited.Notes, contact.Version + 1,
                StoredNotesText.From(edited.Notes))
            : contact;
}
