using JasperFx.Events.Projections;
using Marten;
using Npgsql;
using Weasel.Core.Migrations;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

internal sealed class EventStoreMaintenance(IDocumentStore documentStore) : IEventStoreMaintenance
{
    private const string UseTheMaintenanceUser =
        "Nothing was changed. Use the maintenance user in ConnectionStrings:" + EventStoreSettings.MaintenanceConnection + ".";

    /// <summary>Long enough for the events of many games; Marten's command line stops after five minutes by itself.</summary>
    private static readonly TimeSpan RebuildLimit = TimeSpan.FromHours(4);

    /// <remarks>A live projection is never stored, so there is nothing to rebuild.</remarks>
    public IReadOnlyList<string> Projections { get; } =
    [
        .. ((StoreOptions)documentStore.Options).Projections.All
            .Where(projection => projection.Lifecycle != ProjectionLifecycle.Live)
            .Select(projection => projection.Name)
            .Order(StringComparer.Ordinal)
    ];

    public Task EnsureSchemaIsUpToDateAsync(CancellationToken cancellationToken) =>
        WithConnectionAsync(async _ =>
        {
            await documentStore.Storage.Database.AssertDatabaseMatchesConfigurationAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public Task<string?> FindDifferencesAsync(CancellationToken cancellationToken) =>
        WithConnectionAsync<string?>(async _ =>
        {
            try
            {
                await documentStore.Storage.Database.AssertDatabaseMatchesConfigurationAsync(cancellationToken);
                return null;
            }
            catch (DatabaseValidationException exception)
            {
                return exception.Message;
            }
        }, cancellationToken);

    public Task<bool> ApplyAsync(CancellationToken cancellationToken) =>
        WithConnectionAsync(async connection =>
        {
            if (!await MayCreateTablesAsync(connection, cancellationToken))
            {
                throw new EventStoreStartException(
                    $"The user of this command may not change the database schema. {UseTheMaintenanceUser}");
            }

            await documentStore.Storage.ApplyAllConfiguredChangesToDatabaseAsync();
            return await OwnsSchemaAsync(connection, cancellationToken);
        }, cancellationToken);

    public async Task EnsureCanRebuildAsync(IReadOnlyList<string> projections, CancellationToken cancellationToken)
    {
        if (projections.Except(Projections, StringComparer.Ordinal).ToList() is { Count: > 0 } unknown)
        {
            throw new EventStoreStartException(
                $"There is no projection named {string.Join(", ", unknown)}. Nothing was changed. The projections are: " +
                $"{string.Join(", ", Projections)}.");
        }

        if (!await WithConnectionAsync(connection => MayEmptyTablesAsync(connection, cancellationToken), cancellationToken))
        {
            throw new EventStoreStartException(
                $"The user of this command may not empty tables, which a rebuild does first. {UseTheMaintenanceUser}");
        }

        await EnsureSchemaIsUpToDateAsync(cancellationToken);
    }

    public async Task RebuildAsync(string projection, CancellationToken cancellationToken)
    {
        try
        {
            using var daemon = await documentStore.BuildProjectionDaemonAsync();
            await daemon.RebuildProjectionAsync(projection, RebuildLimit, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new EventStoreStartException(
                $"Rebuilding {projection} failed, so it is not complete: {exception.GetBaseException().Message} " +
                "Solve this and rebuild it again before you start the backend.");
        }
    }

    /// <summary>Connects first, so an error of the connection is told from one of the work.</summary>
    private async Task<T> WithConnectionAsync<T>(Func<NpgsqlConnection, Task<T>> work, CancellationToken cancellationToken)
    {
        var hasConnected = false;
        try
        {
            await using var connection = documentStore.Storage.Database.CreateConnection();
            await connection.OpenAsync(cancellationToken);
            hasConnected = true;
            return await work(connection);
        }
        catch (Exception exception) when (DatabaseStartErrors.Describe(exception, hasConnected) is { } described)
        {
            throw described;
        }
    }

    private static Task<bool> MayEmptyTablesAsync(NpgsqlConnection connection, CancellationToken cancellationToken) =>
        IsTrueAsync(
            """
            SELECT NOT EXISTS (
                SELECT FROM pg_class
                WHERE relnamespace = to_regnamespace('public') AND relkind IN ('r', 'p') AND starts_with(relname, 'mt_')
                    AND NOT has_table_privilege(oid, 'TRUNCATE'))
            """, connection, cancellationToken);

    /// <remarks>Without the schema 'public', the command creates it first, which is a right on the database.</remarks>
    private static Task<bool> MayCreateTablesAsync(NpgsqlConnection connection, CancellationToken cancellationToken) =>
        IsTrueAsync(
            """
            SELECT coalesce(
                (SELECT has_schema_privilege(oid, 'CREATE') FROM pg_namespace WHERE nspname = 'public'),
                has_database_privilege(current_database(), 'CREATE'))
            """, connection, cancellationToken);

    /// <remarks>By default the schema belongs to the role 'pg_database_owner', which stands for the owner of the database.</remarks>
    private static Task<bool> OwnsSchemaAsync(NpgsqlConnection connection, CancellationToken cancellationToken) =>
        IsTrueAsync(
            """
            SELECT NOT EXISTS (
                SELECT FROM pg_namespace JOIN pg_database ON datname = current_database()
                WHERE nspname = 'public'
                    AND current_user <> pg_get_userbyid(
                        CASE WHEN nspowner = 'pg_database_owner'::regrole THEN datdba ELSE nspowner END))
            """, connection, cancellationToken);

    private static async Task<bool> IsTrueAsync(string query, NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(query, connection);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }
}
