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
        IncludeType<ContactLinked>();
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
                        StoredNotesText.From(added.Notes), added.LinkedInboxId, added.LinkedInboxId is null ? 0 : 1)
                ]
            },
            ContactEdited edited when snapshot is not null => snapshot with
            {
                Contacts = [.. snapshot.Contacts.Select(contact => Edited(contact, edited))]
            },
            ContactLinked linked when snapshot is not null => snapshot with
            {
                Contacts =
                [
                    .. snapshot.Contacts.Select(contact => contact.ContactId == linked.ContactId
                        ? contact with
                        {
                            LinkedInboxId = linked.LinkedInboxId,
                            Version = contact.Version + 1,
                            LinkVersion = contact.LinkVersion + 1
                        }
                        : contact)
                ]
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
                StoredNotesText.From(edited.Notes), edited.LinkedInboxId,
                contact.LinkVersion + (edited.LinkedInboxId == contact.LinkedInboxId ? 0 : 1))
            : contact;
}
