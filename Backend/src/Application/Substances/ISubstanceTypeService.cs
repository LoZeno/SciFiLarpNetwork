using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>
/// The substance type catalog. Types are listed by name and are archived, never deleted. A type's role is chosen when it
/// is created and never changes.
/// </summary>
public interface ISubstanceTypeService
{
    Task<IReadOnlyList<SubstanceTypeSummary>> GetSubstanceTypesAsync(bool includeArchived,
        CancellationToken cancellationToken = default);

    Task<SubstanceTypeSummary?> GetSubstanceTypeAsync(Guid substanceTypeId, CancellationToken cancellationToken = default);

    Task<SubstanceResult<SubstanceTypeSummary>> CreateSubstanceTypeAsync(string name, SubstanceRole role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renames the type if it is still at <paramref name="expectedVersion"/>; otherwise reports
    /// <see cref="SubstanceOutcome.StaleVersion"/> and changes nothing.
    /// </summary>
    Task<SubstanceResult<SubstanceTypeSummary>> RenameSubstanceTypeAsync(Guid substanceTypeId, long expectedVersion, string name,
        CancellationToken cancellationToken = default);

    Task<SubstanceResult<SubstanceTypeSummary>> ArchiveSubstanceTypeAsync(Guid substanceTypeId,
        CancellationToken cancellationToken = default);

    Task<SubstanceResult<SubstanceTypeSummary>> UnarchiveSubstanceTypeAsync(Guid substanceTypeId,
        CancellationToken cancellationToken = default);
}
