using Marten;

namespace SciFiLarpNetwork.Backend.Infrastructure.Media;

/// <summary>
/// One feature's answer to whether its current content uses a media item. Every feature that places media registers
/// one, and the library refuses a removal while any of them answers yes.
/// </summary>
internal interface IMediaUseCheck
{
    Task<bool> IsUsedAsync(IQuerySession session, Guid mediaId, CancellationToken cancellationToken);
}
