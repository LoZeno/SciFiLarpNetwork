using JasperFx.Events.Daemon;
using JasperFx.Events.Projections;
using Marten;
using Marten.Subscriptions;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>
/// Tells live clients about every committed product change. It runs in the async daemon after the change's transaction,
/// which also wrote the inline <c>WorkbenchProductDocument</c>, so a client that reloads on the notice always finds the
/// change. It starts from the present: changes made before the host started are not announced again.
/// </summary>
internal sealed partial class WorkbenchProductSubscription : SubscriptionBase
{
    private readonly IWorkbenchProductNotifications _notifications;
    private readonly ILogger<WorkbenchProductSubscription> _logger;

    public WorkbenchProductSubscription(IWorkbenchProductNotifications notifications, ILogger<WorkbenchProductSubscription> logger)
    {
        _notifications = notifications;
        _logger = logger;
        Name = "WorkbenchProductNotifications";
        IncludeType<WorkbenchProductMade>();
        IncludeType<WorkbenchProductPrinted>();
        IncludeType<WorkbenchProductHandedOver>();
        IncludeType<WorkbenchProductCancelled>();
        Options.SubscribeFromPresent();
    }

    /// <remarks>The notice names no product, so one is enough for all the changes of a page.</remarks>
    public override async Task<IChangeListener> ProcessEventsAsync(
        EventRange page,
        ISubscriptionController controller,
        IDocumentOperations operations,
        CancellationToken cancellationToken)
    {
        if (page.Events.Count == 0)
        {
            return NullChangeListener.Instance;
        }

        try
        {
            await _notifications.ProductsChangedAsync(cancellationToken);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            // A live update is only a hint to reload; a failed one must not stop the daemon.
            LogPublishFailed(failure);
        }

        return NullChangeListener.Instance;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not publish the live update for workbench products.")]
    private partial void LogPublishFailed(Exception exception);
}
