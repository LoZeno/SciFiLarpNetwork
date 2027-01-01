using System.Net.Sockets;
using Npgsql;
using Weasel.Core.Migrations;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>Puts the database errors an operator can solve into words, without connection details.</summary>
internal static class DatabaseStartErrors
{
    /// <returns><see langword="null"/> for an error this does not know, which the caller leaves as it is.</returns>
    public static EventStoreStartException? Describe(Exception exception)
    {
        for (var error = exception; error is not null; error = error.InnerException)
        {
            if (DescribeOne(error) is { } described)
            {
                return described;
            }
        }

        return null;
    }

    private static EventStoreStartException? DescribeOne(Exception error) => error switch
    {
        DatabaseValidationException => new EventStoreStartException(
            "The database schema is not the one this version of the backend needs. Nothing was changed. " +
            "Stop the backend, make a backup, then run the command 'db-apply' and start the backend again."),
        PostgresException { SqlState: PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification } =>
            new EventStoreStartException("The database server refused the user or the password of the connection string."),
        PostgresException { SqlState: PostgresErrorCodes.InvalidCatalogName } =>
            new EventStoreStartException("The database named in the connection string does not exist."),
        PostgresException postgres when IsStartingOrStopping(postgres.SqlState) => ServerUnavailable(),
        NpgsqlException and not PostgresException when HasLostTheServer(error) => ServerUnavailable(),
        _ => null
    };

    private static EventStoreStartException ServerUnavailable() => new(
        "The database server cannot be reached or is still starting. Check that PostgreSQL is running.",
        serverIsUnavailable: true);

    private static bool IsStartingOrStopping(string sqlState) =>
        sqlState is PostgresErrorCodes.CannotConnectNow or PostgresErrorCodes.AdminShutdown or PostgresErrorCodes.CrashShutdown;

    private static bool HasLostTheServer(Exception error) =>
        error.InnerException is SocketException or IOException or TimeoutException;
}
