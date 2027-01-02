using System.Net.Sockets;
using Npgsql;
using Weasel.Core.Migrations;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>Puts the database errors an operator can solve into words, without connection details.</summary>
internal static class DatabaseStartErrors
{
    /// <param name="hasConnected">Whether the server had accepted a connection. Npgsql reports a slow statement just like a
    /// server that does not answer, and only the second one may get better by waiting.</param>
    /// <returns><see langword="null"/> for an error this does not know, which the caller leaves as it is.</returns>
    public static EventStoreStartException? Describe(Exception exception, bool hasConnected)
    {
        for (var error = exception; error is not null; error = error.InnerException)
        {
            if (DescribeOne(error, hasConnected) is { } described)
            {
                return described;
            }
        }

        return DescribeAnyOther(exception, hasConnected);
    }

    private static EventStoreStartException? DescribeOne(Exception error, bool hasConnected) => error switch
    {
        DatabaseValidationException => new EventStoreStartException(
            "The database schema is not the one this version of the backend needs. Nothing was changed. " +
            "The command 'SciFiLarpNetwork.Database check' shows what differs. Stop the backend, make a backup, then run the " +
            "command 'SciFiLarpNetwork.Database apply' and start the backend again."),
        PostgresException { SqlState: PostgresErrorCodes.InvalidPassword } =>
            new EventStoreStartException("The database server refused the user or the password of the connection string."),
        PostgresException { SqlState: PostgresErrorCodes.InvalidAuthorizationSpecification } => new EventStoreStartException(
            "The database server does not accept this connection (28000). Check that the user may log in, and that the file " +
            "pg_hba.conf of the server allows this computer, user and database, with or without TLS."),
        PostgresException { SqlState: PostgresErrorCodes.InvalidCatalogName } =>
            new EventStoreStartException("The database named in the connection string does not exist."),
        PostgresException { SqlState: PostgresErrorCodes.InsufficientPrivilege } => new EventStoreStartException(
            "The user of the connection string does not have the rights this needs. In Manual mode, run prepare-database.sql " +
            "again, or give this user its rights by hand. In Automatic mode it must own the database schema."),
        PostgresException { SqlState: PostgresErrorCodes.TooManyConnections } => new EventStoreStartException(
            "The database server has no free connection for this user (53300).", serverIsUnavailable: true),
        PostgresException postgres when IsStartingOrStopping(postgres.SqlState) => ServerUnavailable(postgres.SqlState),
        PostgresException { SqlState: PostgresErrorCodes.QueryCanceled } => StatementTimedOut(),
        NpgsqlException { InnerException: TimeoutException } when hasConnected => StatementTimedOut(),
        NpgsqlException { InnerException: TimeoutException } => ServerUnavailable(nameof(SocketError.TimedOut)),
        NpgsqlException { InnerException: SocketException socket } => ServerUnavailable(socket.SocketErrorCode.ToString()),
        NpgsqlException { InnerException: IOException lost } => ServerUnavailable(
            (lost.InnerException as SocketException)?.SocketErrorCode.ToString() ?? "ConnectionLost"),
        _ => null
    };

    /// <remarks>The text of an error before the connection is made can hold connection details; later it is about the
    /// schema, and the operator needs it to find the cause.</remarks>
    private static EventStoreStartException? DescribeAnyOther(Exception exception, bool hasConnected)
    {
        for (var error = exception; error is not null; error = error.InnerException)
        {
            switch (error)
            {
                case PostgresException postgres when hasConnected:
                    return new EventStoreStartException(
                        $"Checking or changing the database schema failed: {postgres.MessageText} ({postgres.SqlState}).");
                case PostgresException postgres:
                    return ConnectionFailed($"PostgreSQL error {postgres.SqlState}");
                case NpgsqlException { InnerException: not NpgsqlException } npgsql:
                    return ConnectionFailed((npgsql.InnerException ?? npgsql).GetType().Name);
            }
        }

        return null;
    }

    private static EventStoreStartException ConnectionFailed(string reason) => new(
        $"The connection to the database failed ({reason}). Check that the connection string holds a user and a password, and " +
        "that its other options fit the server.");

    private static EventStoreStartException ServerUnavailable(string reason) => new(
        $"The database server cannot be reached or is still starting ({reason}). Check that PostgreSQL is running, and the " +
        "host and the port of the connection string.",
        serverIsUnavailable: true);

    private static EventStoreStartException StatementTimedOut() => new(
        "Checking or changing the database schema took too long. Another program may be using the tables, or the change needs " +
        "more time than the 'Command Timeout' of the connection string allows.");

    private static bool IsStartingOrStopping(string sqlState) =>
        sqlState is PostgresErrorCodes.CannotConnectNow or PostgresErrorCodes.AdminShutdown or PostgresErrorCodes.CrashShutdown;
}
