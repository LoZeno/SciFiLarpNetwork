using Npgsql;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>
/// The PostgreSQL database of one test host. Each test host gets its own, so test collections run side by side
/// without sharing data or projection daemons. A database is named after the base test database and a number, is
/// created when missing, and is kept for the next run, which empties it first.
/// </summary>
public sealed class TestDatabase
{
    private static readonly SemaphoreSlim Creating = new(1, 1);
    private static int lastNumber;

    private TestDatabase(string connectionString) => ConnectionString = connectionString;

    /// <summary>The base test database, from <c>ConnectionStrings__EventStore</c>; it must already exist.</summary>
    public static string BaseConnectionString =>
        Environment.GetEnvironmentVariable("ConnectionStrings__EventStore") ??
        "Host=localhost;Port=5432;Database=scifilarnetwork_tests;Username=postgres;Password=postgres"; // NOSONAR S2068: local throwaway test database default

    public string ConnectionString { get; }

    /// <summary>
    /// A database no other test host of this run uses. Each host may hold <see cref="MaxConnections"/> connections, so
    /// the hosts xunit.runner.json lets run at once (one collection per two cores, plus the Api collection's second
    /// host) stay under PostgreSQL's default limit of 100 on machines with up to 28 cores.
    /// </summary>
    public static TestDatabase Next()
    {
        var builder = new NpgsqlConnectionStringBuilder(BaseConnectionString);
        builder.Database = $"{builder.Database}_{Interlocked.Increment(ref lastNumber)}";
        builder.MaxPoolSize = MaxConnections;
        return new TestDatabase(builder.ConnectionString);
    }

    private const int MaxConnections = 6;

    /// <remarks>Creations run one at a time, because PostgreSQL refuses to copy its template database for two at once.</remarks>
    public async Task EnsureCreatedAsync()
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
        }
        finally
        {
            Creating.Release();
        }
    }
}
