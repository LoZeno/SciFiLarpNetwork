namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>What an operator does to the database with the maintenance user.</summary>
/// <remarks>Each method throws an <see cref="EventStoreStartException"/> for a problem the operator can solve.</remarks>
public interface IEventStoreMaintenance
{
    /// <summary>The names of the stored read models that can be rebuilt.</summary>
    IReadOnlyList<string> Projections { get; }

    Task EnsureSchemaIsUpToDateAsync(CancellationToken cancellationToken);

    /// <returns><see langword="null"/> when the schema is the one this version needs.</returns>
    Task<string?> FindDifferencesAsync(CancellationToken cancellationToken);

    /// <summary>Creates or updates the schema, after a check that the user may.</summary>
    /// <returns>Whether the user owns the schema. Otherwise the backend may have no rights on what was made.</returns>
    Task<bool> ApplyAsync(CancellationToken cancellationToken);

    /// <summary>Checks the names, the rights and the schema, and changes nothing.</summary>
    Task EnsureCanRebuildAsync(IReadOnlyList<string> projections, CancellationToken cancellationToken);

    Task RebuildAsync(string projection, CancellationToken cancellationToken);
}
