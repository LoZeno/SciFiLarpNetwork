using Microsoft.AspNetCore.SignalR;
using SciFiLarpNetwork.Backend.Application.Mailbox;
using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Api.PlayerLive;

/// <summary>
/// Sends each signal to the open <see cref="PlayerHub"/> connections of its characters and networks, after checking
/// each connection's session; a connection whose session ended is closed instead. A connection that cannot be checked
/// or reached is skipped, so the others still hear the signal.
/// </summary>
/// <remarks>
/// The event store builds the subscription that calls this class while it is itself being built, and the session check
/// reads that store, so the check is resolved on the first signal instead of in the constructor.
/// </remarks>
public sealed partial class SignalRPlayerNotifications(
    IHubContext<PlayerHub> hub,
    PlayerConnections connections,
    IServiceProvider services,
    ILogger<SignalRPlayerNotifications> logger) : IPlayerNotifications
{
    private PlayerSessionCheck Sessions => services.GetRequiredService<PlayerSessionCheck>();

    public Task InboxChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken) =>
        SignalAsync(PlayerHub.InboxChangedMethod,
            connection => owners.Contains(new MessageOwner(connection.CharacterId, connection.NetworkId)),
            cancellationToken);

    public Task StorageChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken) =>
        SignalAsync(PlayerHub.StorageChangedMethod,
            connection => owners.Contains(new MessageOwner(connection.CharacterId, connection.NetworkId)),
            cancellationToken);

    public Task FeedChangedAsync(IReadOnlyCollection<Guid> networkIds, IReadOnlyCollection<Guid> readerIds,
        CancellationToken cancellationToken) =>
        SignalAsync(PlayerHub.FeedChangedMethod,
            connection => networkIds.Contains(connection.NetworkId) || readerIds.Contains(connection.CharacterId),
            cancellationToken);

    public Task AlertsChangedAsync(IReadOnlyCollection<MessageOwner> owners, CancellationToken cancellationToken) =>
        SignalAsync(PlayerHub.AlertsChangedMethod,
            connection => owners.Contains(new MessageOwner(connection.CharacterId, connection.NetworkId)),
            cancellationToken);

    private async Task SignalAsync(string method, Func<PlayerConnection, bool> isAudience,
        CancellationToken cancellationToken)
    {
        foreach (var connection in connections.Current.Where(isAudience))
        {
            try
            {
                await SignalConnectionAsync(method, connection, cancellationToken);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                LogSignalFailed(failure, method, connection.Context.ConnectionId);
            }
        }
    }

    private async Task SignalConnectionAsync(string method, PlayerConnection connection, CancellationToken cancellationToken)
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not send {Method} to player connection {ConnectionId}.")]
    private partial void LogSignalFailed(Exception exception, string method, string connectionId);
}
