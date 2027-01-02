using Marten;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

internal sealed class EventStoreSchema(IDocumentStore documentStore, EventStoreSettings settings) : IEventStoreSchema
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

    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        await using var connection = documentStore.Storage.Database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
    }

    // Applying changes ignores AutoCreate.None, so the mode is decided here and not left to Marten.
    private Task ApplyOrCheckAsync(CancellationToken cancellationToken) =>
        settings.SchemaChanges == SchemaChanges.Automatic
            ? documentStore.Storage.ApplyAllConfiguredChangesToDatabaseAsync()
            : documentStore.Storage.Database.AssertDatabaseMatchesConfigurationAsync(cancellationToken);
}
