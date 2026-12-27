using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <summary>
/// Live updates of the hacking plugs for readers and administrators. Clients only listen: the hub sends
/// <see cref="PlugsChangedMethod"/> without details, and the client reloads what it shows. A connection closes when its
/// administrator session expires.
/// </summary>
[Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
public sealed class HackingPlugHub : Hub
{
    /// <summary>The hub's address below the application's path base.</summary>
    public const string Path = "/api/v1/hacking-plugs/live";

    /// <summary>The client method called after plugs were made, changed, printed, archived or used.</summary>
    public const string PlugsChangedMethod = "plugsChanged";

    /// <remarks>
    /// The client reads the plugs before it is registered here, so a change made in between would go unheard. One notice now
    /// makes it read them again.
    /// </remarks>
    public override async Task OnConnectedAsync()
    {
        await base.OnConnectedAsync();
        await Clients.Caller.SendAsync(PlugsChangedMethod, Context.ConnectionAborted);
    }
}
