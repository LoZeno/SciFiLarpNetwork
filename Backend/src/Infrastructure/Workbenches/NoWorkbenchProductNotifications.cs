using SciFiLarpNetwork.Backend.Application.Workbenches;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches;

/// <summary>Used when the host publishes no live updates, for example outside the web host.</summary>
internal sealed class NoWorkbenchProductNotifications : IWorkbenchProductNotifications
{
    public Task ProductsChangedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
