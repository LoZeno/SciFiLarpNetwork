using System.Collections.Concurrent;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Npgsql;
using SciFiLarpNetwork.Backend.Infrastructure;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api.Fixtures;

/// <summary>
/// An empty production database with its two users. A later test, or the next run, empties it and uses it again: PostgreSQL
/// writes everything it holds in memory to disk to drop a database, which takes long while other tests run.
/// </summary>
public sealed class TwoUserDatabase : IAsyncDisposable
{
    private static readonly ConcurrentBag<int> FreeNumbers = [];
    private static int lastNumber;

    private readonly int number;

    private TwoUserDatabase(int number)
    {
        this.number = number;
        var connection = new NpgsqlConnectionStringBuilder(TestDatabase.BaseConnectionString) { Pooling = false };
        connection.Database = $"{connection.Database}_users_{number}";
        AdministratorConnection = connection.ConnectionString;
    }

    public string AdministratorConnection { get; }

    public string MaintenanceConnection => DatabaseUsers.ConnectAs(DatabaseUsers.Maintenance, AdministratorConnection);

    public string RuntimeConnection => DatabaseUsers.ConnectAs(DatabaseUsers.Runtime, AdministratorConnection);

    public static async Task<TwoUserDatabase> CreateAsync()
    {
        var database = await CreateWithOneUserAsync();
        await DatabaseUsers.GiveRightsAsync(database.AdministratorConnection);
        return database;
    }

    /// <summary>A database as a development backend makes it, where one user owns everything.</summary>
    public static async Task<TwoUserDatabase> CreateWithOneUserAsync()
    {
        var database = new TwoUserDatabase(
            FreeNumbers.TryTake(out var number) ? number : Interlocked.Increment(ref lastNumber));
        var name = new NpgsqlConnectionStringBuilder(database.AdministratorConnection).Database!;
        if (!await TestDatabase.CreateAsync(name))
        {
            await DatabaseUsers.ExecuteAsync(
                database.AdministratorConnection,
                $"""
                 SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{name}' AND pid <> pg_backend_pid();
                 ALTER DATABASE "{name}" OWNER TO CURRENT_USER;
                 DROP SCHEMA public CASCADE;
                 CREATE SCHEMA public AUTHORIZATION pg_database_owner;
                 GRANT USAGE ON SCHEMA public TO PUBLIC;
                 """);
        }

        return database;
    }

    /// <summary>Applies the schema in this process, as the database program does.</summary>
    /// <param name="configure">Adds to the configured schema, as a later version of the backend would.</param>
    public static async Task ApplySchemaAsync(string connectionString, Action<StoreOptions>? configure = null)
    {
        await using var services = Services(connectionString, collection => collection.ConfigureMarten(configure ?? (_ => { })));
        await services.GetRequiredService<IDocumentStore>().Storage.ApplyAllConfiguredChangesToDatabaseAsync();
    }

    /// <summary>The event store of a production backend, without its hosted services.</summary>
    public static ServiceProvider Services(string connectionString, Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddEventStore(
            new ConfigurationManager { ["ConnectionStrings:EventStore"] = connectionString },
            new HostingEnvironment { EnvironmentName = Environments.Production });
        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }

    /// <summary>The tables, sequences and functions in the database, each with its owner.</summary>
    public async Task<IReadOnlyList<(string Name, string Owner)>> SchemaObjectsAsync()
    {
        await using var connection = new NpgsqlConnection(AdministratorConnection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT relname, pg_get_userbyid(relowner) FROM pg_class
            WHERE relnamespace = 'public'::regnamespace AND relkind IN ('r', 'S')
            UNION ALL
            SELECT proname, pg_get_userbyid(proowner) FROM pg_proc WHERE pronamespace = 'public'::regnamespace
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var objects = new List<(string, string)>();
        while (await reader.ReadAsync())
        {
            objects.Add((reader.GetString(0), reader.GetString(1)));
        }

        return objects;
    }

    public ValueTask DisposeAsync()
    {
        FreeNumbers.Add(number);
        return ValueTask.CompletedTask;
    }
}
