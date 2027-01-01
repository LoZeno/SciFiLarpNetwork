using Npgsql;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>
/// The PostgreSQL database of one test host. Each test host gets its own, so test collections run side by side
/// without sharing data or projection daemons. A database is named after the base test database and a number, is
/// created when missing, and is kept for the next run, which empties it before its host starts.
/// </summary>
public sealed class TestDatabase
{
    private static readonly SemaphoreSlim Creating = new(1, 1);
    private static int lastNumber;

    private TestDatabase(string connectionString) => ConnectionString = connectionString;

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

    private const int ConnectionBudget = 90;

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
    /// once, whatever the core count: 6 each on up to 24 logical processors, fewer above, never below 3 (enough for a
    /// host, as measured). Below 3, at more than 54 logical processors, lower <c>maxParallelThreads</c>.
    /// </summary>
    private static readonly int MaxConnections = Math.Clamp(ConnectionBudget / (ParallelCollections + ExtraHosts), 3, 6);

    /// <summary>Leaves the database without data, also when a past run left some. Call it before the host starts.</summary>
    /// <remarks>
    /// A server that starts ends the breaches and challenges that are over. With those of a past run it would do so while
    /// the fixture empties the same tables, and PostgreSQL then stops one of the two (40P01). One database is handled at a
    /// time, because PostgreSQL refuses to copy its template database for two at once.
    /// </remarks>
    public async Task CreateOrEmptyAsync()
    {
        var name = new NpgsqlConnectionStringBuilder(ConnectionString).Database!;
        await Creating.WaitAsync();
        try
        {
            await using var connection = new NpgsqlConnection(BaseConnectionString);
            await connection.OpenAsync();
            await using var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = $1", connection)
            {
                Parameters = { new NpgsqlParameter { Value = name } }
            };
            if (await exists.ExecuteScalarAsync() is null)
            {
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection); // NOSONAR S2077: the name is built from the configured test database and a number
                await create.ExecuteNonQueryAsync();
            }
            else
            {
                await EmptyAsync();
            }
        }
        finally
        {
            Creating.Release();
        }
    }

    private async Task EmptyAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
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
