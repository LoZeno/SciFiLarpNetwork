namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>Makes sure the database has the schema this version of the backend needs, before anything uses it.</summary>
public interface IEventStoreSchema
{
    /// <summary>
    /// Applies the schema changes, or only checks the schema when an operator applies them (<c>EventStore:SchemaChanges</c>).
    /// Makes one attempt.
    /// </summary>
    /// <exception cref="EventStoreStartException">The database cannot be used as it is. The message tells the operator what to
    /// do, without connection details.</exception>
    Task PrepareAsync(CancellationToken cancellationToken);

    /// <summary>Makes sure a command can use the database, and changes nothing.</summary>
    /// <exception cref="EventStoreStartException">The command cannot use it.</exception>
    Task EnsureCommandCanRunAsync(CommandRight right, CancellationToken cancellationToken);
}
