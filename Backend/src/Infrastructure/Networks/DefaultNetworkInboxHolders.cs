using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Networks;

internal static class DefaultNetworkInboxHolders
{
    extension(IQuerySession session)
    {
        /// <summary>
        /// The characters with an open inbox in the network that do not store it, so they have it only as the
        /// default. Make default must keep the network on them when the default moves.
        /// </summary>
        public async Task<Guid[]> LoadCharactersKeepingNetworkAsync(Guid networkId,
            CancellationToken cancellationToken)
        {
            var holderIds = (await session.Query<InboxDocument>()
                    .Where(inbox => inbox.NetworkId == networkId && inbox.IsOpen)
                    .Select(inbox => inbox.CharacterId)
                    .ToListAsync(cancellationToken))
                .Distinct()
                .ToArray();
            if (holderIds.Length == 0)
            {
                return [];
            }

            var holders = await session.LoadManyAsync<CharacterDocument>(cancellationToken, holderIds);
            return holders
                .Where(character => !character.NetworkIds.Contains(networkId))
                .Select(character => character.Id)
                .ToArray();
        }
    }
}
