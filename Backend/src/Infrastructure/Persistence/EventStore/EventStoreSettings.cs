using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>How the event store connects, and who changes its schema.</summary>
/// <param name="WaitsForServer">Whether a start waits for a database server that does not answer yet.</param>
internal sealed record EventStoreSettings(
    string ConnectionString,
    SchemaChanges SchemaChanges,
    bool WaitsForServer)
{
    public const string SchemaChangesSetting = "EventStore:SchemaChanges";
    public const string RuntimeConnection = "EventStore";
    public const string MaintenanceConnection = "EventStoreMaintenance";

    public static EventStoreSettings Read(IConfiguration configuration, IHostEnvironment environment) => new(
        ReadConnection(configuration, RuntimeConnection).ConnectionString,
        ReadSchemaChanges(configuration, environment),
        WaitsForServer: !environment.IsDevelopment());

    /// <summary>The settings of the database program, where only a command changes the schema.</summary>
    /// <param name="readPassword">Gives the password when the connection string holds none.</param>
    public static EventStoreSettings ReadMaintenance(IConfiguration configuration, Func<string> readPassword)
    {
        var connection = ReadConnection(configuration, MaintenanceConnection);
        if (string.IsNullOrEmpty(connection.Password))
        {
            connection.Password = readPassword();
        }

        return new EventStoreSettings(connection.ConnectionString, SchemaChanges.Manual, WaitsForServer: false);
    }

    private static NpgsqlConnectionStringBuilder ReadConnection(IConfiguration configuration, string name)
    {
        var connectionString = configuration.GetConnectionString(name);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new EventStoreStartException(
                $"The setting ConnectionStrings:{name} is empty. Set it to the connection string of the database.");
        }

        var connection = Parse(connectionString);
        return string.IsNullOrWhiteSpace(connection.Host)
            ? throw new EventStoreStartException("The connection string of the database names no host.")
            : connection;
    }

    /// <remarks>Npgsql's own error names the part it cannot read, which is a piece of the password when that holds a
    /// semicolon and has no quotes.</remarks>
    private static NpgsqlConnectionStringBuilder Parse(string connectionString)
    {
        try
        {
            return new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new EventStoreStartException(
                "The connection string of the database cannot be read. Check the names of its options, and put the password in " +
                "double quotes when it holds special characters.");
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
