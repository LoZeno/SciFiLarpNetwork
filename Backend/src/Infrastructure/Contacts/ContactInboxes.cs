using Marten;
using SciFiLarpNetwork.Backend.Application.Contacts;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts;

internal static class ContactInboxes
{
    extension(IQuerySession session)
    {
        /// <returns>The owner's inbox, or <see langword="null"/> when it has none on the network or it is closed.</returns>
        public async Task<Guid?> FindOpenInboxIdAsync(ContactOwner owner, CancellationToken cancellationToken)
        {
            var characterId = owner.CharacterId;
            var networkId = owner.NetworkId;
            var inbox = await session.Query<InboxDocument>()
                .Where(document => document.CharacterId == characterId && document.NetworkId == networkId && document.IsOpen)
                .FirstOrDefaultAsync(cancellationToken);
            return inbox?.Id;
        }
    }
}
