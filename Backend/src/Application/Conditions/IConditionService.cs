namespace SciFiLarpNetwork.Backend.Application.Conditions;

/// <summary>The catalog of fictional character conditions. Conditions are archived, never deleted.</summary>
public interface IConditionService
{
    /// <returns>The conditions in name order.</returns>
    Task<IReadOnlyList<ConditionSummary>> GetConditionsAsync(bool includeArchived,
        CancellationToken cancellationToken = default);

    Task<ConditionSummary?> GetConditionAsync(Guid conditionId, CancellationToken cancellationToken = default);

    Task<ConditionResult<ConditionSummary>> CreateConditionAsync(ConditionDefinition definition,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the condition's name, description and sample codes if it is still at <paramref name="expectedVersion"/>; otherwise
    /// reports <see cref="ConditionOutcome.StaleVersion"/> and changes nothing.
    /// </summary>
    Task<ConditionResult<ConditionSummary>> UpdateConditionAsync(
        Guid conditionId,
        long expectedVersion,
        ConditionDefinition definition,
        CancellationToken cancellationToken = default);

    Task<ConditionResult<ConditionSummary>> ArchiveConditionAsync(Guid conditionId,
        CancellationToken cancellationToken = default);

    Task<ConditionResult<ConditionSummary>> UnarchiveConditionAsync(Guid conditionId,
        CancellationToken cancellationToken = default);
}
