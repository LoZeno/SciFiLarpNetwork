using Marten;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Players;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

internal static class StorageHolders
{
    extension(IQuerySession session)
    {
        /// <summary>
        /// Whether the character has the network, so its Storage there is open: losing a network closes the Storage and
        /// keeps its files.
        /// </summary>
        public async Task<bool> HasStorageNetworkAsync(StorageOwner owner, CancellationToken cancellationToken)
        {
            if (await session.LoadAsync<CharacterDocument>(owner.CharacterId, cancellationToken) is not { } character)
            {
                return false;
            }

            var networks = new CharacterNetworkSet(character.NetworkIds, character.HasDefaultNetwork);
            return networks.Held(await session.LoadDefaultNetworkIdAsync(cancellationToken)).Contains(owner.NetworkId);
        }
    }
}
