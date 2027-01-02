using Marten;
using Microsoft.Extensions.Logging;
using Npgsql;
using Weasel.Core.Migrations;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

internal sealed partial class EventStoreSchema(
    IDocumentStore documentStore,
    EventStoreSettings settings,
    ILogger<EventStoreSchema> logger) : IEventStoreSchema
{
    private static readonly SemaphoreSlim PreparationLock = new(1, 1);

    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        await PreparationLock.WaitAsync(cancellationToken);
        var hasConnected = false;
        try
        {
            await ConnectAsync(cancellationToken);
            hasConnected = true;
            await ApplyOrCheckAsync(cancellationToken);
        }
        // Npgsql and PostgreSQL report a stopped statement in several ways, some of them just like a time-out.
        catch (Exception exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("The start was stopped.", exception, cancellationToken);
        }
        catch (Exception exception) when (DatabaseStartErrors.Describe(exception, hasConnected) is { } described)
        {
            throw described;
        }
        finally
        {
            PreparationLock.Release();
        }
    }

    public async Task EnsureChangesAreAllowedAsync(CancellationToken cancellationToken)
    {
        var hasConnected = false;
        try
        {
            await using var connection = documentStore.Storage.Database.CreateConnection();
            await connection.OpenAsync(cancellationToken);
            hasConnected = true;
            if (!await MayCreateTablesAsync(connection, cancellationToken))
            {
                throw new EventStoreStartException(
                    $"The user of ConnectionStrings:{settings.ConnectionName} may not change the database schema. Nothing was " +
                    $"changed. Set ConnectionStrings:{EventStoreSettings.MaintenanceConnection} to the connection string of the " +
                    "maintenance user, only in the shell that runs this command.");
            }

            if (!await OwnsSchemaAsync(connection, cancellationToken))
            {
                LogAnotherOwner();
            }
        }
        catch (Exception exception) when (DatabaseStartErrors.Describe(exception, hasConnected) is { } described)
        {
            throw described;
        }
    }

    /// <remarks>Without the schema 'public', the command creates it first, which is a right on the database.</remarks>
    private static async Task<bool> MayCreateTablesAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            """
            SELECT coalesce(
                (SELECT has_schema_privilege(oid, 'CREATE') FROM pg_namespace WHERE nspname = 'public'),
                has_database_privilege(current_database(), 'CREATE'))
            """, connection);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    /// <remarks>By default the schema belongs to the role 'pg_database_owner', which stands for the owner of the database.</remarks>
    private static async Task<bool> OwnsSchemaAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            """
            SELECT NOT EXISTS (
                SELECT FROM pg_namespace JOIN pg_database ON datname = current_database()
                WHERE nspname = 'public'
                    AND current_user <> pg_get_userbyid(
                        CASE WHEN nspowner = 'pg_database_owner'::regrole THEN datdba ELSE nspowner END))
            """, connection);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            await documentStore.Storage.Database.AssertDatabaseMatchesConfigurationAsync(cancellationToken);
        }
        catch (DatabaseValidationException)
        {
            if (await LacksRightsOnTablesAsync(cancellationToken))
            {
                throw new EventStoreStartException(
                    $"The user of ConnectionStrings:{settings.ConnectionName} has no rights on the tables of the database, so the " +
                    "schema cannot be checked. Run prepare-database.sql again, or give this user its rights by hand.");
            }

            throw;
        }
    }

    /// <summary>Whether the check failed for a table that exists but is hidden from this user.</summary>
    private async Task<bool> LacksRightsOnTablesAsync(CancellationToken cancellationToken)
    {
        await using var connection = documentStore.Storage.Database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            SELECT EXISTS (
                SELECT FROM pg_class
                WHERE relnamespace = to_regnamespace('public') AND relkind IN ('r', 'p') AND starts_with(relname, 'mt_')
                    AND NOT has_table_privilege(oid, 'SELECT'))
            """, connection);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        await using var connection = documentStore.Storage.Database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
    }

    // Applying changes ignores AutoCreate.None, so the mode is decided here and not left to Marten.
    private Task ApplyOrCheckAsync(CancellationToken cancellationToken) =>
        settings.SchemaChanges == SchemaChanges.Automatic
            ? documentStore.Storage.ApplyAllConfiguredChangesToDatabaseAsync()
            : CheckAsync(cancellationToken);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The schema 'public' belongs to another user than the one of this command, who will own the new tables. " +
                  "If the backend has no rights on them, run prepare-database.sql again.")]
    private partial void LogAnotherOwner();
}
