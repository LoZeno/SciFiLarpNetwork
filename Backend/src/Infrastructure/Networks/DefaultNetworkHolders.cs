using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Networks;

internal static class DefaultNetworkHolders
{
    extension(IQuerySession session)
    {
        /// <summary>
        /// The characters that have the network only as the default and keep something in it: an open inbox, or a
        /// Storage holding at least one folder or file. Make default must keep the network on them when the default moves.
        /// </summary>
        public async Task<Guid[]> LoadCharactersKeepingNetworkAsync(Guid networkId,
            CancellationToken cancellationToken)
        {
            var inboxHolderIds = await session.Query<InboxDocument>()
                .Where(inbox => inbox.NetworkId == networkId && inbox.IsOpen)
                .Select(inbox => inbox.CharacterId)
                .ToListAsync(cancellationToken);
            var storageHolderIds = await session.Query<StorageDocument>()
                .Where(storage => storage.NetworkId == networkId && storage.CurrentItemCount > 0)
                .Select(storage => storage.CharacterId)
                .ToListAsync(cancellationToken);
            Guid[] holderIds = [.. inboxHolderIds.Union(storageHolderIds)];
            if (holderIds.Length == 0)
            {
                return [];
            }

            var storageHolders = storageHolderIds.ToHashSet();
            var holders = await session.LoadManyAsync<CharacterDocument>(cancellationToken, holderIds);
            return holders
                .Where(character => !character.NetworkIds.Contains(networkId))
                .Where(character => inboxHolderIds.Contains(character.Id)
                                    || (storageHolders.Contains(character.Id) && character.HasDefaultNetwork))
                .Select(character => character.Id)
                .ToArray();
        }
    }
}
