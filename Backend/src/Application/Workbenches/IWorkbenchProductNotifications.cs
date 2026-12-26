namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <summary>
/// Tells live clients that products were made, printed, handed over or cancelled. Delivery is best effort: a client
/// reloads after reconnecting.
/// </summary>
public interface IWorkbenchProductNotifications
{
    Task ProductsChangedAsync(CancellationToken cancellationToken);
}
