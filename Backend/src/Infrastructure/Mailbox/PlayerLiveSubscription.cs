using JasperFx.Events.Daemon;
using JasperFx.Events.Projections;
using Marten;
using Marten.Subscriptions;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;
using SciFiLarpNetwork.Backend.Domain.Events.MailboxEvents;
using SciFiLarpNetwork.Backend.Domain.Events.MessageEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.News.NewsDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Mailbox;

/// <summary>
/// Turns committed events into the bare signals of <see cref="IPlayerNotifications"/>. It runs in the async daemon
/// after each transaction, which also wrote the inline documents, so a client that reloads on a signal finds the change.
/// Each page of events gives each character and network at most one signal of each kind. It starts from the present.
/// </summary>
/// <remarks>
/// A message tells its sender and the inboxes it reached, never an inbox it did not reach. A news story tells its
/// network whenever it is written, and also the network an edit moved it from; when it starts to show is the feed's own
/// rule (WEBFORM-36). Reading a story tells only the character that read it.
/// </remarks>
internal sealed partial class PlayerLiveSubscription : SubscriptionBase
{
    private readonly IPlayerNotifications _notifications;
    private readonly ILogger<PlayerLiveSubscription> _logger;

    public PlayerLiveSubscription(IPlayerNotifications notifications, ILogger<PlayerLiveSubscription> logger)
    {
        _notifications = notifications;
        _logger = logger;
        Name = "PlayerNotifications";
        IncludeType<MessageSent>();
        IncludeType<MailboxMessageRead>();
        IncludeType<MailboxMessageHidden>();
        IncludeType<InboxOpened>();
        IncludeType<InboxClosed>();
        IncludeType<InboxReopened>();
        IncludeType<InboxProtectionLevelChanged>();
        IncludeType<StorageProtectionLevelChanged>();
        IncludeType<NewsStoryCreated>();
        IncludeType<NewsStoryEdited>();
        IncludeType<NewsStoryHacked>();
        IncludeType<NewsStoryRestored>();
        IncludeType<NewsStoryPlanted>();
        IncludeType<PlantedStoryEnded>();
        IncludeType<NewsStoryFlagged>();
        IncludeType<NewsStoryFlagRemoved>();
        IncludeType<NewsStoryRead>();
        IncludeType<BreachAlertRaised>();
        IncludeType<BreachAlertSeen>();
        IncludeType<HackedThingFound>();
        IncludeType<HackOriginFound>();
        Options.SubscribeFromPresent();
    }

    public override async Task<IChangeListener> ProcessEventsAsync(
        EventRange page,
        ISubscriptionController controller,
        IDocumentOperations operations,
        CancellationToken cancellationToken)
    {
        var inboxIds = new HashSet<Guid>();
        var owners = new HashSet<MessageOwner>();
        var storageStreamIds = new HashSet<Guid>();
        var networkIds = new HashSet<Guid>();
        var edits = new List<(Guid StoryId, long Version)>();
        var newsReaderIds = new HashSet<Guid>();
        var defenders = new HashSet<MessageOwner>();
        foreach (var stored in page.Events)
        {
            switch (stored.Data)
            {
                case MessageSent sent:
                    inboxIds.Add(sent.SenderInboxId);
                    inboxIds.UnionWith(sent.Recipients
                        .Where(recipient => recipient.IsDelivered)
                        .Select(recipient => recipient.InboxId!.Value));
                    break;
                case MailboxMessageRead read:
                    inboxIds.Add(read.InboxId);
                    break;
                case MailboxMessageHidden hidden:
                    inboxIds.Add(hidden.InboxId);
                    break;
                case InboxOpened opened:
                    owners.Add(new MessageOwner(opened.CharacterId, opened.NetworkId));
                    break;
                case InboxClosed closed:
                    inboxIds.Add(closed.InboxId);
                    break;
                case InboxReopened reopened:
                    inboxIds.Add(reopened.InboxId);
                    break;
                case InboxProtectionLevelChanged changed:
                    inboxIds.Add(changed.InboxId);
                    break;
                case StorageProtectionLevelChanged changed:
                    storageStreamIds.Add(changed.StorageStreamId);
                    break;
                case NewsStoryCreated created:
                    networkIds.Add(created.NetworkId);
                    break;
                case NewsStoryEdited edited:
                    networkIds.Add(edited.NetworkId);
                    edits.Add((edited.StoryId, stored.Version));
                    break;
                case NewsStoryHacked hacked:
                    networkIds.Add(hacked.NetworkId);
                    break;
                case NewsStoryRestored restored:
                    networkIds.Add(restored.NetworkId);
                    break;
                case NewsStoryPlanted planted:
                    networkIds.Add(planted.NetworkId);
                    break;
                case PlantedStoryEnded ended:
                    networkIds.Add(ended.NetworkId);
                    break;
                case NewsStoryFlagged flagged:
                    networkIds.Add(flagged.NetworkId);
                    break;
                case NewsStoryFlagRemoved removed:
                    networkIds.Add(removed.NetworkId);
                    break;
                case NewsStoryRead storyRead:
                    newsReaderIds.Add(storyRead.CharacterId);
                    break;
                case BreachAlertRaised raised:
                    defenders.Add(new MessageOwner(raised.DefenderId, raised.NetworkId));
                    break;
                case BreachAlertSeen seen:
                    defenders.Add(new MessageOwner(seen.DefenderId, seen.NetworkId));
                    break;
                case HackedThingFound found:
                    defenders.Add(new MessageOwner(found.DefenderId, found.NetworkId));
                    break;
                case HackOriginFound found:
                    defenders.Add(new MessageOwner(found.DefenderId, found.NetworkId));
                    break;
            }
        }

        try
        {
            if (defenders.Count > 0)
            {
                await _notifications.AlertsChangedAsync(defenders, cancellationToken);
            }

            if (inboxIds.Count > 0)
            {
                var inboxes = await operations.LoadManyAsync<InboxDocument>(cancellationToken, inboxIds);
                owners.UnionWith(inboxes.Select(inbox => new MessageOwner(inbox.CharacterId, inbox.NetworkId)));
            }

            if (owners.Count > 0)
            {
                await _notifications.InboxChangedAsync(owners, cancellationToken);
            }

            if (storageStreamIds.Count > 0)
            {
                var storages = await operations.LoadManyAsync<StorageDocument>(cancellationToken, storageStreamIds);
                await _notifications.StorageChangedAsync(
                    [.. storages.Select(storage => new MessageOwner(storage.CharacterId, storage.NetworkId))], cancellationToken);
            }

            foreach (var (storyId, version) in edits)
            {
                var before = await operations.Events.AggregateStreamAsync<NewsStoryDocument>(storyId, version - 1,
                    token: cancellationToken);
                if (before is not null)
                {
                    networkIds.Add(before.NetworkId);
                }
            }

            if (networkIds.Count > 0 || newsReaderIds.Count > 0)
            {
                await _notifications.FeedChangedAsync(networkIds, newsReaderIds, cancellationToken);
            }
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            // A live update is only a hint to reload; a failed one must not stop the daemon.
            LogPublishFailed(failure, page.Events.Count);
        }

        return NullChangeListener.Instance;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not publish the player live updates of {EventCount} events.")]
    private partial void LogPublishFailed(Exception exception, int eventCount);
}
