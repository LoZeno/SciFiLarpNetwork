namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>
/// The datapad catalog and each datapad's own details. Datapads are archived, never deleted. Their folders and files are
/// kept by <see cref="IDatapadTreeService"/>.
/// </summary>
public interface IDatapadService
{
    Task<DatapadPage> GetDatapadsAsync(DatapadQuery query, CancellationToken cancellationToken = default);

    Task<DatapadDetails?> GetDatapadAsync(Guid datapadId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates an empty datapad. Creating the same <paramref name="datapadId"/> again with the same details returns the
    /// datapad already created, also when both requests left the access code blank; with different details it reports
    /// <see cref="DatapadOutcome.IdInUse"/>.
    /// </summary>
    Task<DatapadResult<DatapadDetails>> CreateDatapadAsync(Guid datapadId, DatapadDefinition definition,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the datapad's details if they are still at <paramref name="expectedVersion"/>; otherwise reports
    /// <see cref="DatapadOutcome.ConcurrentChange"/>. Changes to its folders and files do not count.
    /// </summary>
    Task<DatapadResult<DatapadDetails>> UpdateDatapadAsync(Guid datapadId, long expectedVersion, DatapadDefinition definition,
        CancellationToken cancellationToken = default);

    Task<DatapadResult<DatapadDetails>> ArchiveDatapadAsync(Guid datapadId, CancellationToken cancellationToken = default);

    Task<DatapadResult<DatapadDetails>> UnarchiveDatapadAsync(Guid datapadId, CancellationToken cancellationToken = default);
}
