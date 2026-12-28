namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>Deleted folders and files of a datapad, and bringing them back (SPEC-66).</summary>
public interface IDatapadRestoreService
{
    /// <returns><see langword="null"/> when the datapad does not exist.</returns>
    Task<DeletedDatapadItems?> GetDeletedItemsAsync(Guid datapadId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Brings a folder or file back with the name, level and text it had, to its folder, or to the top when that is gone.
    /// A name used there meanwhile gets the first free number.
    /// </summary>
    /// <param name="expectedVersion">The version of the deleted item; another one reports
    /// <see cref="DatapadOutcome.ConcurrentChange"/>.</param>
    /// <param name="confirmedLevel">The lower effective level the administrator agreed to. When the item would come back at
    /// a lower level than it had and this is not that level, nothing is restored and the outcome is
    /// <see cref="DatapadOutcome.RestoreLowersLevel"/>.</param>
    Task<DatapadResult<DatapadDetails>> RestoreAsync(Guid datapadId, Guid itemId, long expectedVersion, int? confirmedLevel,
        CancellationToken cancellationToken = default);
}
