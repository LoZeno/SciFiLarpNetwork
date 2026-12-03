using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Media;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>A current file of a datapad uses the media; removed files no longer count.</summary>
internal sealed class DatapadMediaUseCheck : IMediaUseCheck
{
    public Task<bool> IsUsedAsync(IQuerySession session, Guid mediaId, CancellationToken cancellationToken) =>
        session.Query<DatapadDocument>().AnyAsync(datapad => datapad.MediaIds.Contains(mediaId), cancellationToken);
}
