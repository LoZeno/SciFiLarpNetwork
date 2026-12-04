namespace SciFiLarpNetwork.Backend.Application.Conditions;

/// <summary>
/// The conditions assigned to a character. Each change is checked against the character version, so a change made
/// from an out-of-date view reports <see cref="ConditionOutcome.StaleVersion"/> and changes nothing.
/// </summary>
public interface ICharacterConditionService
{
    Task<CharacterConditionsSummary?> GetCharacterConditionsAsync(Guid characterId,
        CancellationToken cancellationToken = default);

    /// <summary>Assigns a condition that is not archived and that the character does not have yet.</summary>
    Task<ConditionResult<CharacterConditionsSummary>> AssignConditionAsync(
        Guid characterId,
        long expectedVersion,
        Guid conditionId,
        CancellationToken cancellationToken = default);

    /// <summary>Removes a condition the character has; the condition itself and the history stay.</summary>
    Task<ConditionResult<CharacterConditionsSummary>> RemoveConditionAsync(
        Guid characterId,
        long expectedVersion,
        Guid conditionId,
        CancellationToken cancellationToken = default);
}
