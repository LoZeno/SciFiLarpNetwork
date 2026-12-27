using Marten.Exceptions;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// Tells a save that PostgreSQL refused, so nothing was written, from one whose answer was lost, which may have been
/// committed.
/// </summary>
internal static class SaveRefusals
{
    /// <returns>PostgreSQL's SQL state, or <see langword="null"/> when PostgreSQL did not answer.</returns>
    public static string? FindRefusalState(this Exception exception) =>
        exception is NpgsqlException or MartenCommandException
            ? (exception as PostgresException ?? exception.InnerException as PostgresException)?.SqlState
            : null;
}
