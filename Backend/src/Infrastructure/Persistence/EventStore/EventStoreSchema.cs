using Marten;
using Microsoft.Extensions.Logging;
using Npgsql;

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

    public async Task EnsureCommandCanRunAsync(CommandRight right, CancellationToken cancellationToken)
    {
        var hasConnected = false;
        try
        {
            await using var connection = documentStore.Storage.Database.CreateConnection();
            await connection.OpenAsync(cancellationToken);
            hasConnected = true;
            if (right == CommandRight.ChangeSchema)
            {
                await EnsureChangesAreAllowedAsync(connection, cancellationToken);
            }
            else if (right == CommandRight.EmptyTables && !await MayEmptyTablesAsync(connection, cancellationToken))
            {
                throw new EventStoreStartException(
                    "This command empties tables, which needs the maintenance user. Nothing was changed. Set " +
                    $"ConnectionStrings:{settings.ConnectionName} to the connection string of that user, only in the shell that " +
                    "runs this command.");
            }
        }
        catch (Exception exception) when (DatabaseStartErrors.Describe(exception, hasConnected) is { } described)
        {
            throw described;
        }
    }

    private async Task EnsureChangesAreAllowedAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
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

    private static async Task<bool> MayEmptyTablesAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            """
            SELECT NOT EXISTS (
                SELECT FROM pg_class
                WHERE relnamespace = to_regnamespace('public') AND relkind IN ('r', 'p') AND starts_with(relname, 'mt_')
                    AND NOT has_table_privilege(oid, 'TRUNCATE'))
            """, connection);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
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

    /// <remarks>PostgreSQL hides parts of the schema from a user without all its rights, so the check of the schema would name
    /// the wrong cause. With only some of them missing it would even pass, and the backend would fail later.</remarks>
    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        if (await LacksRightsAsync(cancellationToken))
        {
            throw new EventStoreStartException(
                $"The user of ConnectionStrings:{settings.ConnectionName} lacks rights on the schema 'public', or on its " +
                "tables, sequences or functions. Run prepare-database.sql again, or give this user its rights by hand.");
        }

        await documentStore.Storage.Database.AssertDatabaseMatchesConfigurationAsync(cancellationToken);
    }

    private async Task<bool> LacksRightsAsync(CancellationToken cancellationToken)
    {
        await using var connection = documentStore.Storage.Database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            SELECT NOT coalesce(has_schema_privilege(to_regnamespace('public'), 'USAGE'), true)
            OR EXISTS (
                SELECT FROM pg_proc
                WHERE pronamespace = to_regnamespace('public') AND starts_with(proname, 'mt_')
                    AND NOT has_function_privilege(oid, 'EXECUTE'))
            OR EXISTS (
                SELECT FROM pg_class
                WHERE relnamespace = to_regnamespace('public') AND starts_with(relname, 'mt_')
                    AND CASE
                        WHEN relkind IN ('r', 'p') THEN NOT (
                            has_table_privilege(oid, 'SELECT') AND has_table_privilege(oid, 'INSERT')
                            AND has_table_privilege(oid, 'UPDATE') AND has_table_privilege(oid, 'DELETE'))
                        WHEN relkind = 'S' THEN NOT (
                            has_sequence_privilege(oid, 'USAGE') AND has_sequence_privilege(oid, 'SELECT'))
                        ELSE false
                    END)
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
