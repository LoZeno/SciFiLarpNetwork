using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <summary>
/// Live updates of the workbench products for readers and administrators. Clients only listen: the hub sends
/// <see cref="ProductsChangedMethod"/> without details, and the client reloads the page it shows. A connection closes when
/// its administrator session expires.
/// </summary>
[Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
public sealed class WorkbenchProductHub : Hub
{
    /// <summary>The hub's address below the application's path base.</summary>
    public const string Path = "/api/v1/workbench-products/live";

    /// <summary>The client method called after products were made, printed, handed over or cancelled.</summary>
    public const string ProductsChangedMethod = "productsChanged";

    /// <remarks>
    /// The client reads the products before it is registered here, so a change made in between would go unheard. One notice now
    /// makes it read them again.
    /// </remarks>
    public override async Task OnConnectedAsync()
    {
        await base.OnConnectedAsync();
        await Clients.Caller.SendAsync(ProductsChangedMethod, Context.ConnectionAborted);
    }
}
