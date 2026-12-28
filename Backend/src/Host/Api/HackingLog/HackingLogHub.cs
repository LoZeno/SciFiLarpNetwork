using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace SciFiLarpNetwork.Backend.Api.HackingLog;

/// <summary>
/// Live updates of the hacking log for readers and administrators. Clients only listen: the hub sends
/// <see cref="EntriesAddedMethod"/> without details, and the client reloads what it shows. A connection closes when its
/// administrator session expires.
/// </summary>
[Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
public sealed class HackingLogHub : Hub
{
    /// <summary>The hub's address below the application's path base.</summary>
    public const string Path = "/api/v1/hacking-log/live";

    /// <summary>The client method called after the log got new entries.</summary>
    public const string EntriesAddedMethod = "entriesAdded";

    /// <remarks>
    /// The client reads the log before it is registered here, so an entry made in between would go unheard. One notice now
    /// makes it read the log again.
    /// </remarks>
    public override async Task OnConnectedAsync()
    {
        await base.OnConnectedAsync();
        await Clients.Caller.SendAsync(EntriesAddedMethod, Context.ConnectionAborted);
    }
}
