namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>Printed copies of datapads. Copies are made by printing (<see cref="IDatapadPrintService"/>) and never deleted.</summary>
public interface IDatapadCopyService
{
    /// <summary>The datapad's copies, newest print first; <see langword="null"/> when the datapad does not exist.</summary>
    Task<IReadOnlyList<DatapadCopySummary>?> GetCopiesAsync(Guid datapadId, CancellationToken cancellationToken = default);

    /// <summary>One copy; <see langword="null"/> when no datapad copy has this identifier.</summary>
    Task<DatapadCopySummary?> GetCopyAsync(Guid copyId, CancellationToken cancellationToken = default);

    Task<DatapadResult<DatapadCopySummary>> DeactivateCopyAsync(Guid copyId, CancellationToken cancellationToken = default);

    Task<DatapadResult<DatapadCopySummary>> ReactivateCopyAsync(Guid copyId, CancellationToken cancellationToken = default);
}
