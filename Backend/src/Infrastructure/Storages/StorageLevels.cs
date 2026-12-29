using Marten;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

internal static class StorageLevels
{
    extension(IQuerySession session)
    {
        /// <summary>The level a copy saved to the top of the character's Storage gets; 0 while nobody has used it.</summary>
        public async Task<int> LoadStorageLevelAsync(Guid characterId, Guid networkId, CancellationToken cancellationToken) =>
            (await session.LoadAsync<StorageDocument>(StorageRules.StreamId(characterId, networkId), cancellationToken))
            ?.ProtectionLevel ?? 0;
    }
}
