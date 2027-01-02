namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>The commands of Marten's command line that read or change the database schema.</summary>
public static class SchemaCommands
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "db-apply", "db-assert", "db-patch", "db-dump", "db-list", "resources"
    };

    private static readonly HashSet<string> ReadingResourceActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "check", "list", "statistics"
    };

    /// <summary>Whether a command, the first of the arguments, changes the schema. Without an action, 'resources' does.</summary>
    public static bool ChangesSchema(IReadOnlyList<string> arguments) =>
        string.Equals(arguments[0], "db-apply", StringComparison.OrdinalIgnoreCase) ||
        (string.Equals(arguments[0], "resources", StringComparison.OrdinalIgnoreCase) &&
         !arguments.Any(ReadingResourceActions.Contains));

    /// <summary>The connection a command uses; every command that is not about the schema uses the backend's own.</summary>
    public static EventStoreConnection ConnectionOf(string command) =>
        Names.Contains(command) ? EventStoreConnection.Maintenance : EventStoreConnection.Runtime;
}
