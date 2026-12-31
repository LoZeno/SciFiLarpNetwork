using JasperFx.Events.Daemon;
using JasperFx.Events.Projections;
using Marten;
using Marten.Subscriptions;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingLog;

/// <summary>
/// Tells live clients about every new entry of the hacking log. It runs in the async daemon after the transaction that also
/// wrote the inline entry, so a client that reloads on the notice always finds it. It starts from the present: entries made
/// before the host started are not announced again.
/// </summary>
internal sealed partial class HackingLogSubscription : SubscriptionBase
{
    private readonly IHackingLogNotifications _notifications;
    private readonly ILogger<HackingLogSubscription> _logger;

    public HackingLogSubscription(IHackingLogNotifications notifications, ILogger<HackingLogSubscription> logger)
    {
        _notifications = notifications;
        _logger = logger;
        Name = "HackingLogNotifications";
        IncludeType<HackingChallengeStarted>();
        IncludeType<HackingChallengeEnded>();
        IncludeType<DatapadItemHacked>();
        IncludeType<DatapadFolderRemoved>();
        IncludeType<DatapadFileRemoved>();
        IncludeType<DatapadFolderRestored>();
        IncludeType<DatapadFileRestored>();
        IncludeType<DatapadItemEncrypted>();
        IncludeType<BreachStarted>();
        IncludeType<BreachEnded>();
        IncludeType<BreachNodeOpened>();
        IncludeType<BreachItemOpened>();
        IncludeType<BreachItemCopied>();
        IncludeType<BreachStoryOpened>();
        IncludeType<BreachStoryChanged>();
        IncludeType<BreachStoryPlanted>();
        IncludeType<NewsStoryRestored>();
        IncludeType<NewsStoryChecked>();
        IncludeType<NewsStoryFlagRemoved>();
        IncludeType<InboxProtectionLevelChanged>();
        IncludeType<StorageProtectionLevelChanged>();
        IncludeType<BreachAlertRaised>();
        IncludeType<HackedThingFound>();
        IncludeType<HackOriginFound>();
        Options.SubscribeFromPresent();
    }

    /// <remarks>The notice names no entry, so one is enough for all the entries of a page.</remarks>
    public override async Task<IChangeListener> ProcessEventsAsync(EventRange page, ISubscriptionController controller,
        IDocumentOperations operations, CancellationToken cancellationToken)
    {
        if (page.Events.Count > 0)
        {
            await TryPublishAsync(cancellationToken);
        }

        return NullChangeListener.Instance;
    }

    /// <summary>A live update is only a hint to reload, so a failed one must not stop the daemon.</summary>
    private async Task TryPublishAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _notifications.EntriesAddedAsync(cancellationToken);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            LogPublishFailed(failure);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not publish the live update for the hacking log.")]
    private partial void LogPublishFailed(Exception exception);
}
