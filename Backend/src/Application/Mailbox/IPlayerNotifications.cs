using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Application.Mailbox;

/// <summary>
/// Tells signed-in players' live clients that something they can read changed. Each signal is bare: it carries no
/// message, sender or recipient, and the client reloads through the authorized API. Delivery is best effort: a client
/// reloads after reconnecting.
/// </summary>
public interface IPlayerNotifications
{
    /// <summary>The mailbox of each character on each network changed: a message arrived or was sent, or was marked
    /// there, or the inbox was opened, closed or reopened.</summary>
    Task InboxChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken);

    /// <summary>The news feed of each network changed.</summary>
    Task FeedChangedAsync(IReadOnlyCollection<Guid> networkIds, CancellationToken cancellationToken);

    /// <summary>Each character read a news story, so its feed changed on all its devices, and on no other's.</summary>
    Task FeedReadAsync(IReadOnlyCollection<Guid> characterIds, CancellationToken cancellationToken);
}
