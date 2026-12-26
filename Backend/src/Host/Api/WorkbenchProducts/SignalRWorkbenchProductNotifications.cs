using Microsoft.AspNetCore.SignalR;
using SciFiLarpNetwork.Backend.Application.Workbenches;

namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <summary>Sends each notice to every connection of <see cref="WorkbenchProductHub"/>, which only readers and administrators can open.</summary>
public sealed class SignalRWorkbenchProductNotifications(IHubContext<WorkbenchProductHub> hub) : IWorkbenchProductNotifications
{
    public Task ProductsChangedAsync(CancellationToken cancellationToken) =>
        hub.Clients.All.SendAsync(WorkbenchProductHub.ProductsChangedMethod, cancellationToken);
}
