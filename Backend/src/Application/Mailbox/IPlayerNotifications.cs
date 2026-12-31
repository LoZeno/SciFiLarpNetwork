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
    /// there, or the inbox was opened, closed, reopened or given a protection
    /// level.</summary>
    Task InboxChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken);

    /// <summary>The Storage of each character on each network was given a protection level.</summary>
    Task StorageChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken);

    /// <summary>
    /// The news feed changed for everyone on each network, and for each character that read a story, on all its devices.
    /// A client that both concern hears it once.
    /// </summary>
    Task FeedChangedAsync(IReadOnlyCollection<Guid> networkIds, IReadOnlyCollection<Guid> readerIds,
        CancellationToken cancellationToken);

    /// <summary>The breach alerts of each character on each network changed: one was raised or seen, or tracking found
    /// something (SPEC-70).</summary>
    Task AlertsChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken);
}
