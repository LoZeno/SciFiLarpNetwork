using Marten.Exceptions;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// Tells a save that PostgreSQL refused, so nothing was written, from one that may have been committed: its answer was
/// lost, or PostgreSQL ended the connection meanwhile. Marten does not retry a commit after these SQL states either
/// ("Committing a unit of work is retried differently").
/// </summary>
internal static class SaveRefusals
{
    private const string ConnectionExceptionClass = "08";
    private const string IdleSessionTimeout = "57P05";

    /// <returns>PostgreSQL's SQL state, or <see langword="null"/> when the save may have been committed.</returns>
    public static string? FindRefusalState(this Exception exception) =>
        exception is NpgsqlException or MartenCommandException
        && (exception as PostgresException ?? exception.InnerException as PostgresException)?.SqlState is { } sqlState
        && !LeavesTheOutcomeUnknown(sqlState)
            ? sqlState
            : null;

    private static bool LeavesTheOutcomeUnknown(string sqlState) =>
        sqlState.StartsWith(ConnectionExceptionClass, StringComparison.Ordinal)
        || sqlState is PostgresErrorCodes.AdminShutdown
            or PostgresErrorCodes.CrashShutdown
            or PostgresErrorCodes.QueryCanceled
            or PostgresErrorCodes.StatementCompletionUnknown
            or IdleSessionTimeout;
}
