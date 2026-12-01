namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>
/// Printed copies of substances. Copies are made by printing (<see cref="ISubstancePrintService"/>) and never deleted.
/// </summary>
public interface ISubstanceCopyService
{
    /// <summary>The substance's copies, newest print first; <see langword="null"/> when the substance does not exist.</summary>
    Task<IReadOnlyList<SubstanceCopySummary>?> GetCopiesAsync(Guid substanceId, CancellationToken cancellationToken = default);

    /// <summary>One copy; <see langword="null"/> when no copy has this identifier.</summary>
    Task<SubstanceCopySummary?> GetCopyAsync(Guid copyId, CancellationToken cancellationToken = default);

    Task<SubstanceResult<SubstanceCopySummary>> DeactivateCopyAsync(Guid copyId, CancellationToken cancellationToken = default);

    Task<SubstanceResult<SubstanceCopySummary>> ReactivateCopyAsync(Guid copyId, CancellationToken cancellationToken = default);
}
