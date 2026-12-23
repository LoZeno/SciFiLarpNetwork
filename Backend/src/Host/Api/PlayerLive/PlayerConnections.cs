using System.Collections.Concurrent;

namespace SciFiLarpNetwork.Backend.Api.PlayerLive;

/// <summary>The open connections of <see cref="PlayerHub"/> on this server.</summary>
public sealed class PlayerConnections
{
    private readonly ConcurrentDictionary<string, PlayerConnection> open = new(StringComparer.Ordinal);

    public void Add(PlayerConnection connection) => open[connection.Context.ConnectionId] = connection;

    public void Remove(string connectionId) => open.TryRemove(connectionId, out _);

    public IReadOnlyList<PlayerConnection> Current => [.. open.Values];

    /// <summary>Closes the connection and forgets it, so no later signal reaches it.</summary>
    public void Close(PlayerConnection connection)
    {
        Remove(connection.Context.ConnectionId);
        connection.Context.Abort();
    }
}
