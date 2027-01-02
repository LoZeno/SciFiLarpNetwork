namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>The commands of Marten's command line that read or change the database schema.</summary>
public static class SchemaCommands
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "db-apply", "db-assert", "db-patch", "db-dump", "db-list", "resources"
    };

    /// <summary>The other commands, such as 'db-dump', also work without a database server.</summary>
    private static readonly HashSet<string> NamesThatNeedTheServer = new(StringComparer.OrdinalIgnoreCase)
    {
        "db-apply", "db-assert", "db-patch", "resources", "projections", "projection-run", "event-query", "stream-query",
        "marten", "check-env"
    };

    private static readonly HashSet<string> ReadingResourceActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "check", "list", "statistics"
    };

    /// <param name="arguments">The command and what follows it.</param>
    /// <returns><see langword="null"/> for a command that does not need the database server.</returns>
    public static CommandRight? RightNeededBy(IReadOnlyList<string> arguments) => arguments[0].ToLowerInvariant() switch
    {
        "db-apply" => CommandRight.ChangeSchema,
        "resources" when !arguments.Any(ReadingResourceActions.Contains) => CommandRight.ChangeSchema,
        "projections" when arguments.Contains("rebuild", StringComparer.OrdinalIgnoreCase) => CommandRight.EmptyTables,
        "marten" when arguments.Any(argument => argument is "--reset" or "-r") => CommandRight.EmptyTables,
        var command when NamesThatNeedTheServer.Contains(command) => CommandRight.Connect,
        _ => null
    };

    /// <summary>The connection a command uses; every command that is not about the schema uses the backend's own.</summary>
    public static EventStoreConnection ConnectionOf(string command) =>
        Names.Contains(command) ? EventStoreConnection.Maintenance : EventStoreConnection.Runtime;
}
