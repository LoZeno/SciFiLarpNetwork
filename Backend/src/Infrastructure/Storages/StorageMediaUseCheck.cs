using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>A current personal file uses the media; removed files no longer count.</summary>
internal sealed class StorageMediaUseCheck : IMediaUseCheck
{
    public Task<bool> IsUsedAsync(IQuerySession session, Guid mediaId, CancellationToken cancellationToken) =>
        session.Query<StorageDocument>().AnyAsync(storage => storage.MediaIds.Contains(mediaId), cancellationToken);
}
