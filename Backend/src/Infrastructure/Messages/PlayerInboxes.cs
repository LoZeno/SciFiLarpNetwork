using Marten;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

internal static class PlayerInboxes
{
    extension(IQuerySession session)
    {
        /// <summary>
        /// The owner's inbox on its network, when it is open. A closed inbox counts as none: its owner is told only that
        /// it has no inbox there.
        /// </summary>
        public async Task<Guid?> FindOpenInboxIdAsync(MessageOwner owner, CancellationToken cancellationToken)
        {
            var inboxIds = await session.Query<InboxDocument>()
                .Where(inbox => inbox.CharacterId == owner.CharacterId && inbox.NetworkId == owner.NetworkId && inbox.IsOpen)
                .Select(inbox => inbox.Id)
                .ToListAsync(cancellationToken);
            return inboxIds.Count == 0 ? null : inboxIds[0];
        }
    }
}
