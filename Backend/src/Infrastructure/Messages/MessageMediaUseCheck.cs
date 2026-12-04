using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.Media;
using SciFiLarpNetwork.Backend.Infrastructure.Messages.MessageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

/// <summary>A sent message never changes and is never deleted, so media any message places stays in use for good.</summary>
internal sealed class MessageMediaUseCheck : IMediaUseCheck
{
    public Task<bool> IsUsedAsync(IQuerySession session, Guid mediaId, CancellationToken cancellationToken) =>
        session.Query<MessageDocument>().AnyAsync(message => message.MediaIds.Contains(mediaId), cancellationToken);
}
