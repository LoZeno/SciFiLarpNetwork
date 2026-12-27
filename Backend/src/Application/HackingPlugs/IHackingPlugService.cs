namespace SciFiLarpNetwork.Backend.Application.HackingPlugs;

/// <summary>The catalog of hacking plugs (SPEC-27). Plugs are archived, never deleted.</summary>
public interface IHackingPlugService
{
    /// <returns>The plugs in name order.</returns>
    Task<IReadOnlyList<PlugSummary>> GetPlugsAsync(bool includeArchived, CancellationToken cancellationToken = default);

    Task<PlugSummary?> GetPlugAsync(Guid plugId, CancellationToken cancellationToken = default);

    /// <param name="plugId">
    /// Chosen by the client, so a repeated creation finds the plug already made instead of making another one; with other
    /// values it reports <see cref="PlugOutcome.PlugIdInUse"/>.
    /// </param>
    Task<PlugResult<PlugWithCode>> CreatePlugAsync(Guid plugId, PlugDefinition definition,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the plug's values if it is still at <paramref name="expectedVersion"/>, which every use moves on too;
    /// otherwise reports <see cref="PlugOutcome.StaleVersion"/> and changes nothing.
    /// </summary>
    Task<PlugResult<PlugSummary>> UpdatePlugAsync(Guid plugId, long expectedVersion, PlugDefinition definition,
        CancellationToken cancellationToken = default);

    /// <summary>Gives the plug a new code; the old one stops working at once.</summary>
    Task<PlugResult<PlugWithCode>> RegenerateCodeAsync(Guid plugId, long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<PlugResult<PlugSummary>> ArchivePlugAsync(Guid plugId, CancellationToken cancellationToken = default);

    Task<PlugResult<PlugSummary>> UnarchivePlugAsync(Guid plugId, CancellationToken cancellationToken = default);
}
