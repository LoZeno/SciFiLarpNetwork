using Marten;
using Marten.Events.Daemon.Coordination;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>
/// The PostgreSQL database of one test host. Each test host gets its own, so test collections run side by side
/// without sharing data or projection daemons. A database is named after the base test database and a number, is
/// created when missing, and is kept for the next run, which empties it before its host starts.
/// </summary>
/// <remarks>
/// With <c>SCIFILARP_TESTS_TWO_USERS</c> set to <c>true</c>, every host runs as in production: in <c>Manual</c> mode, as the
/// runtime user, on a schema the maintenance user applied. Without it, the superuser does everything.
/// </remarks>
public sealed class TestDatabase
{
    private static readonly SemaphoreSlim Creating = new(1, 1);
    private static int lastNumber;

    private static readonly bool HasTwoUsers = Environment.GetEnvironmentVariable("SCIFILARP_TESTS_TWO_USERS") == "true";

    private readonly string administratorConnection;
    private ServiceProvider? maintenance;

    private TestDatabase(string connectionString)
    {
        administratorConnection = HasTwoUsers
            ? new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString
            : connectionString;
        ConnectionString = HasTwoUsers ? DatabaseUsers.ConnectAs(DatabaseUsers.Runtime, connectionString) : connectionString;
    }

    /// <summary>The base test database, from <c>ConnectionStrings__EventStore</c>; it must already exist.</summary>
    /// <remarks>The default is an address and not <c>localhost</c>, for which Windows first tries IPv6: with PostgreSQL in
    /// Docker on IPv4 only, each new connection then waits two seconds.</remarks>
    public static string BaseConnectionString =>
        Environment.GetEnvironmentVariable("ConnectionStrings__EventStore") ??
        "Host=127.0.0.1;Port=5432;Database=scifilarnetwork_tests;Username=postgres;Password=postgres"; // NOSONAR S2068: local throwaway test database default

    public string ConnectionString { get; }

    /// <summary>A database no other test host of this run uses, with a pool sized by <see cref="MaxConnections"/>.</summary>
    public static TestDatabase Next()
    {
        var builder = new NpgsqlConnectionStringBuilder(BaseConnectionString);
        builder.Database = $"{builder.Database}_{Interlocked.Increment(ref lastNumber)}";
        builder.MaxPoolSize = MaxConnections;
        return new TestDatabase(builder.ConnectionString);
    }

    /// <summary>Points a host at this database, as its environment would.</summary>
    public void Configure(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:EventStore", ConnectionString);
        if (HasTwoUsers)
        {
            builder.UseSetting("EventStore:SchemaChanges", "Manual");
        }
    }

    /// <summary>With two users, the rest is for the superuser and the maintenance user, who connect beside the hosts.</summary>
    private static readonly int ConnectionBudget = HasTwoUsers ? 60 : 90;

    /// <summary>
    /// Hosts that can run beside one host per collection: <c>ApiApplicationFactory</c> and a host a test builds with
    /// <c>WithWebHostBuilder</c>, in the Api collection, and one such host in each of the NetworkSignIn, Storages
    /// and BreachAlerts collections.
    /// </summary>
    private const int ExtraHosts = 5;

    /// <summary>Matches <c>maxParallelThreads: "0.5x"</c> in xunit.runner.json, rounded up.</summary>
    private static readonly int ParallelCollections = (Environment.ProcessorCount + 1) / 2;

    /// <summary>
    /// Shares <see cref="ConnectionBudget"/>, under PostgreSQL's default limit of 100, among every host that can run at
    /// once, whatever the core count: with one user 6 each on up to 20 logical processors, fewer above, never below 3
    /// (enough for a host, as measured). Below 3, at more than 54 logical processors, lower <c>maxParallelThreads</c>.
    /// </summary>
    private static readonly int MaxConnections = Math.Clamp(ConnectionBudget / (ParallelCollections + ExtraHosts), 3, 6);

    /// <summary>Leaves the database without data, also when a past run left some. Call it before the host starts.</summary>
    /// <remarks>
    /// A server that starts ends the breaches and challenges that are over. With those of a past run it would do so while
    /// the fixture empties the same tables, and PostgreSQL then stops one of the two (40P01). One database is handled at a
    /// time, because PostgreSQL refuses to copy its template database for two at once.
    /// </remarks>
    /// <param name="configureServices">What the host adds to its services, when that can add to the schema.</param>
    public async Task CreateOrEmptyAsync(Action<IServiceCollection>? configureServices = null)
    {
        if (!await CreateAsync(new NpgsqlConnectionStringBuilder(administratorConnection).Database!))
        {
            await EmptyAsync();
        }

        if (HasTwoUsers)
        {
            await DatabaseUsers.GiveRightsAsync(administratorConnection);
            maintenance = TwoUserDatabase.Services(
                new NpgsqlConnectionStringBuilder(DatabaseUsers.ConnectAs(DatabaseUsers.Maintenance, administratorConnection))
                {
                    Pooling = false
                }.ConnectionString, configureServices);
            await maintenance.GetRequiredService<IDocumentStore>().Storage.ApplyAllConfiguredChangesToDatabaseAsync();
        }
    }

    /// <summary>Deletes all data while the host runs. The runtime user may not truncate a table, so the maintenance user does.</summary>
    public async Task ResetAsync(IServiceProvider services)
    {
        if (maintenance is null)
        {
            await services.ResetAllMartenDataAsync();
            return;
        }

        var projections = services.GetRequiredService<IProjectionCoordinator>();
        await projections.PauseAsync();
        await maintenance.GetRequiredService<IDocumentStore>().Advanced.ResetAllData();
        await projections.ResumeAsync();
    }

    /// <summary>Rebuilds a projection while the host runs, as the user that may: rebuilding truncates its tables.</summary>
    public async Task RebuildAsync<TProjection>(IServiceProvider services, CancellationToken cancellationToken)
    {
        if (maintenance is null)
        {
            await services.GetRequiredService<IProjectionCoordinator>().DaemonForMainDatabase()
                .RebuildProjectionAsync<TProjection>(cancellationToken);
            return;
        }

        using var daemon = await maintenance.GetRequiredService<IDocumentStore>().BuildProjectionDaemonAsync();
        await daemon.RebuildProjectionAsync<TProjection>(cancellationToken);
    }

    /// <returns>Whether the database did not exist yet.</returns>
    public static async Task<bool> CreateAsync(string name)
    {
        await Creating.WaitAsync();
        try
        {
            await using var connection = new NpgsqlConnection(BaseConnectionString);
            await connection.OpenAsync();
            await using var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = $1", connection)
            {
                Parameters = { new NpgsqlParameter { Value = name } }
            };
            if (await exists.ExecuteScalarAsync() is not null)
            {
                return false;
            }

            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection); // NOSONAR S2077: the tests build the name
            await create.ExecuteNonQueryAsync();
            return true;
        }
        finally
        {
            Creating.Release();
        }
    }

    private async Task EmptyAsync()
    {
        await using var connection = new NpgsqlConnection(administratorConnection);
        await connection.OpenAsync();
        await using var empty = new NpgsqlCommand(
            """
            DO $$
            DECLARE tables text;
            BEGIN
                SELECT string_agg(format('%I.%I', schemaname, tablename), ', ') INTO tables
                FROM pg_tables WHERE schemaname = 'public';
                IF tables IS NOT NULL THEN EXECUTE 'TRUNCATE ' || tables; END IF;
            END $$
            """, connection);
        await empty.ExecuteNonQueryAsync();
    }
}
