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

    /// <remarks>PostgreSQL hides parts of the schema from a user without all its rights, so the check of the schema would name
    /// the wrong cause. With only some of them missing it would even pass, and the backend would fail later.</remarks>
    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        if (await LacksRightsAsync(cancellationToken))
        {
            throw new EventStoreStartException(
                $"The user of ConnectionStrings:{EventStoreSettings.RuntimeConnection} lacks rights on the schema 'public', or on its " +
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
}
