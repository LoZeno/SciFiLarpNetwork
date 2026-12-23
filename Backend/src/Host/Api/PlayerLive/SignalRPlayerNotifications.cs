using Microsoft.AspNetCore.SignalR;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Api.PlayerLive;

/// <summary>
/// Sends each signal to the open <see cref="PlayerHub"/> connections of its characters and networks, after checking
/// each connection's session; a connection whose session ended is closed instead.
/// </summary>
/// <remarks>
/// The event store builds the subscription that calls this class while it is itself being built, and the session check
/// reads that store, so the check is resolved on the first signal instead of in the constructor.
/// </remarks>
public sealed class SignalRPlayerNotifications(
    IHubContext<PlayerHub> hub,
    PlayerConnections connections,
    IServiceProvider services) : IPlayerNotifications
{
    private PlayerSessionCheck Sessions => services.GetRequiredService<PlayerSessionCheck>();

    public Task InboxChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken) =>
        SignalAsync(PlayerHub.InboxChangedMethod,
            connection => owners.Contains(new MessageOwner(connection.CharacterId, connection.NetworkId)),
            cancellationToken);

    public Task FeedChangedAsync(IReadOnlyCollection<Guid> networkIds, CancellationToken cancellationToken) =>
        SignalAsync(PlayerHub.FeedChangedMethod, connection => networkIds.Contains(connection.NetworkId), cancellationToken);

    private async Task SignalAsync(string method, Func<PlayerConnection, bool> isAudience,
        CancellationToken cancellationToken)
    {
        foreach (var connection in connections.Current.Where(isAudience))
        {
            if (await Sessions.IsCurrentAsync(connection, cancellationToken))
            {
                await hub.Clients.Client(connection.Context.ConnectionId).SendAsync(method, cancellationToken);
            }
            else
            {
                connections.Close(connection);
            }
        }
    }
}
