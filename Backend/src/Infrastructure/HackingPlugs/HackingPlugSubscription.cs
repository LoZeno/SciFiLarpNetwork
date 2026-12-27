using JasperFx.Events.Daemon;
using JasperFx.Events.Projections;
using Marten;
using Marten.Subscriptions;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

/// <summary>
/// Tells live clients about every committed plug change and use. It runs in the async daemon after the change's
/// transaction, which also wrote the inline plug and history documents, so a client that reloads on the notice always finds
/// the change. It starts from the present: changes made before the host started are not announced again.
/// </summary>
internal sealed partial class HackingPlugSubscription : SubscriptionBase
{
    private readonly IHackingPlugNotifications _notifications;
    private readonly ILogger<HackingPlugSubscription> _logger;

    public HackingPlugSubscription(IHackingPlugNotifications notifications, ILogger<HackingPlugSubscription> logger)
    {
        _notifications = notifications;
        _logger = logger;
        Name = "HackingPlugNotifications";
        IncludeType<HackingPlugCreated>();
        IncludeType<HackingPlugDetailsChanged>();
        IncludeType<HackingPlugCodeRegenerated>();
        IncludeType<HackingPlugUsed>();
        IncludeType<HackingPlugArchived>();
        IncludeType<HackingPlugUnarchived>();
        Options.SubscribeFromPresent();
    }

    /// <remarks>The notice names no plug, so one is enough for all the changes of a page.</remarks>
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
            await _notifications.PlugsChangedAsync(cancellationToken);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            LogPublishFailed(failure);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not publish the live update for hacking plugs.")]
    private partial void LogPublishFailed(Exception exception);
}
