using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Messages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts;

internal static class ContactAddresses
{
    extension(IQuerySession session)
    {
        /// <summary>
        /// The contacts as players see them: a linked contact shows its inbox's address as it is now, so a rename shows
        /// the new name.
        /// </summary>
        /// <summary>An inbox's address as it is now, in the form contacts store it; empty when there is no such inbox.</summary>
        public async Task<string> CurrentAddressAsync(Guid inboxId, CancellationToken cancellationToken)
        {
            var address = (await MessageInboxes.LoadAsync(session, [inboxId], cancellationToken)).AddressAndName(inboxId).Address;
            return address.Length == 0 ? address : ContactFields.NormalizeAddress(address);
        }

        public async Task<StoredContact[]> ShownAsync(IReadOnlyList<StoredContact> contacts, CancellationToken cancellationToken)
        {
            var linkedIds = contacts.Select(contact => contact.LinkedInboxId).OfType<Guid>().ToArray();
            if (linkedIds.Length == 0)
            {
                return [.. contacts];
            }

            var inboxes = await MessageInboxes.LoadAsync(session, linkedIds, cancellationToken);
            return
            [
                .. contacts.Select(contact => contact.LinkedInboxId is { } inboxId
                    && inboxes.AddressAndName(inboxId).Address is { Length: > 0 } address
                        ? contact with { Address = ContactFields.NormalizeAddress(address) }
                        : contact)
            ];
        }
    }
}
