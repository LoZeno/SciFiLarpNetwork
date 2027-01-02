namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>The commands of Marten's command line that read or change the database schema.</summary>
public static class SchemaCommands
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "db-apply", "db-assert", "db-patch", "db-dump", "db-list", "resources"
    };

    /// <summary>Whether a command changes the schema of the database it runs on.</summary>
    public static bool ChangesSchema(string command) => string.Equals(command, "db-apply", StringComparison.OrdinalIgnoreCase);

    /// <summary>The connection a command uses; every command that is not about the schema uses the backend's own.</summary>
    public static EventStoreConnection ConnectionOf(string command) =>
        Names.Contains(command) ? EventStoreConnection.Maintenance : EventStoreConnection.Runtime;
}
