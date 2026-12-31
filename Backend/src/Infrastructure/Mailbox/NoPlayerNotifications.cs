using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Mailbox;

/// <summary>Used when the host publishes no live updates, for example outside the web host.</summary>
internal sealed class NoPlayerNotifications : IPlayerNotifications
{
    public Task InboxChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task StorageChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task FeedChangedAsync(IReadOnlyCollection<Guid> networkIds, IReadOnlyCollection<Guid> readerIds,
        CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task AlertsChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
