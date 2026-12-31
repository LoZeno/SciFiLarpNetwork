using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace SciFiLarpNetwork.Backend.Api.PlayerLive;

/// <summary>
/// Live updates for signed-in players (WEBFORM-33), apart from the administrator <c>MessageHub</c>. The connection
/// authenticates with the device and character session cookies, and hears only bare <see cref="InboxChangedMethod"/>,
/// <see cref="StorageChangedMethod"/>, <see cref="FeedChangedMethod"/> and <see cref="AlertsChangedMethod"/> signals for its own
/// character and network, with no arguments, plus one of each as soon as it is registered. Clients only listen. The server closes the connection once the character session ends
/// for any reason: it checks the session before each signal and at least once a minute.
/// </summary>
[AllowAnonymous]
public sealed class PlayerHub(PlayerConnections connections, PlayerSessionCheck sessions) : Hub
{
    /// <summary>The hub's address below the application's path base.</summary>
    public const string Path = "/api/v1/device/live";

    public const string InboxChangedMethod = "inboxChanged";

    public const string StorageChangedMethod = "storageChanged";

    public const string FeedChangedMethod = "feedChanged";

    public const string AlertsChangedMethod = "alertsChanged";

    public override async Task OnConnectedAsync()
    {
        var connection = Context.GetHttpContext() is { } http
            ? await sessions.ConnectAsync(Context, http.Request, Context.ConnectionAborted)
            : null;
        if (connection is null)
        {
            throw new HubException("The character session ended.");
        }

        connections.Add(connection);

        // The client may read the feed, the mailbox, the Storage or the alerts before this registration; a change committed in between would then
        // go unheard, so one signal of each now makes it read again once every later signal reaches it.
        await Clients.Caller.SendAsync(FeedChangedMethod, Context.ConnectionAborted);
        await Clients.Caller.SendAsync(StorageChangedMethod, Context.ConnectionAborted);
        await Clients.Caller.SendAsync(AlertsChangedMethod, Context.ConnectionAborted);
        await Clients.Caller.SendAsync(InboxChangedMethod, Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
