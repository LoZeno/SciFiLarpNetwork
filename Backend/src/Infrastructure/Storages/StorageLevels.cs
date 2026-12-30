using Marten;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

internal static class StorageLevels
{
    extension(IQuerySession session)
    {
        /// <summary>The level a copy saved to the top of the character's Storage gets; 0 while nobody has used it.</summary>
        /// <remarks>Read alone, so opening a message or a datapad file does not load every file of the Storage.</remarks>
        public async Task<int> LoadStorageLevelAsync(Guid characterId, Guid networkId, CancellationToken cancellationToken)
        {
            var streamId = StorageRules.StreamId(characterId, networkId);
            return await session.Query<StorageDocument>()
                .Where(storage => storage.Id == streamId)
                .Select(storage => storage.ProtectionLevel)
                .FirstOrDefaultAsync(cancellationToken);
        }
    }
}
