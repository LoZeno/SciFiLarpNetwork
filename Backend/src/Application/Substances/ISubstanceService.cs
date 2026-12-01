namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>
/// The substance catalog: definitions of fictional materials and their recipes. Substances are archived, never deleted.
/// Every change to one substance is checked against <c>expectedVersion</c>; a stale version reports
/// <see cref="SubstanceOutcome.StaleVersion"/> and changes nothing.
/// </summary>
public interface ISubstanceService
{
    Task<SubstancePage> GetSubstancesAsync(SubstanceQuery query, CancellationToken cancellationToken = default);

    Task<SubstanceSummary?> GetSubstanceAsync(Guid substanceId, CancellationToken cancellationToken = default);

    /// <summary>Creates a substance, or a clone when <see cref="SubstanceCreation.ClonedFromSubstanceId"/> is set.</summary>
    Task<SubstanceResult<SubstanceSummary>> CreateSubstanceAsync(SubstanceCreation creation,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the substance's details; its recipe, image and copies stay as they are. A new type must have the
    /// substance's role.
    /// </summary>
    Task<SubstanceResult<SubstanceSummary>> UpdateSubstanceAsync(Guid substanceId, long expectedVersion,
        SubstanceDefinition definition, CancellationToken cancellationToken = default);

    Task<SubstanceResult<SubstanceSummary>> ArchiveSubstanceAsync(Guid substanceId, CancellationToken cancellationToken = default);

    Task<SubstanceResult<SubstanceSummary>> UnarchiveSubstanceAsync(Guid substanceId, CancellationToken cancellationToken = default);

    /// <summary>Adds an ingredient that the recipe does not have yet.</summary>
    Task<SubstanceResult<SubstanceSummary>> AddIngredientAsync(Guid substanceId, long expectedVersion, Guid ingredientId,
        int quantity, CancellationToken cancellationToken = default);

    Task<SubstanceResult<SubstanceSummary>> ChangeIngredientQuantityAsync(Guid substanceId, long expectedVersion,
        Guid ingredientId, int quantity, CancellationToken cancellationToken = default);

    Task<SubstanceResult<SubstanceSummary>> RemoveIngredientAsync(Guid substanceId, long expectedVersion, Guid ingredientId,
        CancellationToken cancellationToken = default);
}
