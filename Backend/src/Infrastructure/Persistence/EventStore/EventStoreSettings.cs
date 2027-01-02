using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>How the event store connects, and who changes its schema.</summary>
/// <param name="ConnectionName">The name of the setting the connection string comes from.</param>
/// <param name="WaitsForServer">Whether a start waits for a database server that does not answer yet.</param>
/// <param name="HasUnusedMaintenanceConnection">Whether the running backend was given the maintenance connection, which
/// belongs to the operator alone.</param>
internal sealed record EventStoreSettings(
    string ConnectionString,
    string ConnectionName,
    SchemaChanges SchemaChanges,
    bool WaitsForServer,
    bool HasUnusedMaintenanceConnection)
{
    public const string SchemaChangesSetting = "EventStore:SchemaChanges";
    private const string RuntimeConnection = "EventStore";
    public const string MaintenanceConnection = "EventStoreMaintenance";

    public static EventStoreSettings Read(IConfiguration configuration, IHostEnvironment environment,
        EventStoreConnection connection)
    {
        var runtime = configuration.GetConnectionString(RuntimeConnection);
        var maintenance = configuration.GetConnectionString(MaintenanceConnection);
        var hasMaintenance = !string.IsNullOrWhiteSpace(maintenance);
        var usesMaintenance = connection == EventStoreConnection.Maintenance && hasMaintenance;
        var connectionString = usesMaintenance ? maintenance : runtime;
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new EventStoreStartException(
                $"The setting ConnectionStrings:{RuntimeConnection} is empty. Set it to the connection string of the database.");
        }

        ThrowIfUnusable(connectionString);

        var schemaChanges = ReadSchemaChanges(configuration, environment);
        return new EventStoreSettings(connectionString, usesMaintenance ? MaintenanceConnection : RuntimeConnection, schemaChanges,
            !environment.IsDevelopment(),
            hasMaintenance && connection == EventStoreConnection.Runtime && schemaChanges == SchemaChanges.Manual);
    }

    /// <remarks>Npgsql's own error names the part it cannot read, which is a piece of the password when that holds a
    /// semicolon and has no quotes.</remarks>
    private static void ThrowIfUnusable(string connectionString)
    {
        string? host;
        try
        {
            host = new NpgsqlConnectionStringBuilder(connectionString).Host;
        }
        catch (ArgumentException)
        {
            throw new EventStoreStartException(
                "The connection string of the database cannot be read. Check the names of its options, and put the password in " +
                "double quotes when it holds special characters.");
        }

        if (string.IsNullOrWhiteSpace(host))
        {
            throw new EventStoreStartException("The connection string of the database names no host.");
        }
    }

    private static SchemaChanges ReadSchemaChanges(IConfiguration configuration, IHostEnvironment environment)
    {
        var value = configuration[SchemaChangesSetting];
        if (string.IsNullOrWhiteSpace(value))
        {
            return environment.IsDevelopment() ? SchemaChanges.Automatic : SchemaChanges.Manual;
        }

        // Enum.TryParse would also take numbers such as "1".
        foreach (var mode in Enum.GetValues<SchemaChanges>())
        {
            if (string.Equals(value, mode.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return mode;
            }
        }

        throw new EventStoreStartException(
            $"The setting {SchemaChangesSetting} must be {SchemaChanges.Automatic} or {SchemaChanges.Manual}; it is '{value}'.");
    }
}
