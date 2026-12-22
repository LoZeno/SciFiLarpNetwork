using System.Globalization;
using JasperFx.Events;
using Marten;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// Takes a stream's row lock with a bounded wait, so a lock held too long fails the waiting statement with
/// <c>55P03</c> instead of holding the request. The bound is set only on the transaction of the session that takes the
/// lock, so it covers that save's statements until it commits; start-up schema changes and every other session keep
/// PostgreSQL's unbounded wait.
/// </summary>
internal sealed class StreamLocks(int lockTimeoutMilliseconds)
{
    public const string LockTimeoutSetting = "EventStore:LockTimeoutMilliseconds";
    private const int DefaultLockTimeoutMilliseconds = 5000;

    /// <summary>Reads <c>EventStore:LockTimeoutMilliseconds</c>; a value that is not a positive whole number stops the server at start-up.</summary>
    public static StreamLocks FromConfiguration(IConfiguration configuration)
    {
        var value = configuration[LockTimeoutSetting];
        if (string.IsNullOrWhiteSpace(value))
        {
            return new StreamLocks(DefaultLockTimeoutMilliseconds);
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds) && milliseconds > 0
            ? new StreamLocks(milliseconds)
            : throw new InvalidOperationException(
                $"The setting {LockTimeoutSetting} must be a whole number of milliseconds above 0; it is '{value}'.");
    }

    /// <summary>
    /// <c>FetchForExclusiveWriting</c>, after bounding the lock wait of the session's transaction, which this begins.
    /// </summary>
    public async Task<IEventStream<T>> FetchForExclusiveWritingAsync<T>(IDocumentSession session, Guid streamId,
        CancellationToken cancellationToken) where T : class
    {
        var connection = await session.GetConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("select set_config('lock_timeout', $1, true)", connection);
        command.Parameters.Add(new NpgsqlParameter
        {
            Value = string.Create(CultureInfo.InvariantCulture, $"{lockTimeoutMilliseconds}ms"),
        });
        await command.ExecuteNonQueryAsync(cancellationToken);
        return await session.Events.FetchForExclusiveWriting<T>(streamId, cancellationToken);
    }
}
